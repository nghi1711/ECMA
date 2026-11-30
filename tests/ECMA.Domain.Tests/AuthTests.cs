using ECMA.Domain.Entities;
using ECMA.Domain.Enums;
using ECMA.Domain.Interfaces;
using ECMA.Domain.Results;
using ECMA.Domain.Validation;
using EMCA.Application.DTOs;
using EMCA.Application.Services;
using Moq;
using Xunit;

namespace ECMA.Domain.Tests;

public class AuthServiceTests
{
    private readonly Mock<IUnitOfWork> _mockUnitOfWork = new();
    private readonly Mock<IPasswordService> _mockPasswords = new();
    private readonly Mock<ISecurityStampGenerator> _mockStamps = new();
    private readonly Mock<IClock> _mockClock = new();
    private readonly DateTime _now = new(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc);

    private const string LoginFailure = "Không thể đăng nhập. Kiểm tra thông tin hoặc trạng thái tài khoản";

    private readonly AuthService _service;

    public AuthServiceTests()
    {
        _mockClock.Setup(c => c.UtcNow).Returns(_now);
        _service = new AuthService(_mockUnitOfWork.Object, _mockPasswords.Object, _mockStamps.Object, _mockClock.Object);
    }

    [Fact]
    public async Task RegisterAsync_ValidRequest_CreatesUser()
    {
        var request = new RegisterRequest("testuser", "Test User", "Password123", "Password123");
        _mockStamps.Setup(s => s.GenerateStamp()).Returns("stamp123");
        _mockUnitOfWork.Setup(u => u.Users.UsernameExistsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _service.RegisterAsync(request, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal("testuser", result.Value.Username);
        Assert.Equal("Test User", result.Value.FullName);
        Assert.Equal(UserRole.Attendee.ToString(), result.Value.Role);
    }

    [Fact]
    public async Task RegisterAsync_ValidRequest_UsesClockForCreatedAt()
    {
        var request = new RegisterRequest("testuser", "Test User", "Password123", "Password123");
        _mockStamps.Setup(s => s.GenerateStamp()).Returns("stamp123");
        _mockUnitOfWork.Setup(u => u.Users.UsernameExistsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        User? added = null;
        _mockUnitOfWork.Setup(u => u.Users.Add(It.IsAny<User>())).Callback<User>(u => added = u);

        var result = await _service.RegisterAsync(request, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(added);
        Assert.Equal(_mockClock.Object.UtcNow, added!.CreatedAt);
    }

    [Fact]
    public async Task RegisterAsync_DuplicateUsername_ReturnsFailure()
    {
        var request = new RegisterRequest("testuser", "Test User", "Password123", "Password123");
        _mockUnitOfWork.Setup(u => u.Users.UsernameExistsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _service.RegisterAsync(request, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("Username", result.Error.Code);
    }

    [Fact]
    public async Task LoginAsync_ValidCredentials_ReturnsUserProfile()
    {
        var user = new User("testuser", "hash", "stamp", "Test User", UserRole.Attendee, UserStatus.Active, _now);
        _mockUnitOfWork.Setup(u => u.Users.FindByUsernameAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _mockPasswords.Setup(p => p.VerifyPassword(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(PasswordVerificationResult.Verified);

        var request = new LoginRequest("testuser", "Password123");
        var result = await _service.LoginAsync(request, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal("testuser", result.Value.Username);
    }

    [Fact]
    public async Task LoginAsync_InactiveUser_ReturnsFailure()
    {
        var user = new User("testuser", "hash", "stamp", "Test User", UserRole.Attendee, UserStatus.Inactive, _now);
        _mockUnitOfWork.Setup(u => u.Users.FindByUsernameAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var request = new LoginRequest("testuser", "Password123");
        var result = await _service.LoginAsync(request, CancellationToken.None);

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task ChangePasswordAsync_ValidRequest_UpdatesPassword()
    {
        var user = new User("testuser", "oldhash", "stamp", "Test User", UserRole.Attendee, UserStatus.Active, _now);
        _mockUnitOfWork.Setup(u => u.Users.FindByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _mockPasswords.Setup(p => p.VerifyPassword("OldPassword", "oldhash"))
            .Returns(PasswordVerificationResult.Verified);
        _mockPasswords.Setup(p => p.HashPassword("NewPassword123")).Returns("newhash");
        _mockStamps.Setup(s => s.GenerateStamp()).Returns("newstamp");
        _mockUnitOfWork.Setup(u => u.Users.TryUpdatePasswordAsync(
                user.Id, "oldhash", "stamp", "newhash", "newstamp", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var request = new ChangePasswordRequest("OldPassword", "NewPassword123", "NewPassword123");
        var result = await _service.ChangePasswordAsync(user.Id, request, CancellationToken.None);

        Assert.True(result.IsSuccess);
        _mockUnitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _mockUnitOfWork.Verify(u => u.Users.TryUpdatePasswordAsync(
            user.Id, "oldhash", "stamp", "newhash", "newstamp", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ChangePasswordAsync_ConcurrentChange_ReturnsSafeFailure()
    {
        var user = new User("testuser", "oldhash", "stamp", "Test User", UserRole.Attendee, UserStatus.Active, _now);
        _mockUnitOfWork.Setup(u => u.Users.FindByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _mockPasswords.Setup(p => p.VerifyPassword("OldPassword", "oldhash")).Returns(PasswordVerificationResult.Verified);
        _mockPasswords.Setup(p => p.HashPassword("NewPassword123")).Returns("newhash");
        _mockStamps.Setup(s => s.GenerateStamp()).Returns("newstamp");
        _mockUnitOfWork.Setup(u => u.Users.TryUpdatePasswordAsync(
                user.Id, "oldhash", "stamp", "newhash", "newstamp", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _service.ChangePasswordAsync(
            user.Id,
            new ChangePasswordRequest("OldPassword", "NewPassword123", "NewPassword123"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("CurrentPassword", result.Error.Code);
    }

    [Fact]
    public async Task ChangePasswordAsync_WrongCurrentPassword_ReturnsFailure()
    {
        var user = new User("testuser", "oldhash", "stamp", "Test User", UserRole.Attendee, UserStatus.Active, _now);
        _mockUnitOfWork.Setup(u => u.Users.FindByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _mockPasswords.Setup(p => p.VerifyPassword("WrongPassword", "oldhash"))
            .Returns(PasswordVerificationResult.Failed);

        var request = new ChangePasswordRequest("WrongPassword", "NewPassword123", "NewPassword123");
        var result = await _service.ChangePasswordAsync(user.Id, request, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("CurrentPassword", result.Error.Code);
    }

    [Fact]
    public async Task ChangePasswordAsync_MissingCurrentPassword_ReturnsFieldErrorBeforeLookup()
    {
        var result = await _service.ChangePasswordAsync(
            Guid.NewGuid(),
            new ChangePasswordRequest("", "NewPassword123", "NewPassword123"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("CurrentPassword", result.Error.Code);
        _mockUnitOfWork.Verify(u => u.Users.FindByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _mockPasswords.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UpdateProfileAsync_ValidRequest_UpdatesFullName()
    {
        var user = new User("testuser", "hash", "stamp", "Old Name", UserRole.Attendee, UserStatus.Active, _now);
        _mockUnitOfWork.Setup(u => u.Users.FindByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var result = await _service.UpdateProfileAsync(user.Id, "New Name", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("New Name", result.Value.FullName);
    }

    [Theory]
    [InlineData("", "Password123")]          // empty username
    [InlineData("abc", "Password123")]       // too short
    [InlineData("1tester", "Password123")]   // starts with digit
    [InlineData("tester01", "")]             // empty password
    public async Task LoginAsync_InvalidShape_IsGenericValidationFailureBeforeLookup(string username, string password)
    {
        var result = await _service.LoginAsync(new LoginRequest(username, password), TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal("Login", result.Error!.Code);
        Assert.Equal(LoginFailure, result.Error.Message);
        _mockUnitOfWork.Verify(u => u.Users.FindByUsernameAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_UnknownUser_UsesUnauthorizedCode()
    {
        _mockUnitOfWork.Setup(u => u.Users.FindByUsernameAsync("ghost", It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        var result = await _service.LoginAsync(new LoginRequest("ghost", "Password123"));

        Assert.Equal("Unauthorized", result.Error!.Code);
        Assert.Equal(LoginFailure, result.Error.Message);
    }

    [Fact]
    public async Task LoginAsync_WrongPassword_UsesSameGenericMessage()
    {
        var user = new User("testuser", "hash", "stamp", "Test User", UserRole.Attendee, UserStatus.Active, _now);
        _mockUnitOfWork.Setup(u => u.Users.FindByUsernameAsync("testuser", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _mockPasswords.Setup(p => p.VerifyPassword("WrongPass1", "hash")).Returns(PasswordVerificationResult.Failed);

        var result = await _service.LoginAsync(new LoginRequest("testuser", "WrongPass1"));

        Assert.Equal("Unauthorized", result.Error!.Code);
        Assert.Equal(LoginFailure, result.Error.Message);
    }

    [Fact]
    public async Task LoginAsync_NeedsRehash_UpdatesPasswordWithSameStamp()
    {
        var user = new User("testuser", "oldhash", "stamp", "Test User", UserRole.Attendee, UserStatus.Active, _now);
        _mockUnitOfWork.Setup(u => u.Users.FindByUsernameAsync("testuser", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _mockPasswords.Setup(p => p.VerifyPassword("Password123", "oldhash")).Returns(PasswordVerificationResult.VerifiedNeedsRehash);
        _mockPasswords.Setup(p => p.HashPassword("Password123")).Returns("newhash");
        _mockUnitOfWork.Setup(u => u.Users.TryUpdatePasswordAsync(
                user.Id, "oldhash", "stamp", "newhash", "stamp", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _service.LoginAsync(new LoginRequest("testuser", "Password123"));

        Assert.True(result.IsSuccess);
        _mockUnitOfWork.Verify(u => u.Users.TryUpdatePasswordAsync(
            user.Id, "oldhash", "stamp", "newhash", "stamp", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_ValidatesUsernameThenFullNameThenPasswordThenConfirmation()
    {
        Assert.Equal("Username", (await _service.RegisterAsync(new RegisterRequest("ab", "A", "x", "y"))).Error!.Code);
        Assert.Equal("FullName", (await _service.RegisterAsync(new RegisterRequest("testuser", "A", "x", "y"))).Error!.Code);
        Assert.Equal("Password", (await _service.RegisterAsync(new RegisterRequest("testuser", "Test User", "short", "short"))).Error!.Code);

        var mismatch = await _service.RegisterAsync(new RegisterRequest("testuser", "Test User", "Password123", "Password124"));

        Assert.Equal("ConfirmPassword", mismatch.Error!.Code);
        Assert.Equal("Xác nhận mật khẩu không khớp", mismatch.Error.Message);
    }

    [Fact]
    public async Task RegisterAsync_NormalizesUsernameToLowercaseAndTrimsFullName()
    {
        _mockUnitOfWork.Setup(u => u.Users.UsernameExistsAsync("testuser", It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _mockStamps.Setup(s => s.GenerateStamp()).Returns("stamp");
        _mockPasswords.Setup(p => p.HashPassword("Password123")).Returns("hash");

        var result = await _service.RegisterAsync(new RegisterRequest("  TESTUSER ", " Test User ", "Password123", "Password123"));

        Assert.True(result.IsSuccess);
        Assert.Equal("testuser", result.Value!.Username);
        Assert.Equal("Test User", result.Value.FullName);
        Assert.Equal("Attendee", result.Value.Role);
    }

    [Fact]
    public async Task UpdateProfileAsync_RejectsShortNameAndReportsMissingUser()
    {
        _mockUnitOfWork.Setup(u => u.Users.FindByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        var shortName = await _service.UpdateProfileAsync(Guid.NewGuid(), "A", TestContext.Current.CancellationToken);
        var missing = await _service.UpdateProfileAsync(Guid.NewGuid(), "Trần Thị Bình", TestContext.Current.CancellationToken);

        Assert.Equal("FullName", shortName.Error!.Code);
        Assert.Equal("Họ tên phải dài từ 2 đến 100 ký tự", shortName.Error.Message);
        Assert.Equal("NotFound", missing.Error!.Code);
    }

    [Fact]
    public async Task ChangePasswordAsync_ValidatesNewPasswordBeforeLoadingUser()
    {
        Assert.Equal("NewPassword", (await _service.ChangePasswordAsync(
            Guid.NewGuid(), new ChangePasswordRequest("Old", "short", "short"), TestContext.Current.CancellationToken)).Error!.Code);
        Assert.Equal("ConfirmNewPassword", (await _service.ChangePasswordAsync(
            Guid.NewGuid(), new ChangePasswordRequest("Old", "NewPassword123", "NewPassword124"), TestContext.Current.CancellationToken)).Error!.Code);
        _mockUnitOfWork.Verify(u => u.Users.FindByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ChangePasswordAsync_ReusingCurrentPassword_IsRejected()
    {
        var user = new User("testuser", "hash", "stamp", "Test User", UserRole.Attendee, UserStatus.Active, _now);
        _mockUnitOfWork.Setup(u => u.Users.FindByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _mockPasswords.Setup(p => p.VerifyPassword("Password123", "hash")).Returns(PasswordVerificationResult.Verified);

        var result = await _service.ChangePasswordAsync(
            user.Id, new ChangePasswordRequest("Password123", "Password123", "Password123"));

        Assert.Equal("NewPassword", result.Error!.Code);
        Assert.Equal("Mật khẩu mới phải khác mật khẩu hiện tại", result.Error.Message);
        _mockUnitOfWork.Verify(u => u.Users.TryUpdatePasswordAsync(
            It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }
}

public class AuthValidatorTests
{
    [Fact]
    public void Password_UsesCodePointsAndAsciiCharacterClasses()
    {
        Assert.False(PasswordValidator.IsValid("viet12345"));
        Assert.False(PasswordValidator.IsValid("VIET12345"));
        Assert.True(PasswordValidator.IsValid("Aa1🔒🔒🔒🔒🔒"));
        Assert.False(PasswordValidator.IsValid("ÀÀ123456"));
        Assert.False(PasswordValidator.IsValid("a١bcdefgh"));
        Assert.False(PasswordValidator.IsValid("a1bc\tdef"));
        Assert.False(PasswordValidator.IsValid("a1bc\u00A0def"));
        Assert.True(PasswordValidator.IsValid("A1bcdefg" + string.Concat(Enumerable.Repeat("🔒", 24))));
        Assert.False(PasswordValidator.IsValid("A1bcdefg" + string.Concat(Enumerable.Repeat("🔒", 25))));
    }

    [Fact]
    public void FullName_UsesNormalizedCodePoints()
    {
        Assert.True(FullNameValidator.IsValid("😀😀"));
        Assert.True(FullNameValidator.IsValid(string.Concat(Enumerable.Repeat("😀", 100))));
        Assert.False(FullNameValidator.IsValid(string.Concat(Enumerable.Repeat("😀", 101))));
        Assert.True(FullNameValidator.IsValid("A\u0301B"));
    }
}
