using SkiaSharp;

namespace GradeX.AI.Scanning;

/// <summary>Pixel helpers shared by the answer-book readers. Images are 8-bit RGBA, read once into arrays.</summary>
internal sealed class ScanImage
{
    public int Width { get; }
    public int Height { get; }
    /// <summary>Luminance, 0 (black) to 255 (white).</summary>
    public byte[] Gray { get; }
    /// <summary>Pen strokes: pixels clearly darker than the paper that are not the green print of the PBTE template.</summary>
    public bool[] Ink { get; }
    /// <summary>The green print of the template.</summary>
    public bool[] Print { get; }

    public ScanImage(SKBitmap bitmap)
    {
        Width = bitmap.Width;
        Height = bitmap.Height;
        Gray = new byte[Width * Height];
        Ink = new bool[Width * Height];
        Print = new bool[Width * Height];
        var pixels = bitmap.Pixels;
        var histogram = new int[256];
        for (var i = 0; i < pixels.Length; i++)
        {
            var c = pixels[i];
            var gray = (byte)((c.Red * 299 + c.Green * 587 + c.Blue * 114) / 1000);
            Gray[i] = gray;
            Print[i] = IsGreen(c) && gray < 215;
            if (!Print[i]) histogram[gray]++;
        }
        // Faint writing still counts: ink is anything well below the brightness of this paper.
        PaperLevel = Percentile(histogram, 0.6);
        var threshold = Math.Clamp(PaperLevel - 40, 100, 215);
        for (var i = 0; i < pixels.Length; i++) Ink[i] = !IsGreen(pixels[i]) && Gray[i] < threshold;
    }

    /// <summary>Brightness of the bare paper, 0 to 255.</summary>
    public int PaperLevel { get; }

    private static int Percentile(int[] histogram, double share)
    {
        var target = histogram.Sum() * share;
        var seen = 0L;
        for (var i = 0; i < 256; i++)
            if ((seen += histogram[i]) >= target) return i;
        return 255;
    }

    /// <summary>PBTE prints its answer books in green; handwriting must be blue or black.</summary>
    public static bool IsGreen(SKColor c) => c.Green > c.Red + 30 && c.Green > c.Blue + 10;

    public static SKBitmap Upright(SKBitmap bitmap, int degrees)
    {
        if (degrees % 360 == 0) return bitmap;
        var turned = degrees == 180 ? new SKBitmap(bitmap.Width, bitmap.Height) : new SKBitmap(bitmap.Height, bitmap.Width);
        using var canvas = new SKCanvas(turned);
        canvas.Translate(turned.Width / 2f, turned.Height / 2f);
        canvas.RotateDegrees(degrees);
        canvas.DrawBitmap(bitmap, -bitmap.Width / 2f, -bitmap.Height / 2f, new SKSamplingOptions(SKFilterMode.Linear));
        return turned;
    }

    public static SKBitmap Resize(SKBitmap bitmap, int width)
    {
        var height = Math.Max(1, (int)Math.Round(bitmap.Height * (double)width / bitmap.Width));
        return bitmap.Resize(new SKImageInfo(width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
    }

    public static SKBitmap Crop(SKBitmap bitmap, SKRectI area)
    {
        area.Intersect(new SKRectI(0, 0, bitmap.Width, bitmap.Height));
        var crop = new SKBitmap(Math.Max(1, area.Width), Math.Max(1, area.Height));
        bitmap.ExtractSubset(crop, area);
        // ExtractSubset shares pixels; copy so the crop can outlive the page.
        return crop.Copy();
    }

    /// <summary>Paints the green template white, leaving only what was written on the form.</summary>
    public static SKBitmap DropPrint(SKBitmap bitmap)
    {
        var clean = bitmap.Copy();
        var pixels = clean.Pixels;
        for (var i = 0; i < pixels.Length; i++)
        {
            var c = pixels[i];
            var gray = (c.Red * 299 + c.Green * 587 + c.Blue * 114) / 1000;
            pixels[i] = IsGreen(c) || gray > 200 ? SKColors.White : new SKColor((byte)gray, (byte)gray, (byte)gray);
        }
        clean.Pixels = pixels;
        return clean;
    }

    public static byte[] Png(SKBitmap bitmap)
    {
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 90);
        return data.ToArray();
    }

    public static byte[] Jpeg(SKBitmap bitmap, int quality = 75)
    {
        using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, quality);
        return data.ToArray();
    }
}
