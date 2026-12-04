using ECMA.Domain.Entities;
using ECMA.Domain.Enums;
using ECMA.Domain.Interfaces;
using EMCA.Application.Services;
using Moq;
using Xunit;

namespace ECMA.Domain.Tests;

public sealed class UserManagementServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 9, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid ActorId = Guid.NewGuid();
    private static readonly Guid TargetId = Guid.NewGuid();

    private readonly Mock<IUnitOfWork> _unit = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IEventRepository> _events = new();
    private readonly Mock<IClock> _clock = new();

    public UserManagementServiceTests()
    {
        _clock.SetupGet(x => x.UtcNow).Returns(Now);
        _unit.SetupGet(x => x.Users).Returns(_users.Object);
        _unit.SetupGet(x => x.Events).Returns(_events.Object);
        _unit.Setup(x => x.BeginTransactionAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Mock<IUnitOfWorkTransaction>().Object);
    }

    private UserManagementService Service => new(_unit.Object, _clock.Object);

    private static User Admin(UserStatus status = UserStatus.Active) =>
        new("admin", "hash", "stamp", "Quản trị viên", UserRole.Admin, status, Now);

    private static User Organizer(UserRole role = UserRole.Organizer, UserStatus status = UserStatus.Active) =>
        new("owner", "hash", "stamp", "Chủ sở hữu", role, status, Now);

    [Fact]
    public async Task List_RequiresActiveAdmin()
    {
        _users.Setup(x => x.FindByIdAsync(ActorId, It.IsAny<CancellationToken>())).ReturnsAsync(Organizer());

        var result = await Service.ListAsync(ActorId, null, null, null, 1);

        Assert.Equal("Forbidden", result.Error!.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task List_RejectsInvalidPage(int page)
    {
        _users.Setup(x => x.FindByIdAsync(ActorId, It.IsAny<CancellationToken>())).ReturnsAsync(Admin());

        Assert.Equal("Tham số trang không hợp lệ", (await Service.ListAsync(ActorId, null, null, null, page)).Error!.Message);
    }

    [Theory]
    [InlineData("Nope", null)]
    [InlineData("admin", null)]
    [InlineData("Admin", "Nope")]
    [InlineData("Admin", "active")]
    public async Task List_RejectsUnknownFilters(string? role, string? status)
    {
        _users.Setup(x => x.FindByIdAsync(ActorId, It.IsAny<CancellationToken>())).ReturnsAsync(Admin());

        Assert.Equal("Bộ lọc không hợp lệ", (await Service.ListAsync(ActorId, null, role, status, 1)).Error!.Message);
    }

    [Fact]
    public async Task List_PassesNormalizedFiltersToRepository()
    {
        _users.Setup(x => x.FindByIdAsync(ActorId, It.IsAny<CancellationToken>())).ReturnsAsync(Admin());
        _users.Setup(x => x.ListAsync("hội thảo", UserRole.Organizer, UserStatus.Inactive, 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new UserListRow(TargetId, "owner", "Chủ sở hữu", UserRole.Organizer, UserStatus.Inactive, Now)]);

        var result = await Service.ListAsync(ActorId, "  hội thảo ", "Organizer", "Inactive", 2);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!);
    }

    [Fact]
    public async Task List_TreatsAllAndBlankAsNoFilter()
    {
        _users.Setup(x => x.FindByIdAsync(ActorId, It.IsAny<CancellationToken>())).ReturnsAsync(Admin());
        _users.Setup(x => x.ListAsync(null, null, null, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        Assert.True((await Service.ListAsync(ActorId, "   ", "All", "All", 1)).IsSuccess);
    }

    private void QueueActorAndTarget(User actor, User? target)
    {
        _users.Setup(x => x.FindByIdForUpdateAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(actor);
        _users.Setup(x => x.FindByIdForUpdateAsync(TargetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(target);
    }

    [Fact]
    public async Task Change_InactiveActor_IsUnauthorized() =>
        Assert.Equal("Unauthorized",
            (await Service.ChangeAsync(ActorId, TargetId, UserRole.Attendee, UserStatus.Active))
            .Error!.Code);

    [Fact]
    public async Task Change_NonAdminActor_IsForbidden()
    {
        _users.Setup(x => x.FindByIdForUpdateAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(Organizer());

        Assert.Equal("Forbidden",
            (await Service.ChangeAsync(ActorId, TargetId, UserRole.Attendee, UserStatus.Active)).Error!.Code);
    }

    [Fact]
    public async Task Change_MissingTarget_IsNotFound()
    {
        QueueActorAndTarget(Admin(), null);

        Assert.Equal("NotFound",
            (await Service.ChangeAsync(ActorId, TargetId, UserRole.Attendee, UserStatus.Active)).Error!.Code);
    }

    [Fact]
    public async Task Change_UndefinedEnumValue_IsBadRequest()
    {
        QueueActorAndTarget(Admin(), Organizer());

        Assert.Equal("Dữ liệu không hợp lệ",
            (await Service.ChangeAsync(ActorId, TargetId, (UserRole)99, UserStatus.Active)).Error!.Message);
    }

    [Fact]
    public async Task Change_NoOp_DoesNotTouchTheLastAdminRule()
    {
        var target = Admin();
        QueueActorAndTarget(Admin(), target);

        Assert.True((await Service.ChangeAsync(ActorId, TargetId, UserRole.Admin, UserStatus.Active)).IsSuccess);
        _users.Verify(x => x.CountActiveAdminsAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Change_DemotingLastActiveAdmin_IsConflict()
    {
        QueueActorAndTarget(Admin(), Admin());
        _users.Setup(x => x.CountActiveAdminsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        Assert.Equal("Phải còn ít nhất một Admin đang hoạt động",
            (await Service.ChangeAsync(ActorId, TargetId, UserRole.Attendee, UserStatus.Active)).Error!.Message);
    }

    [Fact]
    public async Task Change_DemotingAdminWithOtherActiveAdmins_Succeeds()
    {
        var target = Admin();
        QueueActorAndTarget(Admin(), target);
        _users.Setup(x => x.CountActiveAdminsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(2);
        _events.Setup(x => x.HasUnfinishedForOwnerAsync(TargetId, Now, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        Assert.True((await Service.ChangeAsync(ActorId, TargetId, UserRole.Attendee, UserStatus.Active)).IsSuccess);
        Assert.Equal(UserRole.Attendee, target.Role);
    }

    [Fact]
    public async Task Change_DemotingOwnerWithUnfinishedEvents_IsConflict()
    {
        QueueActorAndTarget(Admin(), Organizer());
        _events.Setup(x => x.HasUnfinishedForOwnerAsync(TargetId, Now, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        Assert.Equal("Chủ sở hữu còn sự kiện chưa kết thúc hoặc bản nháp",
            (await Service.ChangeAsync(ActorId, TargetId, UserRole.Attendee, UserStatus.Active)).Error!.Message);
    }

    [Fact]
    public async Task Change_DeactivatingAttendee_SkipsEventGuard()
    {
        var target = Organizer(UserRole.Attendee);
        QueueActorAndTarget(Admin(), target);

        Assert.True((await Service.ChangeAsync(ActorId, TargetId, UserRole.Attendee, UserStatus.Inactive)).IsSuccess);
        _events.Verify(x => x.HasUnfinishedForOwnerAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Change_PromotingAttendee_SkipsEventGuard()
    {
        var target = Organizer(UserRole.Attendee);
        QueueActorAndTarget(Admin(), target);

        Assert.True((await Service.ChangeAsync(ActorId, TargetId, UserRole.Organizer, UserStatus.Active)).IsSuccess);
        Assert.Equal(UserRole.Organizer, target.Role);
        _events.Verify(x => x.HasUnfinishedForOwnerAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
