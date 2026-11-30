using System.Text;
using System.Text.RegularExpressions;
using ECMA.Domain.Enums;
using ECMA.Domain.Interfaces;
using ECMA.Domain.Results;

namespace EMCA.Application.Services;

// SRS 4.4: authorization and time precede registration-code lookup.
public sealed class CheckInService(IUnitOfWork unitOfWork, IClock clock)
{
    private static readonly Regex CodePattern = new(@"^REG-[A-Z0-9]{12}$", RegexOptions.CultureInvariant);

    public static string NormalizeCode(string? raw)
    {
        var text = (raw ?? "").Normalize(NormalizationForm.FormC).Trim();
        return new string(text.Select(c => c is >= 'a' and <= 'z' ? (char)(c - 32) : c).ToArray());
    }

    public async Task<Result> CanOpenAsync(Guid actorId, Guid eventId, CancellationToken ct = default)
    {
        var actor = await unitOfWork.Users.FindByIdAsync(actorId, ct);
        var item = await unitOfWork.Events.FindAsync(eventId, false, ct);
        if (item is null || !await EventAccessPolicy.CanViewAsync(unitOfWork, actor, item, clock.UtcNow, ct))
            return Result.Failure(Error.NotFound("Không tìm thấy dữ liệu"));
        return EventAccessPolicy.CanManage(actor, item) ? Result.Success()
            : Result.Failure(Error.Forbidden("Bạn không có quyền thực hiện thao tác này"));
    }

    public async Task<Result<string>> CheckAsync(Guid actorId, Guid eventId, string? rawCode, CancellationToken ct = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        var actor = await unitOfWork.Users.FindByIdForUpdateAsync(actorId, ct);
        var item = await unitOfWork.Events.FindAsync(eventId, true, ct);
        var now = clock.UtcNow;
        if (actor is not { Status: UserStatus.Active }) return Result<string>.Failure(Error.Unauthorized("Vui lòng đăng nhập bằng tài khoản đang hoạt động"));
        if (item is null || !await EventAccessPolicy.CanViewAsync(unitOfWork, actor, item, now, ct))
            return Result<string>.Failure(Error.NotFound("Không tìm thấy dữ liệu"));
        if (!EventAccessPolicy.CanManage(actor, item))
            return Result<string>.Failure(Error.Forbidden("Bạn không có quyền thực hiện thao tác này"));
        if (item.Status is EventStatus.Draft or EventStatus.Cancelled)
            return Result<string>.Failure(Error.Conflict("Sự kiện không cho phép điểm danh"));
        if (now < item.StartAt) return Result<string>.Failure(Error.Conflict("Chưa đến giờ điểm danh"));
        if (now >= item.EndAt) return Result<string>.Failure(Error.Conflict("Đã hết giờ điểm danh"));
        var code = NormalizeCode(rawCode);
        if (!CodePattern.IsMatch(code)) return Result<string>.Failure(Error.BadRequest("Mã đăng ký không hợp lệ"));
        var registration = await unitOfWork.Registrations.FindByCodeAsync(code, ct);
        if (registration is null) return Result<string>.Failure(Error.NotFound("Không tìm thấy mã đăng ký"));
        if (registration.EventId != eventId) return Result<string>.Failure(Error.Conflict("Mã đăng ký không thuộc sự kiện này"));
        if (registration.Status == RegistrationStatus.Cancelled) return Result<string>.Failure(Error.Conflict("Đăng ký đã bị hủy"));
        if (registration.CheckedInAt is not null)
            return Result<string>.Failure(Error.Conflict("Đã điểm danh lúc " + registration.CheckedInAt.Value.AddHours(7).ToString("dd/MM/yyyy HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)));
        registration.RecordCheckIn(actorId, now);
        var attendee = await unitOfWork.Users.FindByIdAsync(registration.UserId, ct);
        await unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result<string>.Success("Điểm danh thành công: " + attendee?.Username + " - " + attendee?.FullName);
    }
}
