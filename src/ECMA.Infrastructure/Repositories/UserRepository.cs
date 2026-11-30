using ECMA.Domain.Entities;
using ECMA.Domain.Enums;
using ECMA.Domain.Interfaces;
using ECMA.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ECMA.Infrastructure.Repositories;

public sealed class UserRepository(EcmaDbContext context) : IUserRepository
{
    public async Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await context.Users.FindAsync([id], cancellationToken);
    }

    public async Task<User?> FindByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await context.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM users WHERE id = {id} FOR UPDATE", cancellationToken);
        var user = await context.Users.FindAsync([id], cancellationToken);
        // Cookie validation may already have tracked this user before waiting for the lock.
        if (user is not null) await context.Entry(user).ReloadAsync(cancellationToken);
        return user;
    }

    public async Task<User?> FindByUsernameAsync(string normalizedUsername, CancellationToken cancellationToken = default)
    {
        return await context.Users.FirstOrDefaultAsync(u => u.Username == normalizedUsername, cancellationToken);
    }

    public async Task<bool> UsernameExistsAsync(string normalizedUsername, CancellationToken cancellationToken = default)
    {
        return await context.Users.AnyAsync(u => u.Username == normalizedUsername, cancellationToken);
    }

    public void Add(User user)
    {
        context.Users.Add(user);
    }

    public Task LockAdministrationAsync(CancellationToken cancellationToken = default) =>
        context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(91735122)", cancellationToken);

    public Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken = default) =>
        context.Users.CountAsync(x => x.Role == UserRole.Admin && x.Status == UserStatus.Active, cancellationToken);

    public async Task<IReadOnlyList<UserListRow>> ListAsync(string? keyword, UserRole? role, UserStatus? status, int page, CancellationToken cancellationToken = default)
    {
        if (page > int.MaxValue / 20) return [];
        var query = context.Users.AsNoTracking();
        if (!string.IsNullOrEmpty(keyword))
        {
            var search = keyword.ToLowerInvariant();
            query = query.Where(x => x.Username.ToLower().Contains(search) || x.FullName.ToLower().Contains(search));
        }
        if (role is not null) query = query.Where(x => x.Role == role);
        if (status is not null) query = query.Where(x => x.Status == status);
        return await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id).Skip((page - 1) * 20).Take(20)
            .Select(x => new UserListRow(x.Id, x.Username, x.FullName, x.Role, x.Status, x.CreatedAt)).ToListAsync(cancellationToken);
    }

    public async Task<bool> TryUpdatePasswordAsync(
        Guid userId,
        string expectedHash,
        string expectedSecurityStamp,
        string newHash,
        string newSecurityStamp,
        CancellationToken cancellationToken = default)
    {
        var affected = await context.Users
            .Where(u => u.Id == userId && u.PasswordHash == expectedHash && u.SecurityStamp == expectedSecurityStamp)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(u => u.PasswordHash, newHash)
                .SetProperty(u => u.SecurityStamp, newSecurityStamp), cancellationToken);
        return affected == 1;
    }
}
