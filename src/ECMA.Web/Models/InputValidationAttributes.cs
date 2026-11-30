using System.ComponentModel.DataAnnotations;
using System.Text;
using ECMA.Domain.Validation;

namespace ECMA.Web.Models;

public sealed class NormalizedTextAttribute(int minimum, int maximum) : ValidationAttribute
{
    public override bool IsValid(object? value)
    {
        var length = (value as string ?? "").Normalize(NormalizationForm.FormC).Trim().EnumerateRunes().Count();
        return length >= minimum && length <= maximum;
    }
}

public sealed class EcmaPasswordAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) => PasswordValidator.IsValid(value as string ?? "");
}

public sealed class EcmaUsernameAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) => UsernameValidator.IsValid((value as string ?? "").Normalize(NormalizationForm.FormC).Trim());
}
