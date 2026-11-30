using ECMA.Domain.Entities;
using ECMA.Domain.Enums;
using ECMA.Domain.Interfaces;
using ECMA.Infrastructure;
using ECMA.Infrastructure.Data;
using ECMA.Infrastructure.Services;
using EMCA.Application.DTOs;
using EMCA.Application.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ECMA.Domain.Tests;

public sealed partial class PostgresIntegrationTests
{
    [Theory]
    [InlineData("add")]
    [InlineData("edit")]
    [InlineData("delete")]
    [InlineData("time")]
    [InlineData("remove-event")]
    public async Task PublishRacingWithDraftChanges_PreservesAggregateInvariants(string operation)
    {
        RequireDatabase();
        for (var round = 0; round < 3; round++)
        {
            var owner = await AddUserAsync(UserRole.Organizer);
            var admin = await AddUserAsync(UserRole.Admin);
            Event item;
            await using (var db = Context())
            {
                item = Event.Create(owner, EventType.Conference, "Hội nghị kiểm thử", "Mô tả", "Hà Nội", _clock.UtcNow.AddDays(1), _clock.UtcNow.AddDays(1).AddHours(2), 10, _clock.UtcNow).Value!;
                item.AddAgenda("Khai mạc", null, item.StartAt, item.StartAt.AddMinutes(30));
                db.Events.Add(item); await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            }
            await using var first = Scope(); await using var second = Scope();
            var publisher = new EventService(first.Unit, _clock);
            var editor = new EventService(second.Unit, _clock);
            var actor = new EventActor(admin, UserRole.Admin);
            var publish = publisher.PublishAsync(new(owner, UserRole.Organizer), item.Id);
            Task change = operation switch {
                "add" => editor.AddAgendaAsync(actor, item.Id, new("Thảo luận", null, item.StartAt.AddMinutes(30), item.EndAt)),
                "edit" => editor.EditAgendaAsync(actor, item.Id, item.AgendaItems.Single().Id, new("Khai mạc mới", null, item.StartAt, item.StartAt.AddMinutes(45))),
                "delete" => editor.DeleteAgendaAsync(actor, item.Id, item.AgendaItems.Single().Id),
                "time" => editor.EditDraftAsync(actor, item.Id, new(item.Type, item.Title, item.Description, item.Location, item.StartAt.AddDays(1), item.EndAt.AddDays(1), 10)),
                _ => editor.DeleteAsync(actor, item.Id)
            };
            await Task.WhenAll(publish, change);
            await using var verify = Context();
            var stored = await verify.Events.Include(x => x.AgendaItems).SingleAsync(x => x.Id == item.Id, TestContext.Current.CancellationToken);
            if (stored.Status == EventStatus.Published) { Assert.False(stored.IsDeleted); Assert.NotEmpty(stored.AgendaItems); }
            Assert.All(stored.AgendaItems, a => { Assert.True(a.StartAt >= stored.StartAt); Assert.True(a.EndAt <= stored.EndAt); });
            Assert.Equal(stored.Status == EventStatus.Published, (await publish).IsSuccess);
        }
    }

    [Fact]
    public async Task ConcurrentAgendaWrites_CannotOverlap_AndPublishedCapacityCannotDecrease()
    {
        RequireDatabase();
        var owner = await AddUserAsync(UserRole.Organizer); var admin = await AddUserAsync(UserRole.Admin);
        await using var setup = Scope();
        var created = (await new EventService(setup.Unit, _clock).CreateAsync(new(owner, UserRole.Organizer), new(EventType.Event, "Sự kiện mẫu", "Mô tả", "Hà Nội", _clock.UtcNow.AddDays(1), _clock.UtcNow.AddDays(1).AddHours(2), 1))).Value!;
        await using var first = Scope(); await using var second = Scope();
        var data = new AgendaData("Nội dung", null, created.StartAt, created.EndAt);
        var agendas = await Task.WhenAll(new EventService(first.Unit, _clock).AddAgendaAsync(new(owner, UserRole.Organizer), created.Id, data), new EventService(second.Unit, _clock).AddAgendaAsync(new(admin, UserRole.Admin), created.Id, data));
        Assert.Single(agendas, x => x.IsSuccess);
        Assert.True((await new EventService(setup.Unit, _clock).PublishAsync(new(owner, UserRole.Organizer), created.Id)).IsSuccess);
        await using var third = Scope(); await using var fourth = Scope();
        var increases = await Task.WhenAll(new EventService(third.Unit, _clock).EditPublishedAsync(new(owner, UserRole.Organizer), created.Id, new(created.Title, created.Description, created.Location, 3)), new EventService(fourth.Unit, _clock).EditPublishedAsync(new(admin, UserRole.Admin), created.Id, new(created.Title, created.Description, created.Location, 5)));
        Assert.Contains(increases, x => x.IsSuccess);
        await using var verify = Context(); Assert.Equal(5, (await verify.Events.SingleAsync(x => x.Id == created.Id, TestContext.Current.CancellationToken)).Capacity);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StaleTrackedOwner_DemotionOrDeactivationIsObservedAfterLock(bool deactivate)
    {
        RequireDatabase();
        var admin = await AddUserAsync(UserRole.Admin); var owner = await AddUserAsync(UserRole.Organizer);
        await using var creating = Scope(); await using var changing = Scope();
        // Reproduces a request whose cookie validation has already loaded the old role.
        await creating.Unit.Users.FindByIdAsync(owner);
        var change = new UserManagementService(changing.Unit, _clock).ChangeAsync(admin, owner, deactivate ? UserRole.Organizer : UserRole.Attendee, deactivate ? UserStatus.Inactive : UserStatus.Active);
        Assert.True((await change).IsSuccess);
        var create = await new EventService(creating.Unit, _clock).CreateAsync(new(owner, UserRole.Organizer), new(EventType.Event, "Sự kiện mẫu", "Mô tả", "Hà Nội", _clock.UtcNow.AddDays(1), _clock.UtcNow.AddDays(1).AddHours(2), 10));
        Assert.False(create.IsSuccess); Assert.Equal(deactivate ? "Unauthorized" : "Forbidden", create.Error!.Code);
        await using var verify = Context(); Assert.False(await verify.Events.AnyAsync(x => x.OwnerId == owner, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ConcurrentAdminSelfDemotions_KeepOneActiveAdmin()
    {
        RequireDatabase();
        var a = await AddUserAsync(UserRole.Admin); var b = await AddUserAsync(UserRole.Admin);
        await using var first = Scope(); await using var second = Scope();
        var results = await Task.WhenAll(new UserManagementService(first.Unit, _clock).ChangeAsync(a, a, UserRole.Attendee, UserStatus.Active), new UserManagementService(second.Unit, _clock).ChangeAsync(b, b, UserRole.Attendee, UserStatus.Active));
        Assert.Single(results, x => x.IsSuccess); Assert.Single(results, x => x.Error?.Code == "Conflict");
        await using var verify = Context(); Assert.Equal(1, await verify.Users.CountAsync(x => x.Role == UserRole.Admin && x.Status == UserStatus.Active, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ConcurrentCheckIns_PreserveFirstTimestamp_AndRespectExactTimeBoundaries()
    {
        RequireDatabase();
        var owner = await AddUserAsync(UserRole.Organizer); var admin = await AddUserAsync(UserRole.Admin);
        var item = await AddPublishedEventAsync(owner, 5); var user = await AddUserAsync(UserRole.Attendee);
        var registration = (await RegisterAsync(user, item)).Value!;
        await using (var before = Scope())
            Assert.Equal("Chưa đến giờ điểm danh", (await new CheckInService(before.Unit, _clock).CheckAsync(owner, item, "invalid")).Error!.Message);
        _clock.UtcNow = _clock.UtcNow.AddDays(1);
        await using var first = Scope(); await using var second = Scope();
        var results = await Task.WhenAll(new CheckInService(first.Unit, _clock).CheckAsync(owner, item, registration.Code.ToLowerInvariant()), new CheckInService(second.Unit, _clock).CheckAsync(admin, item, registration.Code));
        Assert.Single(results, x => x.IsSuccess); Assert.Single(results, x => x.Error?.Message.StartsWith("Đã điểm danh lúc ") == true);
        await using var verify = Context();
        var stored = await verify.Registrations.SingleAsync(x => x.Id == registration.RegistrationId, TestContext.Current.CancellationToken);
        Assert.Equal(_clock.UtcNow, stored.CheckedInAt);
        _clock.UtcNow = _clock.UtcNow.AddHours(2);
        await using var ended = Scope();
        Assert.Equal("Đã hết giờ điểm danh", (await new CheckInService(ended.Unit, _clock).CheckAsync(owner, item, registration.Code)).Error!.Message);
    }

    [Fact]
    public async Task ManagedSearch_TreatsWildcardsLiterally_AndHugePagesAreEmpty()
    {
        RequireDatabase();
        var owner = await AddUserAsync(UserRole.Organizer);
        var literal = await AddPublishedEventAsync(owner, 5, "Giảm 50% cho sự kiện");
        await AddPublishedEventAsync(owner, 5, "Sự kiện không ký hiệu");
        await using var scope = Scope(); var service = new EventService(scope.Unit, _clock);
        var result = await service.ListAsync(new(owner, UserRole.Organizer), new(Keyword: "%"));
        Assert.Equal(literal, Assert.Single(result.Value!).Id);
        Assert.Empty((await service.ListAsync(new(owner, UserRole.Organizer), new(Page: int.MaxValue))).Value!);
        Assert.Empty((await new PublicEventService(scope.Unit, _clock).SearchAsync(new(Page: int.MaxValue.ToString()))).Value!.Items);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateRacingWithUserChange_HasASerialOutcome(bool deactivate)
    {
        RequireDatabase();
        for (var round = 0; round < 5; round++)
        {
            var admin = await AddUserAsync(UserRole.Admin); var owner = await AddUserAsync(UserRole.Organizer);
            await using var first = Scope(); await using var second = Scope();
            var create = new EventService(first.Unit, _clock).CreateAsync(new(owner, UserRole.Organizer), new(EventType.Event, "Sự kiện mẫu", "Mô tả", "Hà Nội", _clock.UtcNow.AddDays(1), _clock.UtcNow.AddDays(1).AddHours(2), 10));
            var change = new UserManagementService(second.Unit, _clock).ChangeAsync(admin, owner, deactivate ? UserRole.Organizer : UserRole.Attendee, deactivate ? UserStatus.Inactive : UserStatus.Active);
            await Task.WhenAll(create, change);
            Assert.NotEqual((await create).IsSuccess, (await change).IsSuccess);
            await using var verify = Context();
            var user = await verify.Users.SingleAsync(x => x.Id == owner, TestContext.Current.CancellationToken);
            var exists = await verify.Events.AnyAsync(x => x.OwnerId == owner, TestContext.Current.CancellationToken);
            Assert.Equal((await create).IsSuccess, exists);
            if (exists) { Assert.Equal(UserRole.Organizer, user.Role); Assert.Equal(UserStatus.Active, user.Status); }
        }
    }

    [Fact]
    public async Task CapacityIncreaseRacingWithRegistration_DoesNotOversell()
    {
        RequireDatabase();
        var owner = await AddUserAsync(UserRole.Organizer); var user = await AddUserAsync(UserRole.Attendee);
        var item = await AddPublishedEventAsync(owner, 1); var first = await AddUserAsync(UserRole.Attendee);
        Assert.True((await RegisterAsync(first, item)).IsSuccess);
        await using var updating = Scope();
        var increase = new EventService(updating.Unit, _clock).EditPublishedAsync(new(owner, UserRole.Organizer), item, new("Sự kiện kiểm thử", "Mô tả", "Hà Nội", 2));
        var registration = RegisterAsync(user, item);
        await Task.WhenAll(increase, registration);
        Assert.True((await increase).IsSuccess);
        Assert.True((await registration).IsSuccess || (await registration).Error?.Message == "Sự kiện đã đủ chỗ");
        Assert.InRange(await CountAsync(item, RegistrationStatus.Confirmed), 1, 2);
    }

    [Fact]
    public async Task ConcurrentCodeCollisionAcrossEvents_RetriesWithoutLosingEitherRegistration()
    {
        RequireDatabase();
        var owner = await AddUserAsync(UserRole.Organizer);
        var firstEvent = await AddPublishedEventAsync(owner, 5); var secondEvent = await AddPublishedEventAsync(owner, 5);
        var firstUser = await AddUserAsync(UserRole.Attendee); var secondUser = await AddUserAsync(UserRole.Attendee);
        await using var first = Scope(); await using var second = Scope();
        var results = await Task.WhenAll(new RegistrationService(first.Unit, _clock, new CollidingCodes()).RegisterAsync(firstUser, firstEvent), new RegistrationService(second.Unit, _clock, new CollidingCodes()).RegisterAsync(secondUser, secondEvent));
        Assert.All(results, x => Assert.True(x.IsSuccess));
        Assert.Equal(2, results.Select(x => x.Value!.Code).Distinct().Count());
    }

    private sealed class CollidingCodes : IRegistrationCodeGenerator
    {
        private int _attempt;
        public string Generate() => _attempt++ == 0 ? "REG-AAAAAAAAAAAA" : new RegistrationCodeGenerator().Generate();
    }
}
