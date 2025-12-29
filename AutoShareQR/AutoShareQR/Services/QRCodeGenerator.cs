using System.Drawing;
using System.IO;
using System.Windows.Media.Imaging;
using QRCoder;

namespace AutoShareQR.Services;

public static class QRCodeGenerator
{
    public static BitmapImage GenerateQRCode(string content, int pixelsPerModule = 10)
    {
        using var qrGenerator = new QRCoder.QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(content, QRCoder.QRCodeGenerator.ECCLevel.H);
        using var qrCode = new PngByteQRCode(qrCodeData);

        var qrCodeBytes = qrCode.GetGraphic(pixelsPerModule,
            darkColorRgba: new byte[] { 30, 30, 50, 255 },      // Dark blue-ish for QR modules
            lightColorRgba: new byte[] { 255, 255, 255, 255 }); // White background

        var bitmapImage = new BitmapImage();
        using (var stream = new MemoryStream(qrCodeBytes))
        {
            bitmapImage.BeginInit();
            bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
            bitmapImage.StreamSource = stream;
            bitmapImage.EndInit();
        }
        bitmapImage.Freeze(); // Required for cross-thread access

        return bitmapImage;
    }

    public static BitmapImage GenerateQRCodeWithColors(string content, int pixelsPerModule = 10,
        byte[]? darkColor = null, byte[]? lightColor = null)
    {
        darkColor ??= new byte[] { 0, 0, 0, 255 };       // Black
        lightColor ??= new byte[] { 255, 255, 255, 255 }; // White

        using var qrGenerator = new QRCoder.QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(content, QRCoder.QRCodeGenerator.ECCLevel.H);
        using var qrCode = new PngByteQRCode(qrCodeData);

        var qrCodeBytes = qrCode.GetGraphic(pixelsPerModule, darkColor, lightColor);

        var bitmapImage = new BitmapImage();
        using (var stream = new MemoryStream(qrCodeBytes))
        {
            bitmapImage.BeginInit();
            bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
            bitmapImage.StreamSource = stream;
            bitmapImage.EndInit();
        }
        bitmapImage.Freeze();

        return bitmapImage;
    }
}
