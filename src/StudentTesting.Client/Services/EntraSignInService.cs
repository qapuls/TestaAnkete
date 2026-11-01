using Microsoft.Identity.Client;

namespace StudentTesting.Client.Services;

public sealed class EntraSignInService
{
    public async Task<AuthenticationResult> SignInWithDeviceCodeAsync(
        string tenantId,
        string clientId,
        Func<DeviceCodeResult, Task> displayCode,
        CancellationToken cancellationToken = default)
    {
        var application = PublicClientApplicationBuilder
            .Create(clientId)
            .WithAuthority(AzureCloudInstance.AzurePublic, tenantId)
            .Build();

        return await application
            .AcquireTokenWithDeviceCode(["https://graph.microsoft.com/User.Read"], displayCode)
            .ExecuteAsync(cancellationToken);
    }
}
