namespace Cinelo.Services;

public static class PosterColors
{
    private static readonly Color _default = Color.FromArgb("#6B4E12");
    private static readonly Lazy<Dictionary<string, Color>> _colors = new(Load);

    public static Color For(string? catalogId) =>
        catalogId is null ? _default : _colors.Value.GetValueOrDefault(catalogId, _default);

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
