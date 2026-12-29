using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MooltyMovie.Views;

internal sealed class LightBeam
{
    private const int TextureWidth = 256;
    private const int TextureHeight = 768;

    private static readonly Lazy<BitmapSource> Texture = new(CreateTexture);

    public LightBeam(Point origin, double halfWidth, double length)
    {
        Origin = origin;
        Element = new Image
        {
            Source = Texture.Value,
            Stretch = Stretch.Fill,
            Width = halfWidth * 2,
            Height = length,
            Opacity = 0,
            IsHitTestVisible = false,
            RenderTransform = Rotation,
            RenderTransformOrigin = new Point(0.5, 0),
        };
        Canvas.SetLeft(Element, origin.X - halfWidth);
        Canvas.SetTop(Element, origin.Y);
    }

    public Image Element { get; }

    public Point Origin { get; }

    public RotateTransform Rotation { get; } = new();

    public double AngleTo(Point target) => Math.Atan2(Origin.X - target.X, target.Y - Origin.Y) * 180 / Math.PI;

    private static BitmapSource CreateTexture()
    {
        var random = new Random(7);
        var streaks = new double[TextureWidth];
        for (var wave = 0; wave < 9; wave++)
        {
            var frequency = 2 + (random.NextDouble() * 16);
            var phase = random.NextDouble() * 6.3;
            for (var x = 0; x < TextureWidth; x++)
            {
                streaks[x] += Math.Sin((frequency * Math.PI * x / TextureWidth) + phase) / 9;
            }
        }

        var pixels = new byte[TextureWidth * TextureHeight * 4];
        for (var y = 0; y < TextureHeight; y++)
        {
            var depth = (y + 0.5) / TextureHeight;
            var halfWidth = 0.035 + (0.965 * depth);
            var fading = Math.Clamp((1 - depth) / 0.45, 0, 1);
            var falloff = fading * fading * (3 - (2 * fading)) / (1 + (1.5 * depth));
            var source = 0.55 * Math.Exp(-depth * 16);

            for (var x = 0; x < TextureWidth; x++)
            {
                var across = (((x + 0.5) / TextureWidth * 2) - 1) / halfWidth;
                if (Math.Abs(across) >= 1)
                {
                    continue;
                }

                var edge = 1 - (across * across);
                var core = Math.Max(0, 1 - (across * across * 5));
                var streak = streaks[Math.Clamp((int)((across + 1) / 2 * TextureWidth), 0, TextureWidth - 1)];
                var light = ((0.42 * edge * edge * (1 + (0.55 * streak))) + (0.2 * core * core)) * falloff;
                light = Math.Min(1, light + (source * edge * edge));
                var alpha = Math.Clamp((light * 255) + random.NextDouble() - 0.5, 0, 255);
                var offset = ((y * TextureWidth) + x) * 4;
                pixels[offset] = (byte)(alpha * 0.62);
                pixels[offset + 1] = (byte)(alpha * 0.87);
                pixels[offset + 2] = (byte)alpha;
                pixels[offset + 3] = (byte)alpha;
            }
        }

        var texture = BitmapSource.Create(TextureWidth, TextureHeight, 96, 96, PixelFormats.Pbgra32, null, pixels, TextureWidth * 4);
        texture.Freeze();
        return texture;
    }
}
