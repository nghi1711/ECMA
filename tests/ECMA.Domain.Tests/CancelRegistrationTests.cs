using ECMA.Domain.Entities;
using ECMA.Domain.Enums;
using Xunit;

namespace ECMA.Domain.Tests;

/// <summary>
/// Lab02 Function6 - CancelRegistration (14 UTCIDs).
/// Cancel only before start; not for Draft/Cancelled events or checked-in registrations;
/// Manager reason 1-200 chars; Self reason is always the fixed system message.
/// Precondition: Published event starting 10/11/2026 08:00Z with a Confirmed registration.
/// </summary>
public sealed class CancelRegistrationTests
{
    private static readonly DateTime Now = new(2026, 11, 9, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime StartAt = new(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime EndAt = StartAt.AddHours(4);
    private static readonly Guid Actor = Guid.NewGuid();
    private const string ManagerReason = "Sai thông tin đăng ký";
    private const string SelfCancelReason = "Người tham dự tự hủy";

    private static Event Draft(EventType type = EventType.Event) =>
        Event.Create(Guid.NewGuid(), type, "Hội thảo Kiểm thử phần mềm", "Mô tả", "Hà Nội", StartAt, EndAt, 100, Now).Value!;

    private static Event Published()
    {
        var item = Draft();
        Assert.True(item.Publish(Now).IsSuccess);
        return item;
    }

    private static Registration Confirmed(Event item) => new(item.Id, Actor, "REG-ABCDEFGHJKLM", Now);

    [Fact]
    public void UTCID01_Normal_SelfCancelWithoutReason_UsesSystemReason()
    {
        var item = Published();
        var registration = Confirmed(item);

        var result = registration.Cancel(item, CancelSource.Self, Actor, null, Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(RegistrationStatus.Cancelled, registration.Status);
        Assert.Equal(CancelSource.Self, registration.CancelSource);
        Assert.Equal(SelfCancelReason, registration.CancelReason);
        Assert.Equal(Now, registration.CancelledAt);
        Assert.Equal(Actor, registration.CancelledBy);
    }

    [Fact]
    public void UTCID02_Normal_ManagerCancelWithReason_StoresTrimmedReason()
    {
        var item = Published();
        var registration = Confirmed(item);

        var result = registration.Cancel(item, CancelSource.Manager, Actor, ManagerReason, Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(RegistrationStatus.Cancelled, registration.Status);
        Assert.Equal(CancelSource.Manager, registration.CancelSource);
        Assert.Equal(ManagerReason, registration.CancelReason);
    }

    [Fact]
    public void UTCID03_Boundary_ManagerReasonOfOneCharacter_IsAccepted()
    {
        var item = Published();
        var registration = Confirmed(item);

        var result = registration.Cancel(item, CancelSource.Manager, Actor, "X", Now);

        Assert.True(result.IsSuccess);
        Assert.Equal("X", registration.CancelReason);
    }

    [Fact]
    public void UTCID04_Boundary_ManagerReasonOfTwoHundredCharacters_IsAccepted()
    {
        var reason = new string('a', 200);
        var item = Published();
        var registration = Confirmed(item);

        var result = registration.Cancel(item, CancelSource.Manager, Actor, reason, Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(reason, registration.CancelReason);
    }

    [Fact]
    public void UTCID05_Boundary_ManagerReasonOfTwoHundredAndOneCharacters_IsRejected()
    {
        var item = Published();
        var registration = Confirmed(item);

        var result = registration.Cancel(item, CancelSource.Manager, Actor, new string('a', 201), Now);

        Assert.False(result.IsSuccess);
        Assert.Equal("Reason", result.Error!.Code);
        Assert.Equal("Lý do hủy phải có từ 1 đến 200 ký tự", result.Error.Message);
        Assert.Equal(RegistrationStatus.Confirmed, registration.Status);
    }

    [Fact]
    public void UTCID06_Abnormal_ManagerNullReason_IsRejected()
    {
        var item = Published();
        var registration = Confirmed(item);

        var result = registration.Cancel(item, CancelSource.Manager, Actor, null, Now);

        Assert.False(result.IsSuccess);
        Assert.Equal("Reason", result.Error!.Code);
        Assert.Equal("Lý do hủy phải có từ 1 đến 200 ký tự", result.Error.Message);
    }

    [Fact]
    public void UTCID07_Abnormal_ManagerWhitespaceReason_IsRejected()
    {
        var item = Published();
        var registration = Confirmed(item);

        var result = registration.Cancel(item, CancelSource.Manager, Actor, "   ", Now);

        Assert.False(result.IsSuccess);
        Assert.Equal("Reason", result.Error!.Code);
        Assert.Equal("Lý do hủy phải có từ 1 đến 200 ký tự", result.Error.Message);
    }

    [Fact]
    public void UTCID08_Abnormal_SelfReasonIsIgnoredEvenWhenOverlong()
    {
        var item = Published();
        var registration = Confirmed(item);

        var result = registration.Cancel(item, CancelSource.Self, Actor, new string('a', 201), Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(SelfCancelReason, registration.CancelReason);
    }

    [Fact]
    public void UTCID09_Boundary_OneMinuteBeforeStart_IsAccepted()
    {
        var item = Published();
        var registration = Confirmed(item);

        var result = registration.Cancel(item, CancelSource.Manager, Actor, ManagerReason, StartAt.AddMinutes(-1));

        Assert.True(result.IsSuccess);
        Assert.Equal(ManagerReason, registration.CancelReason);
    }

    [Fact]
    public void UTCID10_Boundary_NowEqualsStartAt_IsRejected()
    {
        var item = Published();
        var registration = Confirmed(item);

        var result = registration.Cancel(item, CancelSource.Manager, Actor, ManagerReason, StartAt);

        Assert.False(result.IsSuccess);
        Assert.Equal("Conflict", result.Error!.Code);
        Assert.Equal("Đã bắt đầu sự kiện. Không thể hủy đăng ký", result.Error.Message);
        Assert.Equal(RegistrationStatus.Confirmed, registration.Status);
    }

    [Fact]
    public void UTCID11_Abnormal_AfterEventEnded_IsRejected()
    {
        var item = Published();
        var registration = Confirmed(item);

        var result = registration.Cancel(item, CancelSource.Manager, Actor, ManagerReason, EndAt);

        Assert.False(result.IsSuccess);
        Assert.Equal("Conflict", result.Error!.Code);
        Assert.Equal("Đã bắt đầu sự kiện. Không thể hủy đăng ký", result.Error.Message);
    }

    [Fact]
    public void UTCID12_Abnormal_DraftEvent_IsRejected()
    {
        var item = Draft();
        var registration = Confirmed(item);

        var result = registration.Cancel(item, CancelSource.Manager, Actor, ManagerReason, Now);

        Assert.False(result.IsSuccess);
        Assert.Equal("Conflict", result.Error!.Code);
        Assert.Equal("Sự kiện không cho phép hủy đăng ký", result.Error.Message);
    }

    [Fact]
    public void UTCID13_Abnormal_CancelledEvent_IsRejected()
    {
        var item = Published();
        Assert.True(item.Cancel("Hủy vì lý do bất khả kháng", Guid.NewGuid(), Now).IsSuccess);
        var registration = Confirmed(item);

        var result = registration.Cancel(item, CancelSource.Manager, Actor, ManagerReason, Now);

        Assert.False(result.IsSuccess);
        Assert.Equal("Conflict", result.Error!.Code);
        Assert.Equal("Sự kiện không cho phép hủy đăng ký", result.Error.Message);
    }

    [Fact]
    public void UTCID14_Abnormal_CheckedInRegistration_IsRejected()
    {
        var item = Published();
        var registration = Confirmed(item);
        registration.RecordCheckIn(Actor, Now);

        var result = registration.Cancel(item, CancelSource.Manager, Actor, ManagerReason, Now);

        Assert.False(result.IsSuccess);
        Assert.Equal("Conflict", result.Error!.Code);
        Assert.Equal("Không thể hủy đăng ký đã điểm danh", result.Error.Message);
        Assert.Equal(RegistrationStatus.Confirmed, registration.Status);
    }
}
