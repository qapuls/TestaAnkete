using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace StudentTesting.Api.Security;

public sealed class EntraIdentityTokenValidator(IConfiguration configuration)
{
    private readonly ConcurrentDictionary<string, ConfigurationManager<OpenIdConnectConfiguration>> _metadataManagers = new();

    public bool IsConfigured =>
        Guid.TryParse(configuration["Authentication:Entra:TenantId"], out _) &&
        Guid.TryParse(configuration["Authentication:Entra:ClientId"], out _);

    public async Task<ClaimsPrincipal> ValidateAsync(string idToken, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(configuration["Authentication:Entra:TenantId"], out var tenantId) ||
            !Guid.TryParse(configuration["Authentication:Entra:ClientId"], out var clientId))
            throw new InvalidOperationException("Microsoft Entra sign-in is not configured.");
        if (string.IsNullOrWhiteSpace(idToken) || idToken.Length > 16_384)
            throw new SecurityTokenException("Invalid Microsoft identity token.");

        var tenant = tenantId.ToString("D");
        var metadataManager = _metadataManagers.GetOrAdd(tenant, value =>
        {
            var metadataAddress = $"https://login.microsoftonline.com/{value}/v2.0/.well-known/openid-configuration";
            return new ConfigurationManager<OpenIdConnectConfiguration>(
                metadataAddress,
                new OpenIdConnectConfigurationRetriever(),
                new HttpDocumentRetriever { RequireHttps = true });
        });
        var metadata = await metadataManager.GetConfigurationAsync(cancellationToken);
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var validation = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = metadata.Issuer,
            ValidateAudience = true,
            ValidAudience = clientId.ToString("D"),
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = metadata.SigningKeys,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ClockSkew = TimeSpan.FromMinutes(2)
        };
        var principal = handler.ValidateToken(idToken, validation, out var validatedToken);
        if (validatedToken is not JwtSecurityToken)
            throw new SecurityTokenException("Microsoft did not return a valid identity token.");
        return principal;
    }
}
