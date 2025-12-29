using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

class Program
{
    static void Main(string[] args)
    {
        var outputPath = args.Length > 0 ? args[0] : "icon.ico";

        // Create icons at multiple sizes
        var sizes = new[] { 16, 24, 32, 48, 64, 128, 256 };
        var images = new List<Bitmap>();

        foreach (var size in sizes)
        {
            images.Add(CreateQRIcon(size));
        }

        // Save as ICO
        SaveAsIcon(images, outputPath);

        Console.WriteLine($"Icon saved to: {outputPath}");

        // Cleanup
        foreach (var img in images)
        {
            img.Dispose();
        }
    }

    static Bitmap CreateQRIcon(int size)
    {
        var bitmap = new Bitmap(size, size);
        using var g = Graphics.FromImage(bitmap);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        // Background - gradient purple/blue
        using (var bgBrush = new LinearGradientBrush(
            new Rectangle(0, 0, size, size),
            Color.FromArgb(99, 102, 241),  // Indigo
            Color.FromArgb(139, 92, 246),  // Purple
            45f))
        {
            g.FillRectangle(bgBrush, 0, 0, size, size);
        }

        // Draw simplified QR pattern
        float padding = size * 0.15f;
        float innerSize = size - (padding * 2);
        float moduleSize = innerSize / 7f;

        using var whiteBrush = new SolidBrush(Color.White);
        using var darkBrush = new SolidBrush(Color.FromArgb(30, 30, 50));

        // White rounded rectangle background for QR
        float qrPadding = size * 0.1f;
        using var path = CreateRoundedRectangle(
            qrPadding, qrPadding,
            size - qrPadding * 2, size - qrPadding * 2,
            size * 0.1f);
        g.FillPath(whiteBrush, path);

        // Draw corner squares (QR finder patterns)
        float cornerSize = moduleSize * 2.2f;
        float offset = padding + moduleSize * 0.4f;

        // Top-left corner
        DrawFinderPattern(g, darkBrush, whiteBrush, offset, offset, cornerSize);

        // Top-right corner
        DrawFinderPattern(g, darkBrush, whiteBrush, size - offset - cornerSize, offset, cornerSize);

        // Bottom-left corner
        DrawFinderPattern(g, darkBrush, whiteBrush, offset, size - offset - cornerSize, cornerSize);

        // Center arrow/share icon
        float centerSize = moduleSize * 1.5f;
        float centerX = size / 2f;
        float centerY = size / 2f;

        using var arrowPen = new Pen(Color.FromArgb(99, 102, 241), size * 0.06f);
        arrowPen.StartCap = LineCap.Round;
        arrowPen.EndCap = LineCap.Round;

        // Draw share arrow
        float arrowSize = moduleSize * 1.2f;
        g.DrawLine(arrowPen, centerX, centerY - arrowSize, centerX, centerY + arrowSize * 0.5f);
        g.DrawLine(arrowPen, centerX - arrowSize * 0.6f, centerY - arrowSize * 0.4f, centerX, centerY - arrowSize);
        g.DrawLine(arrowPen, centerX + arrowSize * 0.6f, centerY - arrowSize * 0.4f, centerX, centerY - arrowSize);

        return bitmap;
    }

    static void DrawFinderPattern(Graphics g, Brush dark, Brush light, float x, float y, float size)
    {
        // Outer square
        g.FillRectangle(dark, x, y, size, size);

        // Middle white
        float innerOffset = size * 0.2f;
        g.FillRectangle(light, x + innerOffset, y + innerOffset,
            size - innerOffset * 2, size - innerOffset * 2);

        // Inner dark
        float centerOffset = size * 0.35f;
        g.FillRectangle(dark, x + centerOffset, y + centerOffset,
            size - centerOffset * 2, size - centerOffset * 2);
    }

    static GraphicsPath CreateRoundedRectangle(float x, float y, float width, float height, float radius)
    {
        var path = new GraphicsPath();
        path.AddArc(x, y, radius * 2, radius * 2, 180, 90);
        path.AddArc(x + width - radius * 2, y, radius * 2, radius * 2, 270, 90);
        path.AddArc(x + width - radius * 2, y + height - radius * 2, radius * 2, radius * 2, 0, 90);
        path.AddArc(x, y + height - radius * 2, radius * 2, radius * 2, 90, 90);
        path.CloseFigure();
        return path;
    }

    static void SaveAsIcon(List<Bitmap> images, string path)
    {
        using var stream = new FileStream(path, FileMode.Create);
        using var writer = new BinaryWriter(stream);

        // ICO header
        writer.Write((short)0);      // Reserved
        writer.Write((short)1);      // Type: 1 = ICO
        writer.Write((short)images.Count);

        // Calculate data offset
        int dataOffset = 6 + (16 * images.Count);
        var imageData = new List<byte[]>();

        // Write directory entries
        foreach (var img in images)
        {
            using var ms = new MemoryStream();
            img.Save(ms, ImageFormat.Png);
            var data = ms.ToArray();
            imageData.Add(data);

            writer.Write((byte)(img.Width >= 256 ? 0 : img.Width));
            writer.Write((byte)(img.Height >= 256 ? 0 : img.Height));
            writer.Write((byte)0);   // Color palette
            writer.Write((byte)0);   // Reserved
            writer.Write((short)1);  // Color planes
            writer.Write((short)32); // Bits per pixel
            writer.Write(data.Length);
            writer.Write(dataOffset);

            dataOffset += data.Length;
        }

        // Write image data
        foreach (var data in imageData)
        {
            writer.Write(data);
        }
    }
}
