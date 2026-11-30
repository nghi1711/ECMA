namespace EMCA.Application.DTOs;

public sealed record RegisterRequest(string Username, string FullName, string Password, string ConfirmPassword);
public sealed record LoginRequest(string Username, string Password);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword, string ConfirmNewPassword);
public sealed record UserProfile(Guid Id, string Username, string FullName, string Role);
// Authentication metadata stays server-side and is never bound to a form or rendered.
public sealed record LoginIdentity(Guid Id, string Username, string FullName, string Role, string SecurityStamp);
