using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace MooltyMovie.Services;

public static class PosterColors
{
    private const int SampleSize = 16;
    private const float MinimumBrightness = 0.55f;

    private static readonly Color _default = Color.FromArgb("#6B4E12");
    private static readonly ConcurrentDictionary<string, Color> _colors = new(StringComparer.Ordinal);
    private static readonly ConditionalWeakTable<ImageSource, Color> _sources = [];

    public static Color For(ImageSource? source) =>
        source is not null && _sources.TryGetValue(source, out var color) ? color : _default;

    public static void Learn(ImageSource source, string name, Func<Stream> open)
    {
        ArgumentNullException.ThrowIfNull(open);

        try
        {
            _sources.AddOrUpdate(source, _colors.GetOrAdd(name, _ =>
            {
                using var stream = open();
                return Blend(ReadPixels(stream));
            }));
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
    private static Color[] ReadPixels(Stream stream)
    {
        using var options = new Android.Graphics.BitmapFactory.Options { InSampleSize = 8 };
        using var bitmap = Android.Graphics.BitmapFactory.DecodeStream(stream, null, options);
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
    private static Color[] ReadPixels(Stream stream)
    {
        using var data = Foundation.NSData.FromStream(stream);
        using var image = data is null ? null : UIKit.UIImage.LoadFromData(data);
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
    private static Color[] ReadPixels(Stream stream) => [];
#endif
}
