using ECMA.Domain.Entities;
using ECMA.Domain.Enums;
using ECMA.Domain.Results;
using Xunit;

namespace ECMA.Domain.Tests;

/// <summary>
/// Lab02 Function3 - CreateEvent (19 UTCIDs).
/// Title 5-100 chars; capacity 1-10000; startAt &gt; now; 5 min &lt;= duration &lt;= 30 days;
/// UTC whole-minute times; result status = Draft.
/// </summary>
public sealed class CreateEventTests
{
    private const string ValidTitle = "Hội thảo Kiểm thử phần mềm";
    private const string ValidDescription = "Mô tả sự kiện";
    private const string ValidLocation = "Hà Nội";

    private static readonly DateTime Now = new(2026, 11, 9, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime StartAt = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime EndAt = StartAt.AddHours(3);

    private static Result<Event> Make(
        EventType type = EventType.Event,
        string? title = null,
        string? description = null,
        string? location = null,
        DateTime? startAt = null,
        DateTime? endAt = null,
        int capacity = 100) =>
        Event.Create(Guid.NewGuid(), type, title ?? ValidTitle, description ?? ValidDescription, location ?? ValidLocation,
            startAt ?? StartAt, endAt ?? EndAt, capacity, Now);

    [Fact]
    public void UTCID01_Normal_ValidEvent_IsDraft()
    {
        var result = Make(EventType.Event);

        Assert.True(result.IsSuccess);
        Assert.Equal(EventStatus.Draft, result.Value!.Status);
    }

    [Fact]
    public void UTCID02_Normal_ValidConference_IsDraft()
    {
        var result = Make(EventType.Conference);

        Assert.True(result.IsSuccess);
        Assert.Equal(EventStatus.Draft, result.Value!.Status);
    }

    [Fact]
    public void UTCID03_Boundary_TitleOfFiveCharacters_IsValid()
    {
        var result = Make(title: "Hội 1");

        Assert.True(result.IsSuccess);
        Assert.Equal(EventStatus.Draft, result.Value!.Status);
    }

    [Fact]
    public void UTCID04_Boundary_TitleOfFourCharacters_IsRejected()
    {
        var result = Make(title: "Test");

        Assert.False(result.IsSuccess);
        Assert.Equal("Title", result.Error!.Code);
        Assert.Equal("Tiêu đề phải có từ 5 đến 100 ký tự", result.Error.Message);
    }

    [Fact]
    public void UTCID05_Boundary_TitleOfOneHundredCharacters_IsValid()
    {
        var result = Make(title: new string('a', 100));

        Assert.True(result.IsSuccess);
        Assert.Equal(EventStatus.Draft, result.Value!.Status);
    }

    [Fact]
    public void UTCID06_Boundary_TitleOfOneHundredAndOneCharacters_IsRejected()
    {
        var result = Make(title: new string('a', 101));

        Assert.False(result.IsSuccess);
        Assert.Equal("Title", result.Error!.Code);
    }

    [Fact]
    public void UTCID07_Abnormal_TitleOfSpacesOnly_IsRejected()
    {
        var result = Make(title: "      ");

        Assert.False(result.IsSuccess);
        Assert.Equal("Title", result.Error!.Code);
    }

    [Fact]
    public void UTCID08_Boundary_CapacityOfOne_IsValid()
    {
        var result = Make(capacity: 1);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value!.Capacity);
    }

    [Fact]
    public void UTCID09_Boundary_CapacityOfZero_IsRejected()
    {
        var result = Make(capacity: 0);

        Assert.False(result.IsSuccess);
        Assert.Equal("Capacity", result.Error!.Code);
        Assert.Equal("Sức chứa phải từ 1 đến 10000", result.Error.Message);
    }

    [Fact]
    public void UTCID10_Boundary_CapacityOfTenThousand_IsValid()
    {
        var result = Make(capacity: 10000);

        Assert.True(result.IsSuccess);
        Assert.Equal(10000, result.Value!.Capacity);
    }

    [Fact]
    public void UTCID11_Boundary_CapacityAboveMaximum_IsRejected()
    {
        var result = Make(capacity: 10001);

        Assert.False(result.IsSuccess);
        Assert.Equal("Capacity", result.Error!.Code);
    }

    [Fact]
    public void UTCID12_Boundary_StartAtEqualsNow_IsRejected()
    {
        var result = Make(startAt: Now);

        Assert.False(result.IsSuccess);
        Assert.Equal("Time", result.Error!.Code);
        Assert.Equal("Thời gian sự kiện không hợp lệ", result.Error.Message);
    }

    [Fact]
    public void UTCID13_Boundary_DurationOfFiveMinutes_IsValid()
    {
        var result = Make(startAt: StartAt, endAt: StartAt.AddMinutes(5));

        Assert.True(result.IsSuccess);
        Assert.Equal(EventStatus.Draft, result.Value!.Status);
    }

    [Fact]
    public void UTCID14_Boundary_DurationOfFourMinutes_IsRejected()
    {
        var result = Make(startAt: StartAt, endAt: StartAt.AddMinutes(4));

        Assert.False(result.IsSuccess);
        Assert.Equal("Time", result.Error!.Code);
    }

    [Fact]
    public void UTCID15_Boundary_DurationOfThirtyDays_IsValid()
    {
        var result = Make(startAt: StartAt, endAt: StartAt.AddDays(30));

        Assert.True(result.IsSuccess);
        Assert.Equal(EventStatus.Draft, result.Value!.Status);
    }

    [Fact]
    public void UTCID16_Boundary_DurationExceedingThirtyDays_IsRejected()
    {
        var result = Make(startAt: StartAt, endAt: StartAt.AddDays(30).AddMinutes(1));

        Assert.False(result.IsSuccess);
        Assert.Equal("Time", result.Error!.Code);
    }

    [Fact]
    public void UTCID17_Abnormal_EndAtBeforeStartAt_IsRejected()
    {
        var result = Make(startAt: StartAt, endAt: StartAt.AddHours(-1));

        Assert.False(result.IsSuccess);
        Assert.Equal("Time", result.Error!.Code);
    }

    [Fact]
    public void UTCID18_Abnormal_StartAtWithSeconds_IsRejected()
    {
        var result = Make(startAt: StartAt.AddSeconds(30));

        Assert.False(result.IsSuccess);
        Assert.Equal("Time", result.Error!.Code);
    }

    [Fact]
    public void UTCID19_Abnormal_UndefinedEventType_IsRejected()
    {
        var result = Make(type: (EventType)9);

        Assert.False(result.IsSuccess);
        Assert.Equal("Time", result.Error!.Code);
    }
}
