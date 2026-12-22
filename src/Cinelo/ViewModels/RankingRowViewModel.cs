using System.Globalization;
using Cinelo.Core.Movies;
using Cinelo.Core.Ranking;
using Cinelo.Services;

namespace Cinelo.ViewModels;

public sealed class RankingRowViewModel(RankingEntry entry, MoviePoster poster, bool showAudienceTags = false)
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    public RankingEntry Entry { get; } = entry;

    public long MovieId => Entry.Movie.Id;

    public string RankText => Entry.Rank?.ToString(CultureInfo.InvariantCulture) ?? "–";

    public RankTier Tier => RankTiers.From(Entry.Rank);

    public string? TierLabel => RankTiers.Label(Tier);

    public string? SectionTitle { get; init; }

    public bool HasSection => SectionTitle is not null;

    public MoviePoster Poster { get; } = poster;

    public string Title => Entry.Movie.Title;

    public string Details => string.Join(
        " · ",
        new[] { Entry.Movie.ReleaseYear?.ToString(CultureInfo.InvariantCulture), Entry.Movie.Director, showAudienceTags && IsForChildren ? "pour les enfants" : null, showAudienceTags && IsForArthouse ? "cinéma d'auteur" : null }
            .Where(part => !string.IsNullOrEmpty(part)));

    public bool IsExcluded => Entry.IsExcluded;

    public bool IsForChildren => Entry.Movie.IsForChildren;

    public bool IsForArthouse => Entry.Movie.IsForArthouse;

    public MovieExclusion? Exclusion => Entry.Movie.Exclusion;

    public string EloText => Entry.IsRanked
        ? Math.Round(Entry.Movie.EloRating).ToString("0", CultureInfo.InvariantCulture)
        : "–";

    public bool IsUndefeated => Entry.Movie.DuelCount > 0 && Entry.LossCount == 0;

    public string WinsShortText => string.Create(CultureInfo.InvariantCulture, $"{Entry.Movie.WinCount} V");

    public string WinsText => FrenchFormat.Count(Entry.Movie.WinCount, "victoire", "victoires");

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
        && IsForChildren == other.IsForChildren
        && IsForArthouse == other.IsForArthouse
        && SectionTitle == other.SectionTitle
        && Entry.Movie.EloRating == other.Entry.Movie.EloRating
        && Entry.Movie.DuelCount == other.Entry.Movie.DuelCount;
}
