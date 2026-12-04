using ECMA.Domain.Entities;
using ECMA.Domain.Enums;
using ECMA.Domain.Interfaces;
using EMCA.Application.Services;
using Moq;
using Xunit;

namespace ECMA.Domain.Tests;

/// <summary>SRS 4.4: authorization and time are evaluated before registration-code lookup.</summary>
public sealed class CheckInServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 9, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime StartAt = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime EndAt = StartAt.AddHours(4);
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid ActorId = Guid.NewGuid();
    private const string ValidCode = "REG-ABCDEFGHJKLM";

    private readonly Mock<IUnitOfWork> _unit = new();
    private readonly Mock<IClock> _clock = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IEventRepository> _events = new();
    private readonly Mock<IRegistrationRepository> _registrations = new();
    private readonly User _owner = new("owner", "hash", "stamp", "Owner", UserRole.Organizer, UserStatus.Active, Now);

    public CheckInServiceTests()
    {
        _clock.SetupGet(x => x.UtcNow).Returns(Now);
        _unit.SetupGet(x => x.Users).Returns(_users.Object);
        _unit.SetupGet(x => x.Events).Returns(_events.Object);
        _unit.SetupGet(x => x.Registrations).Returns(_registrations.Object);
        _unit.Setup(x => x.BeginTransactionAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Mock<IUnitOfWorkTransaction>().Object);
        _users.Setup(x => x.FindByIdForUpdateAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(_owner);
        _users.Setup(x => x.FindByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(_owner);
    }

    private CheckInService Service => new(_unit.Object, _clock.Object);

    private Event EventAt(EventStatus status = EventStatus.Published)
    {
        var item = Event.Create(_owner.Id, EventType.Event, "Hội thảo Kiểm thử phần mềm", "Mô tả", "Hà Nội", StartAt, EndAt, 10, Now).Value!;
        if (status is EventStatus.Published or EventStatus.Cancelled) Assert.True(item.Publish(Now).IsSuccess);
        if (status == EventStatus.Cancelled) Assert.True(item.Cancel("Hủy sự kiện", ActorId, Now).IsSuccess);
        return item;
    }

    private void EventVisible(Event item, bool forUpdate = true) =>
        _events.Setup(x => x.FindAsync(item.Id, forUpdate, It.IsAny<CancellationToken>())).ReturnsAsync(item);

    private Registration RegistrationFor(Event item, RegistrationStatus status = RegistrationStatus.Confirmed, DateTime? checkedInAt = null)
    {
        var registration = new Registration(item.Id, Guid.NewGuid(), ValidCode, Now);
        if (status == RegistrationStatus.Cancelled)
            Assert.True(registration.Cancel(item, CancelSource.Self, ActorId, null, Now).IsSuccess);
        if (checkedInAt is not null) registration.RecordCheckIn(ActorId, checkedInAt.Value);
        _registrations.Setup(x => x.FindByCodeAsync(ValidCode, It.IsAny<CancellationToken>())).ReturnsAsync(registration);
        return registration;
    }

    [Fact]
    public async Task Check_ValidCode_DuringWindow_RecordsCheckIn()
    {
        var item = EventAt();
        EventVisible(item);
        var registration = RegistrationFor(item);
        _clock.SetupGet(x => x.UtcNow).Returns(StartAt.AddMinutes(10));

        var result = await Service.CheckAsync(ActorId, item.Id, ValidCode);

        Assert.True(result.IsSuccess);
        Assert.NotNull(registration.CheckedInAt);
        Assert.Equal(ActorId, registration.CheckedInBy);
        _unit.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.Cancelled)]
    public async Task Check_OnNonPublishedEvent_IsConflict(EventStatus status)
    {
        var item = EventAt(status);
        EventVisible(item);

        Assert.Equal("Sự kiện không cho phép điểm danh",
            (await Service.CheckAsync(ActorId, item.Id, ValidCode)).Error!.Message);
    }

    [Fact]
    public async Task Check_BeforeStart_IsConflict()
    {
        var item = EventAt();
        EventVisible(item);

        Assert.Equal("Chưa đến giờ điểm danh", (await Service.CheckAsync(ActorId, item.Id, ValidCode)).Error!.Message);
    }

    [Fact]
    public async Task Check_AtEnd_IsConflict()
    {
        var item = EventAt();
        EventVisible(item);
        _clock.SetupGet(x => x.UtcNow).Returns(EndAt);

        Assert.Equal("Đã hết giờ điểm danh", (await Service.CheckAsync(ActorId, item.Id, ValidCode)).Error!.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("REG-123")]
    [InlineData("ABCDEFGHJKLM")]
    [InlineData("REG-ABCDEFGHJKLMN")]
    public async Task Check_MalformedCode_IsBadRequest(string? code)
    {
        var item = EventAt();
        EventVisible(item);
        _clock.SetupGet(x => x.UtcNow).Returns(StartAt.AddMinutes(10));

        Assert.Equal("BadRequest", (await Service.CheckAsync(ActorId, item.Id, code)).Error!.Code);
    }

    [Fact]
    public async Task Check_LowercaseCode_IsNormalizedBeforeLookup()
    {
        var item = EventAt();
        EventVisible(item);
        var registration = RegistrationFor(item);
        _clock.SetupGet(x => x.UtcNow).Returns(StartAt.AddMinutes(10));

        var result = await Service.CheckAsync(ActorId, item.Id, "  reg-abcdefghjklm  ");

        Assert.True(result.IsSuccess);
        Assert.NotNull(registration.CheckedInAt);
    }

    [Fact]
    public async Task Check_UnknownCode_IsNotFound()
    {
        var item = EventAt();
        EventVisible(item);
        _clock.SetupGet(x => x.UtcNow).Returns(StartAt.AddMinutes(10));

        Assert.Equal("Không tìm thấy mã đăng ký", (await Service.CheckAsync(ActorId, item.Id, ValidCode)).Error!.Message);
    }

    [Fact]
    public async Task Check_CodeFromAnotherEvent_IsConflict()
    {
        var item = EventAt();
        EventVisible(item);
        var otherEvent = Event.Create(_owner.Id, EventType.Event, "Hội thảo Kiểm thử phần mềm", "Mô tả", "Hà Nội", StartAt, EndAt, 10, Now).Value!;
        var registration = new Registration(otherEvent.Id, Guid.NewGuid(), ValidCode, Now);
        _registrations.Setup(x => x.FindByCodeAsync(ValidCode, It.IsAny<CancellationToken>())).ReturnsAsync(registration);
        _clock.SetupGet(x => x.UtcNow).Returns(StartAt.AddMinutes(10));

        Assert.Equal("Mã đăng ký không thuộc sự kiện này", (await Service.CheckAsync(ActorId, item.Id, ValidCode)).Error!.Message);
    }

    [Fact]
    public async Task Check_CancelledRegistration_IsConflict()
    {
        var item = EventAt();
        EventVisible(item);
        RegistrationFor(item, RegistrationStatus.Cancelled);
        _clock.SetupGet(x => x.UtcNow).Returns(StartAt.AddMinutes(10));

        Assert.Equal("Đăng ký đã bị hủy", (await Service.CheckAsync(ActorId, item.Id, ValidCode)).Error!.Message);
    }

    [Fact]
    public async Task Check_AlreadyCheckedIn_ReportsOriginalTimestamp()
    {
        var item = EventAt();
        EventVisible(item);
        var checkedInAt = StartAt.AddMinutes(5);
        RegistrationFor(item, RegistrationStatus.Confirmed, checkedInAt);
        _clock.SetupGet(x => x.UtcNow).Returns(StartAt.AddMinutes(10));

        var message = (await Service.CheckAsync(ActorId, item.Id, ValidCode)).Error!.Message;

        Assert.StartsWith("Đã điểm danh lúc ", message);
        Assert.Contains("10/11/2026 15:05:00", message);
    }

    [Fact]
    public async Task Check_ByAttendee_IsForbidden()
    {
        var item = EventAt();
        EventVisible(item);
        var attendee = new User("attendee", "hash", "stamp", "Attendee", UserRole.Attendee, UserStatus.Active, Now);
        _users.Setup(x => x.FindByIdForUpdateAsync(attendee.Id, It.IsAny<CancellationToken>())).ReturnsAsync(attendee);
        _clock.SetupGet(x => x.UtcNow).Returns(StartAt.AddMinutes(10));

        Assert.Equal("Forbidden", (await Service.CheckAsync(attendee.Id, item.Id, ValidCode)).Error!.Code);
    }

    [Fact]
    public async Task Check_InactiveActor_IsUnauthorized()
    {
        var item = EventAt();
        EventVisible(item);
        var inactive = new User("owner", "hash", "stamp", "Owner", UserRole.Organizer, UserStatus.Inactive, Now);
        _users.Setup(x => x.FindByIdForUpdateAsync(inactive.Id, It.IsAny<CancellationToken>())).ReturnsAsync(inactive);
        _clock.SetupGet(x => x.UtcNow).Returns(StartAt.AddMinutes(10));

        Assert.Equal("Unauthorized", (await Service.CheckAsync(inactive.Id, item.Id, ValidCode)).Error!.Code);
    }

    [Fact]
    public async Task Check_MissingEvent_IsNotFound()
    {
        _events.Setup(x => x.FindAsync(It.IsAny<Guid>(), true, It.IsAny<CancellationToken>())).ReturnsAsync((Event?)null);

        Assert.Equal("NotFound", (await Service.CheckAsync(ActorId, Guid.NewGuid(), ValidCode)).Error!.Code);
    }

    [Fact]
    public async Task CanOpen_RequiresManagementRights()
    {
        var item = EventAt();
        _events.Setup(x => x.FindAsync(item.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(item);

        Assert.True((await Service.CanOpenAsync(_owner.Id, item.Id)).IsSuccess);

        var attendee = new User("attendee", "hash", "stamp", "Attendee", UserRole.Attendee, UserStatus.Active, Now);
        _users.Setup(x => x.FindByIdAsync(attendee.Id, It.IsAny<CancellationToken>())).ReturnsAsync(attendee);
        _registrations.Setup(x => x.ExistsForEventAndUserAsync(item.Id, attendee.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        Assert.Equal("Forbidden", (await Service.CanOpenAsync(attendee.Id, item.Id)).Error!.Code);
    }

    [Fact]
    public async Task CanOpen_MissingEvent_IsNotFound()
    {
        _events.Setup(x => x.FindAsync(It.IsAny<Guid>(), false, It.IsAny<CancellationToken>())).ReturnsAsync((Event?)null);

        Assert.Equal("NotFound", (await Service.CanOpenAsync(_owner.Id, Guid.NewGuid())).Error!.Code);
    }
}
