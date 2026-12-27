using System.Collections.Concurrent;

namespace Cinelo.Services;

public static class PosterColors
{
    private const int SampleSize = 16;
    private const float MinimumBrightness = 0.55f;

    private static readonly Color _default = Color.FromArgb("#6B4E12");
    private static readonly Lazy<Dictionary<string, Color>> _colors = new(Load);
    private static readonly ConcurrentDictionary<string, Color> _learned = new(StringComparer.Ordinal);

    public static Color For(string? catalogId) =>
        catalogId is null ? _default : _colors.Value.GetValueOrDefault(catalogId, _default);

    public static Color ForFile(string path) => _learned.GetValueOrDefault(path, _default);

    public static void Learn(string path)
    {
        if (_learned.ContainsKey(path))
        {
            return;
        }

        try
        {
            _learned[path] = Blend(ReadPixels(path));
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(exception.ToString());
        }
    }

    private static Color Blend(IReadOnlyList<Color> pixels)
    {
        float red = 0, green = 0, blue = 0, total = 0;
        foreach (var pixel in pixels)
        {
            var highest = Math.Max(pixel.Red, Math.Max(pixel.Green, pixel.Blue));
            var lowest = Math.Min(pixel.Red, Math.Min(pixel.Green, pixel.Blue));
            var weight = highest - lowest + 0.02f;
            red += pixel.Red * weight;
            green += pixel.Green * weight;
            blue += pixel.Blue * weight;
            total += weight;
        }

        var brightest = Math.Max(red, Math.Max(green, blue));
        if (total == 0 || brightest == 0)
        {
            return _default;
        }

        var scale = Math.Max(1 / total, MinimumBrightness / brightest);
        return new Color(Math.Min(1, red * scale), Math.Min(1, green * scale), Math.Min(1, blue * scale));
    }

#if ANDROID
    private static Color[] ReadPixels(string path)
    {
        using var options = new Android.Graphics.BitmapFactory.Options { InSampleSize = 8 };
        using var bitmap = Android.Graphics.BitmapFactory.DecodeFile(path, options);
        if (bitmap is null)
        {
            return [];
        }

        using var sample = Android.Graphics.Bitmap.CreateScaledBitmap(bitmap, SampleSize, SampleSize, true)!;
        var pixels = new int[SampleSize * SampleSize];
        sample.GetPixels(pixels, 0, SampleSize, 0, 0, SampleSize, SampleSize);
        return [.. pixels.Select(pixel => Color.FromInt(pixel))];
    }
#elif IOS
    private static Color[] ReadPixels(string path)
    {
        using var image = UIKit.UIImage.FromFile(path);
        if (image?.CGImage is not { } source)
        {
            return [];
        }

        var bytes = new byte[SampleSize * SampleSize * 4];
        using var space = CoreGraphics.CGColorSpace.CreateDeviceRGB();
        using (var context = new CoreGraphics.CGBitmapContext(bytes, SampleSize, SampleSize, 8, SampleSize * 4, space, CoreGraphics.CGImageAlphaInfo.PremultipliedLast))
        {
            context.DrawImage(new CoreGraphics.CGRect(0, 0, SampleSize, SampleSize), source);
        }

        return [.. Enumerable.Range(0, SampleSize * SampleSize).Select(index => Color.FromRgb(bytes[index * 4], bytes[(index * 4) + 1], bytes[(index * 4) + 2]))];
    }
#else
    private static Color[] ReadPixels(string path) => [];
#endif

    private static Dictionary<string, Color> Load()
    {
        using var stream = typeof(PosterColors).Assembly.GetManifestResourceStream("poster-colors.txt")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split('='))
            .ToDictionary(parts => parts[0], parts => Color.FromArgb($"#{parts[1]}"), StringComparer.Ordinal);
    }
}
