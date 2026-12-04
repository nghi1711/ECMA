using ECMA.Domain.Entities;
using ECMA.Domain.Enums;
using Xunit;

namespace ECMA.Domain.Tests;

/// <summary>
/// Lab02 Function5 - PublishEvent (8 UTCIDs).
/// Only Draft can be published; startAt must be in the future; a Conference needs at least one agenda item.
/// </summary>
public sealed class PublishEventTests
{
    private static readonly DateTime Now = new(2026, 11, 9, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime StartAt = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime EndAt = StartAt.AddHours(4);
    private const string ValidTitle = "Hội thảo Kiểm thử phần mềm";

    private static Event Draft(EventType type = EventType.Event) =>
        Event.Create(Guid.NewGuid(), type, ValidTitle, "Mô tả", "Hà Nội", StartAt, EndAt, 100, Now).Value!;

    [Fact]
    public void UTCID01_Normal_DraftEventBeforeStart_BecomesPublished()
    {
        var item = Draft();

        Assert.True(item.Publish(Now).IsSuccess);
        Assert.Equal(EventStatus.Published, item.Status);
    }

    [Fact]
    public void UTCID02_Normal_ConferenceWithOneAgendaItem_BecomesPublished()
    {
        var item = Draft(EventType.Conference);
        Assert.True(item.AddAgenda("Khai mạc", null, StartAt, StartAt.AddMinutes(30)).IsSuccess);

        Assert.True(item.Publish(Now).IsSuccess);
        Assert.Equal(EventStatus.Published, item.Status);
        Assert.Single(item.AgendaItems);
    }

    [Fact]
    public void UTCID03_Boundary_OneMinuteBeforeStart_BecomesPublished()
    {
        var item = Draft();

        Assert.True(item.Publish(StartAt.AddMinutes(-1)).IsSuccess);
        Assert.Equal(EventStatus.Published, item.Status);
    }

    [Fact]
    public void UTCID04_Boundary_NowEqualsStartAt_IsRejected()
    {
        var item = Draft();

        var result = item.Publish(StartAt);

        Assert.False(result.IsSuccess);
        Assert.Equal("Conflict", result.Error!.Code);
        Assert.Equal("Thời gian bắt đầu phải ở tương lai. Cập nhật thời gian trước khi công bố", result.Error.Message);
        Assert.Equal(EventStatus.Draft, item.Status);
    }

    [Fact]
    public void UTCID05_Abnormal_NowAfterStartAt_IsRejected()
    {
        var item = Draft();

        var result = item.Publish(StartAt.AddHours(1));

        Assert.False(result.IsSuccess);
        Assert.Equal("Conflict", result.Error!.Code);
        Assert.Equal(EventStatus.Draft, item.Status);
    }

    [Fact]
    public void UTCID06_Abnormal_ConferenceWithoutAgenda_IsRejected()
    {
        var item = Draft(EventType.Conference);

        var result = item.Publish(Now);

        Assert.False(result.IsSuccess);
        Assert.Equal("Conflict", result.Error!.Code);
        Assert.Equal("Hội nghị cần ít nhất một mục chương trình để công bố", result.Error.Message);
    }

    [Fact]
    public void UTCID07_Abnormal_AlreadyPublished_IsRejected()
    {
        var item = Draft();
        Assert.True(item.Publish(Now).IsSuccess);

        var result = item.Publish(Now);

        Assert.False(result.IsSuccess);
        Assert.Equal("Conflict", result.Error!.Code);
        Assert.Equal("Sự kiện không ở trạng thái bản nháp", result.Error.Message);
    }

    [Fact]
    public void UTCID08_Abnormal_AlreadyCancelled_IsRejected()
    {
        var item = Draft();
        Assert.True(item.Publish(Now).IsSuccess);
        Assert.True(item.Cancel("Hủy vì lý do bất khả kháng", Guid.NewGuid(), Now).IsSuccess);

        var result = item.Publish(Now);

        Assert.False(result.IsSuccess);
        Assert.Equal("Conflict", result.Error!.Code);
        Assert.Equal(EventStatus.Cancelled, item.Status);
    }
}
