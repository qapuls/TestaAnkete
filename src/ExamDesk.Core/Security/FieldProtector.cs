using System.Security.Cryptography;
using System.Text;

namespace ExamDesk.Core.Security;

/// <summary>
/// Encrypts individual secret database fields (two-factor authentication secrets) with AES-256-GCM.
/// The 32-byte key lives only on the server (environment variable / key file), never in the database,
/// so a stolen database dump or backup does not reveal the secrets.
/// Format: "enc1:" + base64(nonce[12] | tag[16] | ciphertext). Values without the prefix are legacy plain text
/// and are still readable, so existing databases keep working and get encrypted on the next save.
/// </summary>
public static class FieldProtector
{
    private const string Prefix = "enc1:";
    private static byte[]? _key;

    /// <summary>True when a key is configured (server always; offline demo does not need one).</summary>
    public static bool IsEnabled => _key is not null;

    /// <summary>Sets the key from base64 (32 bytes). Null or empty disables encryption.</summary>
    public static void Configure(string? base64Key)
    {
        if (string.IsNullOrWhiteSpace(base64Key)) { _key = null; return; }
        var key = Convert.FromBase64String(base64Key.Trim());
        if (key.Length != 32) throw new ArgumentException("The data protection key must be 32 bytes (base64 of 32 random bytes).");
        _key = key;
    }

    public static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public static string? Protect(string? plain)
    {
        if (plain is null || _key is null || plain.StartsWith(Prefix, StringComparison.Ordinal)) return plain;
        var data = Encoding.UTF8.GetBytes(plain);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var tag = new byte[16];
        var cipher = new byte[data.Length];
        using (var aes = new AesGcm(_key, 16)) aes.Encrypt(nonce, data, cipher, tag);
        var blob = new byte[12 + 16 + cipher.Length];
        nonce.CopyTo(blob, 0);
        tag.CopyTo(blob, 12);
        cipher.CopyTo(blob, 28);
        return Prefix + Convert.ToBase64String(blob);
    }

    public static string? Unprotect(string? stored)
    {
        if (stored is null || !stored.StartsWith(Prefix, StringComparison.Ordinal)) return stored;
        if (_key is null) throw new CryptographicException("Encrypted data found, but no data protection key is configured.");
        var blob = Convert.FromBase64String(stored[Prefix.Length..]);
        var plain = new byte[blob.Length - 28];
        using (var aes = new AesGcm(_key, 16)) aes.Decrypt(blob.AsSpan(0, 12), blob.AsSpan(28), blob.AsSpan(12, 16), plain);
        return Encoding.UTF8.GetString(plain);
    }

    public static bool IsProtected(string? stored) => stored?.StartsWith(Prefix, StringComparison.Ordinal) == true;
}
