using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MooltyMovie.Services;

public static class PosterImages
{
    public static ImageSource? Load(string? name, int decodePixelWidth)
    {
        if (name is null)
        {
            return null;
        }

        using var stream = EmbeddedPosters.Open(name);
        return Decode(stream, decodePixelWidth);
    }

    private static BitmapImage Decode(Stream stream, int decodePixelWidth)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = decodePixelWidth;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }
}
