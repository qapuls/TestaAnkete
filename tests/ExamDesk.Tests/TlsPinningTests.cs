using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using ExamDesk.Client;
using ExamDesk.Core.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ExamDesk.Tests;

/// <summary>
/// A school server reached by IP address (e.g. over ZeroTier) uses its own certificate.
/// The real Kestrel HTTPS server is started with a self-signed certificate and the client must only accept it
/// when the fingerprint is pinned.
/// </summary>
public class TlsPinningTests
{
    [Fact]
    public async Task Own_certificate_is_accepted_only_with_the_pinned_fingerprint()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"examdesk-tls-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var pfx = Path.Combine(dir, "server.pfx");
        using var cert = CreateSelfSigned();
        File.WriteAllBytes(pfx, cert.Export(X509ContentType.Pfx, "test"));
        var expected = RemoteBackend.Fingerprint(cert);

        var httpsPort = FreePort();
        var httpPort = FreePort();
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.UseSetting("Database:Provider", "Sqlite");
            b.UseSetting("ConnectionStrings:ExamDesk", $"Data Source={Path.Combine(dir, "tls.db")}");
            b.UseSetting("Kestrel:Endpoints:Http:Url", $"http://127.0.0.1:{httpPort}");
            b.UseSetting("Kestrel:Endpoints:Https:Url", $"https://127.0.0.1:{httpsPort}");
            b.UseSetting("Kestrel:Endpoints:Https:Certificate:Path", pfx);
            b.UseSetting("Kestrel:Endpoints:Https:Certificate:Password", "test");
        });
        factory.UseKestrel();
        factory.StartServer();
        var url = $"https://127.0.0.1:{httpsPort}/";

        // The certificate can be inspected before trusting it; the operating system does not trust it.
        var info = await RemoteBackend.InspectCertificateAsync(url);
        Assert.Equal(expected, info.Fingerprint);
        Assert.False(info.IsTrusted);

        // Without a pin the connection is refused ...
        using (var plain = new RemoteBackend(url))
            Assert.Equal(ApiErrorCode.ServerUnavailable, (await Assert.ThrowsAsync<ApiException>(() => plain.PingAsync())).Code);

        // ... with the right pin (in any formatting) it works ...
        using (var pinned = new RemoteBackend(url, null, RemoteBackend.FormatPin(expected).ToLowerInvariant()))
            Assert.NotEmpty((await pinned.PingAsync()).Version);

        // ... and a different certificate (another server pretending to be the school server) is refused.
        var other = Convert.ToHexString(SHA256.HashData(Guid.NewGuid().ToByteArray()));
        using (var wrong = new RemoteBackend(url, null, other))
            Assert.Equal(ApiErrorCode.ServerUnavailable, (await Assert.ThrowsAsync<ApiException>(() => wrong.PingAsync())).Code);

        Assert.Throws<ArgumentException>(() => RemoteBackend.NormalizePin("12:34"));
    }

    private static X509Certificate2 CreateSelfSigned()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var req = new CertificateRequest("CN=examdesk-test", key, HashAlgorithmName.SHA256);
        var san = new SubjectAlternativeNameBuilder();
        san.AddIpAddress(IPAddress.Loopback);
        req.CertificateExtensions.Add(san.Build());
        using var c = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        return X509CertificateLoader.LoadPkcs12(c.Export(X509ContentType.Pfx, "x"), "x", X509KeyStorageFlags.Exportable);
    }

    private static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }
}
