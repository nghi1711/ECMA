using ECMA.Domain.Validation;
using Xunit;

namespace ECMA.Domain.Tests;

/// <summary>
/// Lab02 Function1 - ValidateUsername (15 UTCIDs).
/// Username: 4-20 characters, first char is an ASCII letter, then ASCII letters/digits/underscore.
/// </summary>
public sealed class UsernameValidatorTests
{
    [Fact]
    public void UTCID01_Normal_LowercaseAlphanumeric_IsValid()
    {
        Assert.True(UsernameValidator.IsValid("tester01"));
    }

    [Fact]
    public void UTCID02_Normal_UpperCaseAndUnderscore_IsValid()
    {
        Assert.True(UsernameValidator.IsValid("Tester_01"));
    }

    [Fact]
    public void UTCID03_Boundary_ExactFourCharacters_IsValid()
    {
        Assert.True(UsernameValidator.IsValid("abcd"));
    }

    [Fact]
    public void UTCID04_Boundary_ThreeCharacters_IsInvalid()
    {
        Assert.False(UsernameValidator.IsValid("abc"));
    }

    [Fact]
    public void UTCID05_Boundary_TwentyCharacters_IsValid()
    {
        Assert.True(UsernameValidator.IsValid("abcdefghijklmnopqrst"));
    }

    [Fact]
    public void UTCID06_Boundary_TwentyOneCharacters_IsInvalid()
    {
        Assert.False(UsernameValidator.IsValid("abcdefghijklmnopqrstu"));
    }

    [Fact]
    public void UTCID07_Abnormal_StartsWithDigit_IsInvalid()
    {
        Assert.False(UsernameValidator.IsValid("1tester"));
    }

    [Fact]
    public void UTCID08_Abnormal_StartsWithUnderscore_IsInvalid()
    {
        Assert.False(UsernameValidator.IsValid("_tester"));
    }

    [Fact]
    public void UTCID09_Abnormal_ContainsSpace_IsInvalid()
    {
        Assert.False(UsernameValidator.IsValid("test er"));
    }

    [Fact]
    public void UTCID10_Abnormal_ContainsHyphen_IsInvalid()
    {
        Assert.False(UsernameValidator.IsValid("tester-01"));
    }

    [Fact]
    public void UTCID11_Abnormal_NonAsciiLetter_IsInvalid()
    {
        Assert.False(UsernameValidator.IsValid("tèster01"));
    }

    [Fact]
    public void UTCID12_Abnormal_TrailingSpace_IsInvalid()
    {
        Assert.False(UsernameValidator.IsValid("tester01 "));
    }

    [Fact]
    public void UTCID13_Abnormal_Empty_IsInvalid()
    {
        Assert.False(UsernameValidator.IsValid(""));
    }

    [Fact]
    public void UTCID14_Abnormal_WhitespaceOnly_IsInvalid()
    {
        Assert.False(UsernameValidator.IsValid("   "));
    }

    [Fact]
    public void UTCID15_Abnormal_Null_IsInvalid()
    {
        Assert.False(UsernameValidator.IsValid(null!));
    }

    [Fact]
    public void Normalize_LowercasesWithInvariantCulture()
    {
        Assert.Equal("tester_01", UsernameValidator.Normalize("TESTER_01"));
    }
}
