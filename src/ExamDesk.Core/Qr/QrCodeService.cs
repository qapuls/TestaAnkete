using QRCoder;

namespace ExamDesk.Core.Qr;

public static class QrCodeService
{
    /// <summary>PNG bytes of a QR code. The payload holds only a test access link — never personal data.</summary>
    public static byte[] GeneratePng(string payload, int pixelsPerModule = 12)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data);
        return png.GetGraphic(pixelsPerModule, new byte[] { 15, 30, 61 }, new byte[] { 255, 255, 255 }, drawQuietZones: true);
    }

    public const string JoinScheme = "examdesk";

    public static string BuildJoinUri(string code) => $"{JoinScheme}://join/{code}";

    /// <summary>Extracts the access code from "examdesk://join/CODE" or returns the input when it already is a code.</summary>
    public static string? ExtractCode(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        input = input.Trim();
        if (input.StartsWith(JoinScheme + "://", StringComparison.OrdinalIgnoreCase))
        {
            var last = input.TrimEnd('/').Split('/').LastOrDefault();
            return string.IsNullOrWhiteSpace(last) ? null : last;
        }
        return input;
    }
}
