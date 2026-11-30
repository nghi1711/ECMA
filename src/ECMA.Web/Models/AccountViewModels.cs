using System.ComponentModel.DataAnnotations;

namespace ECMA.Web.Models;

public sealed class RegisterViewModel
{
    [EcmaUsername(ErrorMessage = "Tên đăng nhập không hợp lệ")]
    [Display(Name = "Tên đăng nhập")]
    public string Username { get; set; } = "";

    [NormalizedText(2, 100, ErrorMessage = "Họ tên phải dài từ 2 đến 100 ký tự"), Display(Name = "Họ và tên")]
    public string FullName { get; set; } = "";

    [EcmaPassword(ErrorMessage = "Mật khẩu phải có 8–32 ký tự, chữ hoa, chữ thường và số; không có khoảng trắng"), DataType(DataType.Password), Display(Name = "Mật khẩu")]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Xác nhận mật khẩu là bắt buộc"), Compare(nameof(Password), ErrorMessage = "Xác nhận mật khẩu không khớp"), DataType(DataType.Password), Display(Name = "Xác nhận mật khẩu")]
    public string ConfirmPassword { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public sealed class LoginViewModel
{
    [Required(ErrorMessage = "Tên đăng nhập là bắt buộc")]
    [EcmaUsername(ErrorMessage = "Tên đăng nhập không hợp lệ")]
    [Display(Name = "Tên đăng nhập")]
    public string Username { get; set; } = "";

    [Required(ErrorMessage = "Mật khẩu là bắt buộc")]
    [EcmaPassword(ErrorMessage = "Mật khẩu không hợp lệ")]
    [DataType(DataType.Password), Display(Name = "Mật khẩu")]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public sealed class ProfileViewModel
{
    [Display(Name = "Tên đăng nhập")]
    public string Username { get; init; } = "";

    [NormalizedText(2, 100, ErrorMessage = "Họ tên phải dài từ 2 đến 100 ký tự"), Display(Name = "Họ và tên")]
    public string FullName { get; set; } = "";

    [Display(Name = "Vai trò")]
    public string Role { get; init; } = "";
}

public sealed class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Mật khẩu hiện tại là bắt buộc"), DataType(DataType.Password), Display(Name = "Mật khẩu hiện tại")]
    public string CurrentPassword { get; set; } = "";

    [EcmaPassword(ErrorMessage = "Mật khẩu mới phải có 8–32 ký tự, chữ hoa, chữ thường và số; không có khoảng trắng"), DataType(DataType.Password), Display(Name = "Mật khẩu mới")]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Xác nhận mật khẩu là bắt buộc"), Compare(nameof(NewPassword), ErrorMessage = "Xác nhận mật khẩu không khớp"), DataType(DataType.Password), Display(Name = "Xác nhận mật khẩu mới")]
    public string ConfirmNewPassword { get; set; } = "";
}
