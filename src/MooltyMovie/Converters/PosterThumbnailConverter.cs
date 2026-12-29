using System.Globalization;
using System.Windows.Data;
using MooltyMovie.Services;

namespace MooltyMovie.Converters;

public sealed class PosterThumbnailConverter : IValueConverter
{
    public int DecodePixelWidth { get; set; } = 80;

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        PosterImages.Load(value as string, DecodePixelWidth);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
