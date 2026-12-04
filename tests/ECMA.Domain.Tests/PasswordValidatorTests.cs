using ECMA.Domain.Validation;
using Xunit;

namespace ECMA.Domain.Tests;

/// <summary>
/// Lab02 Function2 - ValidatePassword (14 UTCIDs).
/// 8-32 code points, no whitespace, at least one ASCII upper, one ASCII lower and one digit.
/// </summary>
public sealed class PasswordValidatorTests
{
    [Fact]
    public void UTCID01_Normal_MixedCaseWithDigit_IsValid()
    {
        Assert.True(PasswordValidator.IsValid("Passw0rd1"));
    }

    [Fact]
    public void UTCID02_Normal_WithSpecialCharacters_IsValid()
    {
        Assert.True(PasswordValidator.IsValid("P@ssw0rd!"));
    }

    [Fact]
    public void UTCID03_Boundary_ExactlyEightCharacters_IsValid()
    {
        Assert.True(PasswordValidator.IsValid("Pass1234"));
    }

    [Fact]
    public void UTCID04_Boundary_SevenCharacters_IsInvalid()
    {
        Assert.False(PasswordValidator.IsValid("Pass123"));
    }

    [Fact]
    public void UTCID05_Boundary_ExactlyThirtyTwoCharacters_IsValid()
    {
        Assert.True(PasswordValidator.IsValid(string.Concat(Enumerable.Repeat("Passw0rd", 4))));
    }

    [Fact]
    public void UTCID06_Boundary_ThirtyThreeCharacters_IsInvalid()
    {
        Assert.False(PasswordValidator.IsValid(string.Concat(Enumerable.Repeat("Passw0rd", 4)) + "1"));
    }

    [Fact]
    public void UTCID07_Boundary_EmojiCountsAsSingleCodePoint_IsValid()
    {
        // 7 ASCII characters + 1 emoji = 8 code points (16 UTF-16 chars).
        Assert.True(PasswordValidator.IsValid("Pass123😀"));
    }

    [Fact]
    public void UTCID08_Abnormal_NoDigit_IsInvalid()
    {
        Assert.False(PasswordValidator.IsValid("Password"));
    }

    [Fact]
    public void UTCID09_Abnormal_NoLetter_IsInvalid()
    {
        Assert.False(PasswordValidator.IsValid("12345678"));
    }

    [Fact]
    public void UTCID10_Abnormal_NonAsciiLettersOnly_IsInvalid()
    {
        Assert.False(PasswordValidator.IsValid("ÄÖÜÉ1234"));
    }

    [Fact]
    public void UTCID11_Abnormal_ContainsSpace_IsInvalid()
    {
        Assert.False(PasswordValidator.IsValid("Pass w0rd1"));
    }

    [Fact]
    public void UTCID12_Abnormal_ContainsTab_IsInvalid()
    {
        Assert.False(PasswordValidator.IsValid("Passw0rd1\t"));
    }

    [Fact]
    public void UTCID13_Abnormal_Empty_IsInvalid()
    {
        Assert.False(PasswordValidator.IsValid(""));
    }

    [Fact]
    public void UTCID14_Abnormal_Null_IsInvalid()
    {
        Assert.False(PasswordValidator.IsValid(null!));
    }
}
