using ECMA.Domain.Entities;
using ECMA.Domain.Enums;
using ECMA.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ECMA.Infrastructure.Data;

// Public credentials are exclusively for disposable Development/Testing databases.
public sealed class TestDataSeeder(EcmaDbContext db, IPasswordService passwords, ISecurityStampGenerator stamps, IClock clock)
{
    public const string Password = "EcmaTest123";

    // Whole-token match on _/- separators: ecma_test / ecma_test_web / ecma-dev pass;
    // ecma_latest / ecma_contest / devices_prod fail. ponytail: no fixed allowlist / widen if a real DB name needs it.
    public static bool IsDisposableDatabaseName(string name) =>
        name.Split(['_', '-'], StringSplitOptions.RemoveEmptyEntries)
            .Any(token => token.Equals("dev", StringComparison.OrdinalIgnoreCase) || token.Equals("test", StringComparison.OrdinalIgnoreCase));

    public void RequireDisposableDatabase()
    {
        var name = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString()).Database ?? "";
        if (!IsDisposableDatabaseName(name))
            throw new InvalidOperationException("Chỉ được seed/reset kiểm thử trên CSDL có tên chứa token dev hoặc test.");
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        RequireDisposableDatabase();
        await db.Database.MigrateAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(91735123)", ct);
        var definitions = new[] {
            ("admin_test", UserRole.Admin, UserStatus.Active), ("admin_two", UserRole.Admin, UserStatus.Active),
            ("organizer_one", UserRole.Organizer, UserStatus.Active), ("organizer_two", UserRole.Organizer, UserStatus.Active),
            ("attendee_one", UserRole.Attendee, UserStatus.Active), ("attendee_two", UserRole.Attendee, UserStatus.Active),
            ("attendee_three", UserRole.Attendee, UserStatus.Active), ("inactive_user", UserRole.Attendee, UserStatus.Inactive)
        };
        foreach (var (username, role, status) in definitions)
            if (!await db.Users.AnyAsync(x => x.Username == username, ct))
                db.Users.Add(new User(username, passwords.HashPassword(Password), stamps.GenerateStamp(), "Kiểm thử " + username, role, status, clock.UtcNow));
        await db.SaveChangesAsync(ct);
        var owner = await db.Users.SingleAsync(x => x.Username == "organizer_one", ct);
        if (await db.Events.AnyAsync(x => x.OwnerId == owner.Id, ct)) { await tx.CommitAsync(ct); return; }
        var attendeeUsers = await db.Users.Where(x => x.Username.StartsWith("attendee_")).ToListAsync(ct);
        var attendees = new[] { "attendee_one", "attendee_two", "attendee_three" }.Select(name => attendeeUsers.Single(x => x.Username == name)).ToArray();
        var now = new DateTime(clock.UtcNow.Ticks / TimeSpan.TicksPerMinute * TimeSpan.TicksPerMinute, DateTimeKind.Utc);
        Event Make(string title, EventType type = EventType.Event, int day = 1, int capacity = 20)
        {
            var start = now.AddDays(day);
            var item = Event.Create(owner.Id, type, title, "Sự kiện mẫu kiểm thử ECMA", "Hội trường kiểm thử, Việt Nam", start, start.AddHours(2), capacity, now.AddDays(-10)).Value!;
            db.Events.Add(item);
            return item;
        }
        Registration Register(Event item, int attendee, string suffix)
        {
            var registration = new Registration(item.Id, attendees[attendee].Id, "REG-" + suffix.PadLeft(12, '0'), now.AddDays(-5));
            db.Registrations.Add(registration);
            return registration;
        }
        Make("Bản nháp sự kiện");
        Make("Hội nghị thiếu chương trình", EventType.Conference);
        var conference = Make("Hội nghị có chương trình", EventType.Conference);
        conference.AddAgenda("Khai mạc", "Diễn giả kiểm thử", conference.StartAt, conference.StartAt.AddMinutes(30));
        conference.AddAgenda("Thảo luận", null, conference.StartAt.AddMinutes(30), conference.EndAt);
        conference.Publish(now);
        var open = Make("Sự kiện sắp tới còn chỗ"); open.Publish(now);
        Register(open, 0, "1");
        Register(open, 1, "2").Cancel(open, CancelSource.Self, attendees[1].Id, null, now);
        Register(open, 2, "3").Cancel(open, CancelSource.Manager, owner.Id, "Hủy từ quản lý", now);
        var full = Make("Sự kiện sắp tới đủ chỗ", capacity: 1); full.Publish(now); Register(full, 0, "4");
        var ongoing = Make("Sự kiện đang diễn ra", day: 0); ongoing.Publish(now.AddMinutes(-1));
        Register(ongoing, 0, "5").RecordCheckIn(owner.Id, now);
        Register(ongoing, 1, "6");
        var cancelled = Make("Sự kiện đã hủy"); cancelled.Publish(now);
        Register(cancelled, 0, "7").Cancel(cancelled, CancelSource.Event, owner.Id, "Sự kiện bị hủy", now);
        cancelled.Cancel("Sự kiện bị hủy", owner.Id, now);
        var emptyCancelled = Make("Sự kiện hủy không có đăng ký"); emptyCancelled.Publish(now); emptyCancelled.Cancel("Hủy chương trình", owner.Id, now);
        var completed = Make("Sự kiện đã kết thúc", day: -1); completed.Publish(now.AddDays(-2));
        Register(completed, 0, "8").RecordCheckIn(owner.Id, completed.StartAt);
        Register(completed, 1, "9");
        Make("Bản nháp đã xóa").Delete();
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
