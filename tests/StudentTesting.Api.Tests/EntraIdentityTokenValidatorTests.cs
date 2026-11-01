using Microsoft.Extensions.Configuration;
using StudentTesting.Api.Security;

namespace StudentTesting.Api.Tests;

public sealed class EntraIdentityTokenValidatorTests
{
    [Fact]
    public void IsConfiguredWhenTenantAndClientAreValidGuids()
    {
        var validator = CreateValidator(
            "Authentication:Entra:TenantId", "a7a78fd2-7ac0-47ae-91c3-85cb49fb3ca0",
            "Authentication:Entra:ClientId", "c11a82f6-2955-493c-9b10-2162cfb10f6a");

        Assert.True(validator.IsConfigured);
    }

    [Theory]
    [InlineData("", "c11a82f6-2955-493c-9b10-2162cfb10f6a")]
    [InlineData("not-a-guid", "c11a82f6-2955-493c-9b10-2162cfb10f6a")]
    [InlineData("a7a78fd2-7ac0-47ae-91c3-85cb49fb3ca0", "")]
    [InlineData("a7a78fd2-7ac0-47ae-91c3-85cb49fb3ca0", "not-a-guid")]
    public void IsNotConfiguredWhenTenantOrClientIsInvalid(string tenantId, string clientId)
    {
        var validator = CreateValidator(
            "Authentication:Entra:TenantId", tenantId,
            "Authentication:Entra:ClientId", clientId);

        Assert.False(validator.IsConfigured);
    }

    private static EntraIdentityTokenValidator CreateValidator(params string[] settings)
    {
        var values = Enumerable.Range(0, settings.Length / 2)
            .ToDictionary(index => settings[index * 2], index => (string?)settings[index * 2 + 1]);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return new EntraIdentityTokenValidator(configuration);
    }
}
