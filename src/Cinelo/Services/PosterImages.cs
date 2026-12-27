using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Cinelo.Services;

public static class PosterImages
{
    public static ImageSource? Load(MoviePoster poster, int decodePixelWidth)
    {
        ArgumentNullException.ThrowIfNull(poster);

        return LoadFile(poster.FilePath, decodePixelWidth) ?? LoadEmbedded(poster.EmbeddedName, decodePixelWidth);
    }

    private static BitmapImage? LoadFile(string? path, int decodePixelWidth)
    {
        if (path is null || !File.Exists(path))
        {
            return null;
        }

        try
        {
            using var stream = File.OpenRead(path);
            return Decode(stream, decodePixelWidth);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException)
        {
            return null;
        }
    }

    private static BitmapImage? LoadEmbedded(string? name, int decodePixelWidth)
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
