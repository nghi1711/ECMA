using ECMA.Domain.Enums;
using ECMA.Domain.Interfaces;
using ECMA.Domain.Results;

namespace EMCA.Application.Services;

public sealed class UserManagementService(IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<Result<IReadOnlyList<UserListRow>>> ListAsync(Guid actorId, string? keyword, string? role, string? status, int page, CancellationToken ct = default)
    {
        var actor = await unitOfWork.Users.FindByIdAsync(actorId, ct);
        if (actor is not { Role: UserRole.Admin, Status: UserStatus.Active })
            return Result<IReadOnlyList<UserListRow>>.Failure(Error.Forbidden("Bạn không có quyền thực hiện thao tác này"));
        if (page < 1) return Result<IReadOnlyList<UserListRow>>.Failure(Error.BadRequest("Tham số trang không hợp lệ"));
        if (!QueryParameters.TryKeyword(keyword, out var normalizedKeyword) || !TryEnum<UserRole>(role, out var parsedRole) || !TryEnum<UserStatus>(status, out var parsedStatus))
            return Result<IReadOnlyList<UserListRow>>.Failure(Error.BadRequest("Bộ lọc không hợp lệ"));
        return Result<IReadOnlyList<UserListRow>>.Success(await unitOfWork.Users.ListAsync(normalizedKeyword, parsedRole, parsedStatus, page, ct));
    }

    public async Task<Result> ChangeAsync(Guid actorId, Guid targetId, UserRole role, UserStatus status, CancellationToken ct = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        await unitOfWork.Users.LockAdministrationAsync(ct);
        var actor = await unitOfWork.Users.FindByIdForUpdateAsync(actorId, ct);
        if (actor is not { Status: UserStatus.Active }) return Result.Failure(Error.Unauthorized("Vui lòng đăng nhập bằng tài khoản đang hoạt động"));
        if (actor.Role != UserRole.Admin) return Result.Failure(Error.Forbidden("Bạn không có quyền thực hiện thao tác này"));
        var target = await unitOfWork.Users.FindByIdForUpdateAsync(targetId, ct);
        if (target is null) return Result.Failure(Error.NotFound("Không tìm thấy dữ liệu"));
        if (!Enum.IsDefined(role) || !Enum.IsDefined(status)) return Result.Failure(Error.BadRequest("Dữ liệu không hợp lệ"));
        if (target.Role == role && target.Status == status) return Result.Success();
        if (target.Role == UserRole.Admin && target.Status == UserStatus.Active && (role != UserRole.Admin || status != UserStatus.Active) &&
            await unitOfWork.Users.CountActiveAdminsAsync(ct) <= 1)
            return Result.Failure(Error.Conflict("Phải còn ít nhất một Admin đang hoạt động"));
        var now = clock.UtcNow;
        if (target.Role is UserRole.Admin or UserRole.Organizer && (role == UserRole.Attendee || status == UserStatus.Inactive) &&
            await unitOfWork.Events.HasUnfinishedForOwnerAsync(targetId, now, ct))
            return Result.Failure(Error.Conflict("Chủ sở hữu còn sự kiện chưa kết thúc hoặc bản nháp"));
        target.SetRole(role);
        target.SetStatus(status);
        // Current roles are reloaded on every request; only password changes rotate the stamp.
        await unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    private static bool TryEnum<T>(string? raw, out T? value) where T : struct, Enum
    {
        value = null;
        if (raw is null or "All") return true;
        if (!Enum.GetNames<T>().Contains(raw, StringComparer.Ordinal) || !Enum.TryParse<T>(raw, out var parsed)) return false;
        value = parsed;
        return true;
    }
}
