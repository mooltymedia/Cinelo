using System.Globalization;
using Cinelo.Core.Movies;
using Cinelo.Core.Ranking;

namespace Cinelo.ViewModels;

public sealed class RankingRowViewModel(RankingEntry entry, string? posterPath)
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    public RankingEntry Entry { get; } = entry;

    public long MovieId => Entry.Movie.Id;

    public string RankText => Entry.Rank?.ToString(CultureInfo.InvariantCulture) ?? "–";

    public bool IsPodium => Entry.Rank is >= 1 and <= 3;

    public string? PosterPath { get; } = posterPath;

    public string Title => Entry.Movie.Title;

    public string Details => string.Join(
        " · ",
        new[] { Entry.Movie.ReleaseYear?.ToString(CultureInfo.InvariantCulture), Entry.Movie.Director }
            .Where(part => !string.IsNullOrEmpty(part)));

    public bool IsExcluded => Entry.IsExcluded;

    public MovieExclusion? Exclusion => Entry.Movie.Exclusion;

    public string ExclusionText => Entry.Movie.Exclusion switch
    {
        MovieExclusion.NotSeen => "Pas vu",
        MovieExclusion.NotInterested => "Sans intérêt",
        _ => string.Empty,
    };

    public string EloText => Entry.IsRanked
        ? Math.Round(Entry.Movie.EloRating).ToString("0", CultureInfo.InvariantCulture)
        : "–";

    public bool IsProvisional => Entry.IsProvisional && !Entry.IsExcluded;

    public string DuelsText => Entry.Movie.DuelCount.ToString(CultureInfo.InvariantCulture);

    public string RecordText => Entry.Movie.DuelCount > 0
        ? string.Create(CultureInfo.InvariantCulture, $"{Entry.Movie.WinCount} V · {Entry.LossCount} D")
        : string.Empty;

    public string WinRateText => Entry.WinRate is { } rate
        ? rate.ToString("0 %", French)
        : string.Empty;

    public bool Matches(string search) =>
        Title.Contains(search, StringComparison.CurrentCultureIgnoreCase)
        || (Entry.Movie.OriginalTitle?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false)
        || (Entry.Movie.Director?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false);

    public bool IsSameAs(RankingRowViewModel other) =>
        other is not null
        && MovieId == other.MovieId
        && Entry.Rank == other.Entry.Rank
        && Exclusion == other.Exclusion
        && Entry.Movie.EloRating == other.Entry.Movie.EloRating
        && Entry.Movie.DuelCount == other.Entry.Movie.DuelCount;
}
