using EMCA.Application.Services;
using Xunit;

namespace ECMA.Application.Tests;

public sealed class QueryParameterDateTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("2026-11-09", true)]
    [InlineData("2026-02-29", false)]
    [InlineData("2024-02-29", true)]
    [InlineData("09/11/2026", false)]
    [InlineData("2026-13-01", false)]
    [InlineData("2026-1-1", false)]
    [InlineData(" 2026-11-09", false)]
    [InlineData("2026-11-09 ", false)]
    [InlineData(QueryParameters.MultipleValues, false)]
    public void Date_UsesExactIsoDayGrammar(string? raw, bool valid) =>
        Assert.Equal(valid, QueryParameters.TryDate(raw, out _));

    [Fact]
    public void Date_ReturnsParsedDay()
    {
        Assert.True(QueryParameters.TryDate("2026-11-09", out var date));
        Assert.Equal(new DateOnly(2026, 11, 9), date);
    }

    [Fact]
    public void Choice_ReturnsMappedValueForKnownKey()
    {
        var choices = new Dictionary<string, int> { ["One"] = 1, ["Two"] = 2 };

        Assert.True(QueryParameters.TryChoice("Two", choices, out var value));
        Assert.Equal(2, value);
        Assert.True(QueryParameters.TryChoice(null, choices, out var absent));
        Assert.Null(absent);
        Assert.True(QueryParameters.TryChoice("All", choices, out var all));
        Assert.Null(all);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Keyword_BlankInput_YieldsNullAndSucceeds(string? raw)
    {
        Assert.True(QueryParameters.TryKeyword(raw, out var keyword));
        Assert.Null(keyword);
    }
}
