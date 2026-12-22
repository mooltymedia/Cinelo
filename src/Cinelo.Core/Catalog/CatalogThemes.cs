namespace Cinelo.Core.Catalog;

public static class CatalogThemes
{
    public const string Child = "child";
    public const string Teen = "teen";
    public const string Comedy = "comedy";
    public const string Action = "action";
    public const string Fantasy = "fantasy";
    public const string Thriller = "thriller";
    public const string Arthouse = "arthouse";
    public const string Classic = "classic";

    public static IReadOnlyList<string> All { get; } = [Child, Teen, Comedy, Action, Fantasy, Thriller, Arthouse, Classic];

    public static IReadOnlyList<string> Split(string? themes) =>
        themes?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];

    public static bool Contains(string? themes, string theme) => Split(themes).Contains(theme, StringComparer.Ordinal);
}
