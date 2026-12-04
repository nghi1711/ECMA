using ECMA.Domain.Entities;
using ECMA.Domain.Enums;
using ECMA.Domain.Interfaces;
using EMCA.Application.Services;
using Moq;
using Xunit;

namespace ECMA.Domain.Tests;

public sealed class SessionValidatorTests
{
    private static readonly DateTime LastActivity = new(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc);

    private static User ActiveUser() => new("tester", "hash", "stamp", "Tên Kiểm Thử", UserRole.Attendee, UserStatus.Active, LastActivity);

    private static Mock<IUserRepository> UsersWith(User? user)
    {
        var users = new Mock<IUserRepository>();
        users.Setup(x => x.FindByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(user);
        return users;
    }

    [Fact]
    public async Task ValidSession_ReturnsProfile()
    {
        var user = ActiveUser();
        var result = await new SessionValidator(UsersWith(user).Object)
            .ValidateAsync(user.Id, "stamp", LastActivity, LastActivity.AddMinutes(29));

        Assert.True(result.IsSuccess);
        Assert.Equal("tester", result.Value!.Username);
        Assert.Equal("Attendee", result.Value.Role);
    }

    [Fact]
    public async Task IdleAtThirtyMinutes_IsRejected()
    {
        var user = ActiveUser();
        var result = await new SessionValidator(UsersWith(user).Object)
            .ValidateAsync(user.Id, "stamp", LastActivity, LastActivity.Add(SessionValidator.IdleTimeout));

        Assert.False(result.IsSuccess);
        Assert.Equal("Unauthorized", result.Error!.Code);
    }

    [Fact]
    public async Task JustUnderIdleTimeout_IsAccepted()
    {
        var user = ActiveUser();
        var result = await new SessionValidator(UsersWith(user).Object)
            .ValidateAsync(user.Id, "stamp", LastActivity, LastActivity.Add(SessionValidator.IdleTimeout).AddTicks(-1));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task StaleSecurityStamp_IsRejected()
    {
        var user = ActiveUser();
        var result = await new SessionValidator(UsersWith(user).Object)
            .ValidateAsync(user.Id, "old-stamp", LastActivity, LastActivity);

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task InactiveOrMissingUser_IsRejected()
    {
        var inactive = new User("tester", "hash", "stamp", "Tên Kiểm Thử", UserRole.Attendee, UserStatus.Inactive, LastActivity);

        Assert.False((await new SessionValidator(UsersWith(inactive).Object)
            .ValidateAsync(inactive.Id, "stamp", LastActivity, LastActivity)).IsSuccess);
        Assert.False((await new SessionValidator(UsersWith(null).Object)
            .ValidateAsync(Guid.NewGuid(), "stamp", LastActivity, LastActivity)).IsSuccess);
    }

    [Fact]
    public void IdleTimeout_IsThirtyMinutes()
    {
        Assert.Equal(TimeSpan.FromMinutes(30), SessionValidator.IdleTimeout);
    }
}
