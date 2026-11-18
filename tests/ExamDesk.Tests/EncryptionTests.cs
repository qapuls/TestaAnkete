using ExamDesk.Core.Contracts;
using ExamDesk.Core.Security;
using ExamDesk.Data;
using Microsoft.EntityFrameworkCore;

namespace ExamDesk.Tests;

/// <summary>FieldProtector has process-wide state, so these tests never run in parallel with others.</summary>
[CollectionDefinition("FieldProtector", DisableParallelization = true)]
public sealed class FieldProtectorCollection;

[Collection("FieldProtector")]
public class EncryptionTests
{
    [Fact]
    public void Protect_round_trips_and_uses_random_nonces()
    {
        try
        {
            FieldProtector.Configure(FieldProtector.NewKey());
            var a = FieldProtector.Protect("JBSWY3DPEHPK3PXP");
            var b = FieldProtector.Protect("JBSWY3DPEHPK3PXP");
            Assert.StartsWith("enc1:", a);
            Assert.NotEqual(a, b);                          // same secret, different ciphertext
            Assert.Equal("JBSWY3DPEHPK3PXP", FieldProtector.Unprotect(a));
            Assert.Equal("legacy", FieldProtector.Unprotect("legacy")); // plain values stay readable

            // A different key cannot read the data (authenticated encryption).
            FieldProtector.Configure(FieldProtector.NewKey());
            Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(() => FieldProtector.Unprotect(a));
        }
        finally { FieldProtector.Configure(null); }
    }

    [Fact]
    public async Task Mfa_secret_is_stored_encrypted_and_login_still_works()
    {
        await using var env = await TestEnv.CreateAsync();
        try
        {
            // Secret created while encryption was off (an older database) ...
            var admin = await env.LoginAsync("admin");
            var setup = await env.Api.BeginMfaSetupAsync(admin);
            await env.Api.ConfirmMfaSetupAsync(admin, Totp.Compute(setup.Secret, Totp.CurrentStep(env.Clock.Now)));
            Assert.False(FieldProtector.IsProtected(await RawSecretAsync(env)));

            // ... gets encrypted when the server starts with a key.
            FieldProtector.Configure(FieldProtector.NewKey());
            Assert.Equal(1, await DatabaseInitializer.EncryptLegacySecretsAsync(env.Factory));
            Assert.True(FieldProtector.IsProtected(await RawSecretAsync(env)));
            Assert.DoesNotContain(setup.Secret, await RawSecretAsync(env));
            Assert.Equal(0, await DatabaseInitializer.EncryptLegacySecretsAsync(env.Factory));

            // Sign-in with the authenticator code still works with the encrypted secret.
            env.Clock.Advance(TimeSpan.FromMinutes(1));
            var result = await env.Api.LoginAsync(new CallContext(null, "test"), new LoginRequest
            {
                Username = "admin", Password = "Admin#Demo2026",
                MfaCode = Totp.Compute(setup.Secret, Totp.CurrentStep(env.Clock.Now))
            });
            Assert.Equal(LoginStatus.Success, result.Status);
        }
        finally { FieldProtector.Configure(null); }
    }

    private static async Task<string?> RawSecretAsync(TestEnv env)
    {
        await using var db = await env.Factory.CreateDbContextAsync();
        return (await db.Database.SqlQueryRaw<string>("SELECT \"MfaSecret\" AS \"Value\" FROM \"Users\" WHERE \"Username\" = 'admin'").ToListAsync()).Single();
    }
}
