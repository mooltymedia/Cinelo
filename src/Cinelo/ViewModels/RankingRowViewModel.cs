using System.Globalization;
using Cinelo.Core.Ranking;

namespace Cinelo.ViewModels;

public sealed class RankingRowViewModel(RankingEntry entry, string? posterPath)
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    public RankingEntry Entry { get; } = entry;

    public string RankText => Entry.Rank?.ToString(CultureInfo.InvariantCulture) ?? "–";

    public bool IsPodium => Entry.Rank is >= 1 and <= 3;

    public string? PosterPath { get; } = posterPath;

    public string Title => Entry.Movie.Title;

    public string Details => string.Join(
        " · ",
        new[] { Entry.Movie.ReleaseYear?.ToString(CultureInfo.InvariantCulture), Entry.Movie.Director }
            .Where(part => !string.IsNullOrEmpty(part)));

    public string EloText => Entry.IsRanked
        ? Math.Round(Entry.Movie.EloRating).ToString("0", CultureInfo.InvariantCulture)
        : "–";

    public bool IsProvisional => Entry.IsProvisional;

    public string DuelsText => Entry.Movie.DuelCount.ToString(CultureInfo.InvariantCulture);

    public string RecordText => Entry.IsRanked
        ? string.Create(CultureInfo.InvariantCulture, $"{Entry.Movie.WinCount} V · {Entry.LossCount} D")
        : string.Empty;

    public string WinRateText => Entry.WinRate is { } rate
        ? rate.ToString("0 %", French)
        : string.Empty;

    public bool Matches(string search) =>
        Title.Contains(search, StringComparison.CurrentCultureIgnoreCase)
        || (Entry.Movie.OriginalTitle?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false)
        || (Entry.Movie.Director?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false);
}
