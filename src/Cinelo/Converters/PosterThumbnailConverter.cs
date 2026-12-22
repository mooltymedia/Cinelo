using System.Globalization;
using System.Windows.Data;
using Cinelo.Services;

namespace Cinelo.Converters;

public sealed class PosterThumbnailConverter : IValueConverter
{
    public int DecodePixelWidth { get; set; } = 80;

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is MoviePoster poster ? PosterImages.Load(poster, DecodePixelWidth) : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
