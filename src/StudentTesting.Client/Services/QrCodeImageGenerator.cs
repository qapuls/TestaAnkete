using QRCoder;

namespace StudentTesting.Client.Services;

public static class QrCodeImageGenerator
{
    public static ImageSource CreateImage(string payload)
    {
        using var qrData = QRCodeGenerator.GenerateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        var imageData = new PngByteQRCode(qrData).GetGraphic(12);
        return ImageSource.FromStream(() => new MemoryStream(imageData));
    }
}
