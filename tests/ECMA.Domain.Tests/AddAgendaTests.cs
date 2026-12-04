using ECMA.Domain.Entities;
using ECMA.Domain.Enums;
using Xunit;

namespace ECMA.Domain.Tests;

/// <summary>
/// Lab02 Function4 - AddAgenda (17 UTCIDs).
/// Agenda title 3-100 chars, content &lt;= 1000 chars, duration &gt;= 5 min, inside event time,
/// no overlap, at most 50 items, only while the event is Draft.
/// Precondition: Draft event 10/11/2026 08:00-12:00Z already holding one item 08:00-08:30Z.
/// </summary>
public sealed class AddAgendaTests
{
    private static readonly DateTime Now = new(2026, 11, 9, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime EventStart = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime EventEnd = new(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc);

    private static Event DraftEvent()
    {
        var item = Event.Create(Guid.NewGuid(), EventType.Event, "Hội thảo Kiểm thử phần mềm", "Mô tả", "Hà Nội",
            EventStart, EventEnd, 100, Now).Value!;
        Assert.True(item.AddAgenda("Phiên mở đầu", null, EventStart, EventStart.AddMinutes(30)).IsSuccess);
        return item;
    }

    [Fact]
    public void UTCID01_Normal_ValidItem_IsAdded()
    {
        var item = DraftEvent();

        var result = item.AddAgenda("Phiên 1", null, EventStart.AddMinutes(30), EventStart.AddMinutes(90));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, item.AgendaItems.Count);
    }

    [Fact]
    public void UTCID02_Normal_ValidItemWithContent_IsAdded()
    {
        var item = DraftEvent();

        var result = item.AddAgenda("Phiên 1", "Diễn giả: TS. Nguyễn Văn B", EventStart.AddMinutes(30), EventStart.AddMinutes(90));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, item.AgendaItems.Count);
    }

    [Fact]
    public void UTCID03_Boundary_TitleOfThreeCharacters_IsAccepted()
    {
        var item = DraftEvent();

        Assert.True(item.AddAgenda("ABC", null, EventStart.AddMinutes(30), EventStart.AddMinutes(90)).IsSuccess);
    }

    [Fact]
    public void UTCID04_Boundary_TitleOfTwoCharacters_IsRejected()
    {
        var item = DraftEvent();

        var result = item.AddAgenda("AB", null, EventStart.AddMinutes(30), EventStart.AddMinutes(90));

        Assert.False(result.IsSuccess);
        Assert.Equal("Agenda", result.Error!.Code);
        Assert.Equal("Mục chương trình không hợp lệ", result.Error.Message);
    }

    [Fact]
    public void UTCID05_Boundary_TitleOfOneHundredCharacters_IsAccepted()
    {
        var item = DraftEvent();

        Assert.True(item.AddAgenda(new string('a', 100), null, EventStart.AddMinutes(30), EventStart.AddMinutes(90)).IsSuccess);
    }

    [Fact]
    public void UTCID06_Boundary_TitleOfOneHundredAndOneCharacters_IsRejected()
    {
        var item = DraftEvent();

        var result = item.AddAgenda(new string('a', 101), null, EventStart.AddMinutes(30), EventStart.AddMinutes(90));

        Assert.False(result.IsSuccess);
        Assert.Equal("Agenda", result.Error!.Code);
    }

    [Fact]
    public void UTCID07_Boundary_ContentOfOneThousandCharacters_IsAccepted()
    {
        var item = DraftEvent();

        Assert.True(item.AddAgenda("Phiên 1", new string('a', 1000), EventStart.AddMinutes(30), EventStart.AddMinutes(90)).IsSuccess);
    }

    [Fact]
    public void UTCID08_Boundary_ContentOfOneThousandAndOneCharacters_IsRejected()
    {
        var item = DraftEvent();

        var result = item.AddAgenda("Phiên 1", new string('a', 1001), EventStart.AddMinutes(30), EventStart.AddMinutes(90));

        Assert.False(result.IsSuccess);
        Assert.Equal("Agenda", result.Error!.Code);
    }

    [Fact]
    public void UTCID09_Boundary_DurationOfFiveMinutes_IsAccepted()
    {
        var item = DraftEvent();

        Assert.True(item.AddAgenda("Phiên 1", null, EventStart.AddMinutes(30), EventStart.AddMinutes(35)).IsSuccess);
    }

    [Fact]
    public void UTCID10_Boundary_DurationOfFourMinutes_IsRejected()
    {
        var item = DraftEvent();

        var result = item.AddAgenda("Phiên 1", null, EventStart.AddMinutes(30), EventStart.AddMinutes(34));

        Assert.False(result.IsSuccess);
        Assert.Equal("Agenda", result.Error!.Code);
    }

    [Fact]
    public void UTCID11_Boundary_EndingExactlyAtEventEnd_IsAccepted()
    {
        var item = DraftEvent();

        Assert.True(item.AddAgenda("Phiên 1", null, EventEnd.AddMinutes(-30), EventEnd).IsSuccess);
    }

    [Fact]
    public void UTCID12_Abnormal_EndingAfterEventEnd_IsRejected()
    {
        var item = DraftEvent();

        var result = item.AddAgenda("Phiên 1", null, EventEnd.AddMinutes(-10), EventEnd.AddMinutes(10));

        Assert.False(result.IsSuccess);
        Assert.Equal("Agenda", result.Error!.Code);
    }

    [Fact]
    public void UTCID13_Abnormal_StartingBeforeEventStart_IsRejected()
    {
        var item = DraftEvent();

        var result = item.AddAgenda("Phiên 1", null, EventStart.AddMinutes(-30), EventStart);

        Assert.False(result.IsSuccess);
        Assert.Equal("Agenda", result.Error!.Code);
    }

    [Fact]
    public void UTCID14_Abnormal_OverlappingExistingItem_IsConflict()
    {
        var item = DraftEvent();

        var result = item.AddAgenda("Phiên 1", null, EventStart.AddMinutes(15), EventStart.AddMinutes(60));

        Assert.False(result.IsSuccess);
        Assert.Equal("Conflict", result.Error!.Code);
        Assert.Equal("Mục chương trình bị chồng lấn", result.Error.Message);
    }

    [Fact]
    public void UTCID15_Abnormal_StartAtWithSeconds_IsRejected()
    {
        var item = DraftEvent();

        var result = item.AddAgenda("Phiên 1", null, EventStart.AddMinutes(30).AddSeconds(30), EventStart.AddMinutes(90));

        Assert.False(result.IsSuccess);
        Assert.Equal("Agenda", result.Error!.Code);
    }

    [Fact]
    public void UTCID16_Boundary_FiftyItemLimit_IsEnforced()
    {
        var item = Event.Create(Guid.NewGuid(), EventType.Event, "Hội thảo Kiểm thử phần mềm", "Mô tả", "Hà Nội",
            EventStart, EventStart.AddHours(10), 100, Now).Value!;

        for (var index = 0; index < 50; index++)
        {
            var start = EventStart.AddMinutes(index * 5);
            Assert.True(item.AddAgenda("Phiên", null, start, start.AddMinutes(5)).IsSuccess);
        }

        var result = item.AddAgenda("Phiên 1", null, EventStart.AddMinutes(400), EventStart.AddMinutes(415));

        Assert.False(result.IsSuccess);
        Assert.Equal("Conflict", result.Error!.Code);
        Assert.Equal("Chương trình chỉ được tối đa 50 mục", result.Error.Message);
        Assert.Equal(50, item.AgendaItems.Count);
    }

    [Fact]
    public void UTCID17_Abnormal_PublishedEvent_IsLocked()
    {
        var item = DraftEvent();
        Assert.True(item.Publish(Now).IsSuccess);

        var result = item.AddAgenda("Phiên 1", null, EventStart.AddMinutes(30), EventStart.AddMinutes(90));

        Assert.False(result.IsSuccess);
        Assert.Equal("Conflict", result.Error!.Code);
        Assert.Equal("Chương trình đã bị khóa", result.Error.Message);
    }
}
