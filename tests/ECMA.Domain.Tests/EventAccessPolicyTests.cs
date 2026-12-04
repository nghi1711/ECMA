using ECMA.Domain.Entities;
using ECMA.Domain.Enums;
using ECMA.Domain.Interfaces;
using EMCA.Application.Services;
using Moq;
using Xunit;

namespace ECMA.Domain.Tests;

/// <summary>BR-SRCH-04 visibility and the SRS §3.9 management permission matrix.</summary>
public sealed class EventAccessPolicyTests
{
    private static readonly DateTime Now = new(2026, 11, 9, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime StartAt = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime EndAt = StartAt.AddHours(2);
    private static readonly Guid OwnerId = Guid.NewGuid();

    private static Event Draft() =>
        Event.Create(OwnerId, EventType.Event, "Hội thảo Kiểm thử phần mềm", "Mô tả", "Hà Nội", StartAt, EndAt, 10, Now).Value!;

    private static Event Published()
    {
        var item = Draft();
        Assert.True(item.Publish(Now).IsSuccess);
        return item;
    }

    private static User Actor(UserRole role, UserStatus status = UserStatus.Active) =>
        new("actor", "hash", "stamp", "Actor", role, status, Now);

    private static Mock<IUnitOfWork> UnitWithRegistrations(bool exists)
    {
        var registrations = new Mock<IRegistrationRepository>();
        registrations.Setup(x => x.ExistsForEventAndUserAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(exists);
        var unit = new Mock<IUnitOfWork>();
        unit.SetupGet(x => x.Registrations).Returns(registrations.Object);
        return unit;
    }

    [Fact]
    public async Task PublishedEvent_IsVisibleToGuests()
    {
        Assert.True(await EventAccessPolicy.CanViewAsync(UnitWithRegistrations(false).Object, null, Published(), Now, default));
    }

    [Fact]
    public async Task DeletedEvent_IsNeverVisible()
    {
        var item = Draft();
        Assert.True(item.Delete().IsSuccess);

        Assert.False(await EventAccessPolicy.CanViewAsync(UnitWithRegistrations(false).Object, Actor(UserRole.Admin), item, Now, default));
    }

    [Fact]
    public async Task InactiveUser_CannotSeeDraft()
    {
        Assert.False(await EventAccessPolicy.CanViewAsync(UnitWithRegistrations(false).Object,
            Actor(UserRole.Admin, UserStatus.Inactive), Draft(), Now, default));
    }

    [Fact]
    public async Task AdminAndOwnerOrganizer_CanSeeOwnDraft()
    {
        Assert.True(await EventAccessPolicy.CanViewAsync(UnitWithRegistrations(false).Object, Actor(UserRole.Admin), Draft(), Now, default));

        var owner = new User("owner", "hash", "stamp", "Owner", UserRole.Organizer, UserStatus.Active, Now);
        var ownedDraft = Event.Create(owner.Id, EventType.Event, "Hội thảo Kiểm thử phần mềm", "Mô tả", "Hà Nội", StartAt, EndAt, 10, Now).Value!;

        Assert.True(await EventAccessPolicy.CanViewAsync(UnitWithRegistrations(false).Object, owner, ownedDraft, Now, default));
    }

    [Fact]
    public async Task OtherOrganizer_CannotSeeAnotherOwnersDraft()
    {
        Assert.False(await EventAccessPolicy.CanViewAsync(UnitWithRegistrations(true).Object, Actor(UserRole.Organizer), Draft(), Now, default));
    }

    [Fact]
    public async Task CompletedEvent_IsVisibleOnlyToRegistrants()
    {
        var item = Published();
        var completedAt = EndAt.AddMinutes(1);

        Assert.False(await EventAccessPolicy.CanViewAsync(UnitWithRegistrations(false).Object, Actor(UserRole.Attendee), item, completedAt, default));
        Assert.True(await EventAccessPolicy.CanViewAsync(UnitWithRegistrations(true).Object, Actor(UserRole.Attendee), item, completedAt, default));
    }

    [Fact]
    public void CanManage_RequiresActiveAdminOrOwnActiveOrganizer()
    {
        var item = Draft();

        Assert.True(EventAccessPolicy.CanManage(Actor(UserRole.Admin), item));
        Assert.False(EventAccessPolicy.CanManage(Actor(UserRole.Admin, UserStatus.Inactive), item));
        Assert.False(EventAccessPolicy.CanManage(Actor(UserRole.Organizer), item));
        Assert.False(EventAccessPolicy.CanManage(Actor(UserRole.Attendee), item));
        Assert.False(EventAccessPolicy.CanManage(null, item));

        var owner = new User("owner", "hash", "stamp", "Owner", UserRole.Organizer, UserStatus.Active, Now);
        var owned = Event.Create(owner.Id, EventType.Event, "Hội thảo Kiểm thử phần mềm", "Mô tả", "Hà Nội", StartAt, EndAt, 10, Now).Value!;

        Assert.True(EventAccessPolicy.CanManage(owner, owned));
    }
}
