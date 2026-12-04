using ECMA.Domain.Entities;
using ECMA.Domain.Enums;
using Xunit;

namespace ECMA.Domain.Tests;

/// <summary>
/// Agenda item update/delete and draft header updates (the happy paths that Lab02 does not cover).
/// </summary>
public sealed class AgendaManagementTests
{
    private static readonly DateTime Now = new(2026, 11, 9, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime StartAt = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime EndAt = StartAt.AddHours(4);

    private static Event Draft() =>
        Event.Create(Guid.NewGuid(), EventType.Event, "Hội thảo Kiểm thử phần mềm", "Mô tả", "Hà Nội", StartAt, EndAt, 100, Now).Value!;

    [Fact]
    public void UpdateAgenda_ReplacesValues_WhenValid()
    {
        var item = Draft();
        var agenda = item.AddAgenda("Phiên 1", null, StartAt, StartAt.AddMinutes(30)).Value!;
        var agendaId = agenda.Id;

        var result = item.UpdateAgenda(agendaId, "Phiên đã sửa", "Nội dung mới", StartAt.AddMinutes(30), StartAt.AddMinutes(60));

        Assert.True(result.IsSuccess);
        var updated = Assert.Single(item.AgendaItems);
        Assert.Equal(agendaId, updated.Id);
        Assert.Equal("Phiên đã sửa", updated.Title);
        Assert.Equal("Nội dung mới", updated.Content);
    }

    [Fact]
    public void UpdateAgenda_RejectsOverlapWithOtherItem_ButAllowsOverlapWithItself()
    {
        var item = Draft();
        var first = item.AddAgenda("Phiên 1", null, StartAt, StartAt.AddMinutes(30)).Value!;
        item.AddAgenda("Phiên 2", null, StartAt.AddMinutes(60), StartAt.AddMinutes(90));

        // Overlapping its own previous range is fine (the item is excluded from the conflict scan).
        Assert.True(item.UpdateAgenda(first.Id, "Phiên 1 mới", null, StartAt.AddMinutes(10), StartAt.AddMinutes(55)).IsSuccess);
        // Now reaching into the second item's 60-90 window is a conflict.
        Assert.Equal("Conflict", item.UpdateAgenda(first.Id, "Phiên 1", null, StartAt.AddMinutes(50), StartAt.AddMinutes(70)).Error!.Code);
    }

    [Fact]
    public void UpdateAgenda_AppliesSameValidationAsAdd()
    {
        var item = Draft();
        var agenda = item.AddAgenda("Phiên 1", null, StartAt, StartAt.AddMinutes(30)).Value!;

        Assert.Equal("Agenda", item.UpdateAgenda(agenda.Id, "AB", null, StartAt, StartAt.AddMinutes(30)).Error!.Code);
        Assert.Equal("Agenda", item.UpdateAgenda(agenda.Id, "Phiên", null, StartAt, StartAt.AddMinutes(4)).Error!.Code);
    }

    [Fact]
    public void DeleteAgenda_RemovesItem_AndFreesItsTimeRange()
    {
        var item = Draft();
        var agenda = item.AddAgenda("Phiên 1", null, StartAt, StartAt.AddMinutes(30)).Value!;

        Assert.True(item.DeleteAgenda(agenda.Id).IsSuccess);
        Assert.Empty(item.AgendaItems);
        Assert.True(item.AddAgenda("Phiên mới", null, StartAt, StartAt.AddMinutes(30)).IsSuccess);
    }

    [Fact]
    public void UpdateDraft_UpdatesHeader_WhenTimeStillCoversAgenda()
    {
        var item = Draft();
        item.AddAgenda("Phiên 1", null, StartAt.AddMinutes(60), StartAt.AddMinutes(120));

        var result = item.UpdateDraft(EventType.Conference, "Hội nghị mới", "Mô tả mới", "Đà Nẵng",
            StartAt, EndAt.AddHours(2), 250, Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(EventType.Conference, item.Type);
        Assert.Equal("Hội nghị mới", item.Title);
        Assert.Equal("Đà Nẵng", item.Location);
        Assert.Equal(250, item.Capacity);
        Assert.Equal(EndAt.AddHours(2), item.EndAt);
    }

    [Fact]
    public void UpdateDraft_RejectsInvalidData_WithoutMutatingState()
    {
        var item = Draft();
        var title = item.Title;

        Assert.Equal("Title", item.UpdateDraft(EventType.Event, "Ab", "Mô tả", "Hà Nội", StartAt, EndAt, 100, Now).Error!.Code);
        Assert.Equal("Capacity", item.UpdateDraft(EventType.Event, "Hội thảo", "Mô tả", "Hà Nội", StartAt, EndAt, 0, Now).Error!.Code);
        Assert.Equal(title, item.Title);
        Assert.Equal(100, item.Capacity);
    }

    [Fact]
    public void UpdatePublished_RejectsInvalidText_AndAllowsEqualCapacity()
    {
        var item = Draft();
        Assert.True(item.Publish(Now).IsSuccess);

        Assert.Equal("Title", item.UpdatePublished("Ab", "Mô tả", "Hà Nội", 100, Now).Error!.Code);
        Assert.Equal("Location", item.UpdatePublished("Hội thảo mới", "Mô tả", "  ", 100, Now).Error!.Code);
        Assert.True(item.UpdatePublished("Hội thảo mới", "Mô tả mới", "Đà Nẵng", 100, Now).IsSuccess);
        Assert.Equal("Hội thảo mới", item.Title);
    }

    [Fact]
    public void Publish_AllowsDraftWithValidAgenda()
    {
        var item = Draft();
        item.AddAgenda("Phiên 1", null, StartAt, StartAt.AddMinutes(30));

        var result = item.Publish(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(EventStatus.Published, item.Status);
    }
}
