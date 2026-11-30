using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ECMA.Infrastructure.Data;
using ECMA.Infrastructure.Services;
using ECMA.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ECMA.Web.Controllers;

[Route("__test"), IgnoreAntiforgeryToken]
public sealed class TestHooksController(IConfiguration configuration, IWebHostEnvironment environment, Clock clock, TestDataSeeder seeder,
    EcmaDbContext db, AuthSessionStore sessions) : Controller
{
    [HttpPost("clock")]
    public IActionResult SetClock(string? instant, string? advanceMinutes, bool reset = false)
    {
        if (!Allowed()) return NotFound();
        if (reset) { clock.Reset(); return Ok(); }
        if (DateTimeOffset.TryParse(instant, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)) { clock.Set(parsed); return Ok(); }
        if (int.TryParse(advanceMinutes, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes) && Math.Abs((long)minutes) <= 525600)
        { clock.Set(clock.GetUtcNow().AddMinutes(minutes)); return Ok(); }
        return BadRequest("Thời gian kiểm thử không hợp lệ");
    }

    [HttpPost("reset")]
    public async Task<IActionResult> Reset(CancellationToken ct)
    {
        if (!Allowed()) return NotFound();
        seeder.RequireDisposableDatabase();
        await db.Database.EnsureDeletedAsync(ct);
        db.ChangeTracker.Clear(); sessions.Clear(); clock.Reset();
        await seeder.SeedAsync(ct);
        return Ok();
    }

    private bool Allowed()
    {
        if (!(environment.IsDevelopment() || environment.IsEnvironment("Testing")) || !configuration.GetValue<bool>("TestHooks:Enabled")) return false;
        var expected = configuration["TestHooks:Token"];
        return !string.IsNullOrWhiteSpace(expected) && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(Request.Headers["X-Test-Token"].ToString()));
    }
}
