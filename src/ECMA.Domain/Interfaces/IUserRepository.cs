using ECMA.Domain.Entities;
using ECMA.Domain.Enums;

namespace ECMA.Domain.Interfaces;

public sealed record UserListRow(Guid Id, string Username, string FullName, UserRole Role, UserStatus Status, DateTime CreatedAt);

public interface IUserRepository
{
    Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<User?> FindByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default);
    Task<User?> FindByUsernameAsync(string normalizedUsername, CancellationToken cancellationToken = default);
    Task<bool> UsernameExistsAsync(string normalizedUsername, CancellationToken cancellationToken = default);
    void Add(User user);
    Task LockAdministrationAsync(CancellationToken cancellationToken = default);
    Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserListRow>> ListAsync(string? keyword, UserRole? role, UserStatus? status, int page, CancellationToken cancellationToken = default);

    Task<bool> TryUpdatePasswordAsync(
        Guid userId,
        string expectedHash,
        string expectedSecurityStamp,
        string newHash,
        string newSecurityStamp,
        CancellationToken cancellationToken = default);
}
