using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Cinelo.Core.Catalog;

namespace Cinelo.Services;

public static class CatalogArtworkRenderer
{
    private const double Width = 600;
    private const double Height = 900;
    private const double TextWidth = 480;
    private const double CaptionWidth = 540;
    private const double MaximumTitleHeight = 330;
    private const double MaximumTitleSize = 78;
    private const double MinimumTitleSize = 26;
    private const double TitleCenter = 620;
    private const double CaptionBottom = 852;

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private static readonly (string Theme, Palette Palette)[] Palettes =
    [
        (CatalogThemes.Thriller, new("#FF4A0E14", "#FF120305", "#FFE0474C")),
        (CatalogThemes.Fantasy, new("#FF2A2E78", "#FF0B0D2A", "#FF9CA8FF")),
        (CatalogThemes.Action, new("#FFB4481F", "#FF2A0D08", "#FFFFB45E")),
        (CatalogThemes.Child, new("#FF1F86A8", "#FF0B2E4A", "#FFFFD866")),
        (CatalogThemes.Comedy, new("#FFE0922A", "#FF7A2320", "#FFFFE3A0")),
        (CatalogThemes.Arthouse, new("#FF3F4A46", "#FF121716", "#FFD9C9A3")),
        (CatalogThemes.Classic, new("#FF6A4A2A", "#FF1C1109", "#FFF0C987")),
        (CatalogThemes.Teen, new("#FF6B2F7F", "#FF1D0B2B", "#FFFFA6D2")),
    ];

    private static readonly Palette DefaultPalette = new("#FF33485A", "#FF0E151C", "#FFC9DCEB");

    public static ImageSource Render(CatalogArtwork artwork)
    {
        ArgumentNullException.ThrowIfNull(artwork);

        var palette = FindPalette(artwork.Themes);
        var accent = ToColor(palette.Accent);
        var bounds = new Rect(0, 0, Width, Height);
        var group = new DrawingGroup();

        using (var context = group.Open())
        {
            context.PushClip(new RectangleGeometry(bounds));
            context.DrawRectangle(
                new LinearGradientBrush(ToColor(palette.Top), ToColor(palette.Bottom), new Point(0.3, 0), new Point(0.7, 1)),
                null,
                bounds);
            DrawMotif(context, accent, artwork.CatalogId.Sum(character => character) % 4);
            context.DrawRectangle(
                new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0x99, 0, 0, 0), new Point(0, 0.35), new Point(0, 1)),
                null,
                bounds);
            DrawTitle(context, artwork.Title);
            DrawCaption(context, artwork, accent);
            context.Pop();
        }

        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    private static void DrawMotif(DrawingContext context, Color accent, int variant)
    {
        var line = new Pen(new SolidColorBrush(WithOpacity(accent, 0.32)), 3);
        var fill = new SolidColorBrush(WithOpacity(accent, 0.24));

        switch (variant)
        {
            case 0:
                for (var index = 0; index < 5; index++)
                {
                    var radius = 60 + (index * 62);
                    context.DrawEllipse(index == 0 ? fill : null, line, new Point(300, 230), radius, radius);
                }

                break;
            case 1:
                for (var index = -4; index < 9; index++)
                {
                    context.DrawLine(line, new Point(index * 90, 0), new Point((index * 90) + 380, 520));
                }

                context.DrawEllipse(fill, null, new Point(410, 210), 105, 105);
                break;
            case 2:
                context.DrawEllipse(fill, null, new Point(300, 250), 130, 130);
                for (var index = 0; index < 7; index++)
                {
                    var y = 270 + (index * 32);
                    context.DrawLine(line, new Point(0, y), new Point(Width, y));
                }

                break;
            default:
                var center = new Point(300, 240);
                for (var index = 0; index < 20; index++)
                {
                    var angle = index * Math.PI / 10;
                    var direction = new Vector(Math.Cos(angle), Math.Sin(angle));
                    context.DrawLine(line, center + (direction * 95), center + (direction * 620));
                }

                context.DrawEllipse(fill, line, center, 70, 70);
                break;
        }
    }

    private static void DrawTitle(DrawingContext context, string title)
    {
        var size = MaximumTitleSize;
        var text = CreateTitle(title, size);

        while (size > MinimumTitleSize && (text.MinWidth > TextWidth || text.Height > MaximumTitleHeight))
        {
            size -= 4;
            text = CreateTitle(title, size);
        }

        context.DrawText(text, new Point((Width - TextWidth) / 2, TitleCenter - (text.Height / 2)));
    }

    private static FormattedText CreateTitle(string title, double size)
    {
        var text = CreateText(title, "Georgia", FontWeights.Bold, size, Colors.White);
        text.MaxTextWidth = TextWidth;
        return text;
    }

    private static void DrawCaption(DrawingContext context, CatalogArtwork artwork, Color accent)
    {
        var parts = new[] { artwork.ReleaseYear?.ToString(CultureInfo.InvariantCulture), artwork.Director?.ToUpper(French) }
            .Where(part => !string.IsNullOrEmpty(part));
        var text = CreateText(string.Join("  ·  ", parts), "Segoe UI", FontWeights.SemiBold, 19, accent);
        text.MaxTextWidth = CaptionWidth;
        text.MaxLineCount = 1;
        text.Trimming = TextTrimming.CharacterEllipsis;
        context.DrawText(text, new Point((Width - CaptionWidth) / 2, CaptionBottom - text.Height));
    }

    private static FormattedText CreateText(string text, string font, FontWeight weight, double size, Color color) =>
        new(
            text,
            French,
            FlowDirection.LeftToRight,
            new Typeface(new FontFamily(font), FontStyles.Normal, weight, FontStretches.Normal),
            size,
            new SolidColorBrush(color),
            1)
        {
            TextAlignment = TextAlignment.Center,
        };

    private static Palette FindPalette(string? themes)
    {
        foreach (var (theme, palette) in Palettes)
        {
            if (CatalogThemes.Contains(themes, theme))
            {
                return palette;
            }
        }

        return DefaultPalette;
    }

    private static Color WithOpacity(Color color, double opacity) =>
        Color.FromArgb((byte)Math.Round(opacity * 255), color.R, color.G, color.B);

    private static Color ToColor(string value) => (Color)ColorConverter.ConvertFromString(value);

    private sealed record Palette(string Top, string Bottom, string Accent);
}
