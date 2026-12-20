using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Cinelo.Core.Library;

public static partial class MovieFileNameParser
{
    private const int MinimumReleaseYear = 1880;
    private const int MaximumReleaseYear = 2100;

    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".avi", ".m2ts", ".m4v", ".mkv", ".mov", ".mp4", ".mpeg", ".mpg", ".ts", ".webm", ".wmv",
    };

    public static bool IsVideoFile(string fileName) => VideoExtensions.Contains(Path.GetExtension(fileName));

    public static bool TryParse(string fileName, [NotNullWhen(true)] out MovieFile? movieFile)
    {
        movieFile = null;

        if (!IsVideoFile(fileName))
        {
            return false;
        }

        var baseName = Path.GetFileNameWithoutExtension(fileName).Trim();

        if (baseName.Length == 0 || ExtraSuffixRegex().IsMatch(baseName))
        {
            return false;
        }

        int? tmdbId = null;
        foreach (Match tag in TagRegex().Matches(baseName))
        {
            var tmdbMatch = TmdbIdRegex().Match(tag.Groups["value"].Value);
            if (tmdbMatch.Success)
            {
                tmdbId = int.Parse(tmdbMatch.Groups["id"].Value, CultureInfo.InvariantCulture);
            }
        }

        var nameWithoutTags = TagRegex().Replace(baseName, string.Empty).Trim();

        int? releaseYear = null;
        var yearMatch = TrailingYearRegex().Match(nameWithoutTags);
        if (yearMatch.Success)
        {
            var year = int.Parse(yearMatch.Groups["year"].Value, CultureInfo.InvariantCulture);
            if (year is >= MinimumReleaseYear and <= MaximumReleaseYear)
            {
                releaseYear = year;
                nameWithoutTags = nameWithoutTags[..yearMatch.Index];
            }
        }

        var title = WhitespaceRegex().Replace(nameWithoutTags, " ").Trim();
        if (title.Length == 0)
        {
            title = baseName;
        }

        movieFile = new MovieFile(fileName, title, releaseYear, tmdbId);
        return true;
    }

    [GeneratedRegex(@"-(trailer|teaser|sample|featurette|behindthescenes|deleted|deletedscene|interview|scene|short|clip|extra|other)(\d+|-[a-z0-9]+)*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExtraSuffixRegex();

    [GeneratedRegex(@"\[(?<value>[^\]]*)\]")]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"^tmdbid\s*[=-]\s*(?<id>\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TmdbIdRegex();

    [GeneratedRegex(@"\s*\((?<year>\d{4})\)\s*$")]
    private static partial Regex TrailingYearRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
