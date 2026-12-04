using ECMA.Domain.Validation;
using Xunit;

namespace ECMA.Domain.Tests;

/// <summary>
/// Lab02 Example - ValidateFullName (12 UTCIDs).
/// 2-100 code points after NFC normalization; null/empty/whitespace is invalid.
/// </summary>
public sealed class FullNameValidatorTests
{
    [Fact]
    public void UTCID01_Normal_VietnameseName_IsValid()
    {
        Assert.True(FullNameValidator.IsValid("Nguyễn Văn An"));
    }

    [Fact]
    public void UTCID02_Normal_LongVietnameseName_IsValid()
    {
        Assert.True(FullNameValidator.IsValid("Lê Thị Hồng Nhung"));
    }

    [Fact]
    public void UTCID03_Boundary_ExactlyTwoCharacters_IsValid()
    {
        Assert.True(FullNameValidator.IsValid("An"));
    }

    [Fact]
    public void UTCID04_Boundary_OneCharacter_IsInvalid()
    {
        Assert.False(FullNameValidator.IsValid("A"));
    }

    [Fact]
    public void UTCID05_Boundary_NfdSingleCodePoint_IsInvalid()
    {
        // "A" + U+0301 composes to "Á" (1 code point after NFC).
        Assert.False(FullNameValidator.IsValid("A\u0301"));
    }

    [Fact]
    public void UTCID06_Boundary_NfdTwoCodePoints_IsValid()
    {
        // "An" + U+0301 composes to "Án"-like value (2 code points after NFC).
        Assert.True(FullNameValidator.IsValid("An\u0301"));
    }

    [Fact]
    public void UTCID07_Boundary_ExactlyOneHundredCharacters_IsValid()
    {
        Assert.True(FullNameValidator.IsValid(string.Concat(Enumerable.Repeat("🔒", 100))));
    }

    [Fact]
    public void UTCID08_Boundary_OneHundredOneCharacters_IsInvalid()
    {
        Assert.False(FullNameValidator.IsValid(string.Concat(Enumerable.Repeat("🔒", 101))));
    }

    [Fact]
    public void UTCID09_Abnormal_Empty_IsInvalid()
    {
        Assert.False(FullNameValidator.IsValid(""));
    }

    [Fact]
    public void UTCID10_Abnormal_WhitespaceOnly_IsInvalid()
    {
        Assert.False(FullNameValidator.IsValid("   "));
    }

    [Fact]
    public void UTCID11_Abnormal_Null_IsInvalid()
    {
        Assert.False(FullNameValidator.IsValid(null!));
    }

    [Fact]
    public void UTCID12_Normal_LetterWithEmoji_IsValid()
    {
        Assert.True(FullNameValidator.IsValid("A😀"));
    }
}
