using ECMA.Infrastructure.Data;
using Xunit;

namespace ECMA.Domain.Tests;

public class DisposableDatabaseGuardTests
{
    [Theory]
    [InlineData("ecma_dev")]
    [InlineData("ecma_test")]
    [InlineData("ecma_test_web")]
    [InlineData("ecma-test-abc")]
    [InlineData("DEV")]
    public void AcceptsDisposableNames(string name) =>
        Assert.True(TestDataSeeder.IsDisposableDatabaseName(name));

    [Theory]
    [InlineData("ecma")]
    [InlineData("ecma_latest")]
    [InlineData("ecma_contest")]
    [InlineData("devices_prod")]
    [InlineData("develop_prod")]
    [InlineData("attestation")]
    public void RejectsNonDisposableNames(string name) =>
        Assert.False(TestDataSeeder.IsDisposableDatabaseName(name));
}
