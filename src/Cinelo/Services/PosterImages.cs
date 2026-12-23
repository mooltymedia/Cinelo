using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Cinelo.Core.Localization;

namespace Cinelo.Services;

public static class PosterImages
{
    public static ImageSource? Load(MoviePoster poster, int decodePixelWidth)
    {
        ArgumentNullException.ThrowIfNull(poster);

        if (LoadFile(poster.FilePath, decodePixelWidth) is { } official)
        {
            return official;
        }

        if (poster.Artwork is not { } artwork)
        {
            return null;
        }

        return LoadDrawnPoster(artwork.CatalogId, decodePixelWidth) ?? CatalogArtworkRenderer.Render(artwork);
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

    private static BitmapImage? LoadDrawnPoster(string catalogId, int decodePixelWidth)
    {
        var assembly = typeof(PosterImages).Assembly;
        using var stream = assembly.GetManifestResourceStream($"posters/{TextFormat.Language.Code}/{catalogId}.jpg")
            ?? assembly.GetManifestResourceStream($"posters/{catalogId}.jpg");
        return stream is null ? null : Decode(stream, decodePixelWidth);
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
