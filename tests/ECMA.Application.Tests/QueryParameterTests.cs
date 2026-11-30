using EMCA.Application.Services;
using Xunit;

namespace ECMA.Application.Tests;

public sealed class QueryParameterTests
{
    [Theory]
    [InlineData(null, true, 1)]
    [InlineData("1", true, 1)]
    [InlineData("0002", true, 2)]
    [InlineData("2147483647", true, int.MaxValue)]
    [InlineData("", false, 0)]
    [InlineData("0", false, 0)]
    [InlineData("-1", false, 0)]
    [InlineData("1.0", false, 0)]
    [InlineData("+1", false, 0)]
    [InlineData(" 1", false, 0)]
    [InlineData("1 ", false, 0)]
    [InlineData("one", false, 0)]
    [InlineData("2147483648", false, 0)]
    [InlineData("١", false, 0)]
    [InlineData(QueryParameters.MultipleValues, false, 0)]
    public void Page_UsesExactSrsGrammar(string? raw, bool valid, int expected)
    {
        Assert.Equal(valid, QueryParameters.TryPage(raw, out var page));
        if (valid) Assert.Equal(expected, page);
    }

    [Fact]
    public void Keyword_NormalizesNfdAndCountsCodePoints()
    {
        Assert.True(QueryParameters.TryKeyword("  Nguyê\u0303n  ", out var text));
        Assert.Equal("Nguyễn", text);
        Assert.True(QueryParameters.TryKeyword(string.Concat(Enumerable.Repeat("🔒", 100)), out _));
        Assert.False(QueryParameters.TryKeyword(string.Concat(Enumerable.Repeat("🔒", 101)), out _));
        Assert.False(QueryParameters.TryKeyword(QueryParameters.MultipleValues, out _));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("All", true)]
    [InlineData("Confirmed", true)]
    [InlineData("", false)]
    [InlineData("confirmed", false)]
    [InlineData("0", false)]
    [InlineData(QueryParameters.MultipleValues, false)]
    public void Filters_AreCaseSensitiveAndRejectEmptyOrRepeatedValues(string? raw, bool valid) =>
        Assert.Equal(valid, QueryParameters.TryChoice(raw, new Dictionary<string, bool> { ["Confirmed"] = true }, out _));
}
