using System.Security.Claims;
using ECMA.Domain.Interfaces;
using ECMA.Web.Models;
using ECMA.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Xunit;

namespace ECMA.Domain.Tests;

public sealed class SessionAndValidationTests
{
    [Fact]
    public async Task IdleTimeout_RenewsAtTen_ValidAtThirtyNine_ExpiresAtForty_InIndependentSession()
    {
        var clock = new FakeClock(); var start = clock.UtcNow;
        var sessions = new AuthSessionStore(clock);
        var first = await sessions.StoreAsync(Ticket(sessions.Start()));
        var second = await sessions.StoreAsync(Ticket(sessions.Start()));
        clock.UtcNow = start.AddMinutes(10);
        Assert.True(sessions.TryTouch(first)); Assert.True(sessions.TryTouch(second));
        clock.UtcNow = start.AddMinutes(39);
        Assert.NotNull(await sessions.RetrieveAsync(first)); Assert.True(sessions.TryTouch(first));
        clock.UtcNow = start.AddMinutes(40);
        Assert.Null(await sessions.RetrieveAsync(second)); Assert.False(sessions.TryTouch(second));
        Assert.NotNull(await sessions.RetrieveAsync(first));
    }

    [Fact]
    public async Task DelayedRenewal_CannotMoveExpiryBackwards_OrRestoreLoggedOutSession()
    {
        var clock = new FakeClock(); var start = clock.UtcNow;
        var sessions = new AuthSessionStore(clock); var ticket = Ticket(sessions.Start());
        var id = await sessions.StoreAsync(ticket);
        clock.UtcNow = start.AddMinutes(20); Assert.True(sessions.TryTouch(id));
        ticket.Properties.ExpiresUtc = start.AddMinutes(31);
        await sessions.RenewAsync(id, ticket);
        Assert.Equal(new DateTimeOffset(start.AddMinutes(50)), (await sessions.RetrieveAsync(id))!.Properties.ExpiresUtc);
        sessions.End(id); await sessions.RenewAsync(id, ticket);
        Assert.Null(await sessions.RetrieveAsync(id));
    }

    [Fact]
    public async Task SessionActivity_NeverMovesBackwards_AndDoesNotExtendOtherSessions()
    {
        var clock = new FakeClock(); var start = clock.UtcNow;
        var sessions = new AuthSessionStore(clock);
        var first = await sessions.StoreAsync(Ticket(sessions.Start()));
        var second = await sessions.StoreAsync(Ticket(sessions.Start()));
        clock.UtcNow = start.AddMinutes(20); Assert.True(sessions.TryTouch(first));
        clock.UtcNow = start.AddMinutes(19); Assert.True(sessions.TryTouch(first));
        clock.UtcNow = start.AddMinutes(30); Assert.Null(await sessions.RetrieveAsync(second));
        Assert.Equal(new DateTimeOffset(start.AddMinutes(50)), (await sessions.RetrieveAsync(first))!.Properties.ExpiresUtc);
    }

    [Theory]
    [InlineData("//evil.example")]
    [InlineData("https://evil.example")]
    [InlineData("/%2f%2fevil.example")]
    [InlineData("/%255c%255cevil.example")]
    [InlineData("/account/login")]
    [InlineData("/account/logout")]
    [InlineData("/unknown")]
    [InlineData("/account/profile%0d%0aLocation:evil")]
    public void ReturnUrl_RejectsUnsafeOrUnknownDestinations(string raw) => Assert.Null(ReturnUrlPolicy.Canonicalize(raw));

    [Fact]
    public void Validation_CountsUnicodeCodePointsAfterNfc_AndDoesNotNormalizePassword()
    {
        var name = new NormalizedTextAttribute(2, 100);
        Assert.True(name.IsValid("  Nguyê\u0303n  "));
        Assert.True(name.IsValid(string.Concat(Enumerable.Repeat("🔒", 100))));
        Assert.False(name.IsValid(string.Concat(Enumerable.Repeat("🔒", 101))));
        var password = new EcmaPasswordAttribute();
        Assert.True(password.IsValid("Aa1" + string.Concat(Enumerable.Repeat("🔒", 29))));
        Assert.False(password.IsValid("Aa1" + string.Concat(Enumerable.Repeat("🔒", 30))));
        Assert.False(password.IsValid("Aa123456 "));
        Assert.False(password.IsValid("aa123456"));
        Assert.False(password.IsValid("AA123456"));
    }

    private static AuthenticationTicket Ticket(string id) => new(new ClaimsPrincipal(new ClaimsIdentity([new Claim("session_id", id)], "Cookies")), new AuthenticationProperties(), CookieAuthenticationDefaults.AuthenticationScheme);
    private sealed class FakeClock : IClock { public DateTime UtcNow { get; set; } = new(2026, 11, 29, 0, 0, 0, DateTimeKind.Utc); }
}
