using System.Globalization;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Movies;
using MooltyMovie.Core.Players;
using MooltyMovie.Core.Ranking;
using MooltyMovie.Services;

namespace MooltyMovie.ViewModels;

public sealed class RankingRowViewModel(RankingEntry entry, PlayerRank? players = null, bool isPlayersRow = false)
{
    public RankingEntry Entry { get; } = entry;

    public long MovieId => Entry.Movie.Id;

    public PlayerRank? Players { get; } = players;

    public bool IsPlayersRow { get; } = isPlayersRow;

    public bool HasPlayersBadge => Players is not null && !IsPlayersRow;

    public string PlayersText => Players is null ? string.Empty : TextFormat.Fill(Strings.Players_Badge, TextFormat.Ordinal(Players.Rank));

    public string PlayerCountText => Players is null ? string.Empty : TextFormat.Count(Players.Players, Strings.Count_Players_One, Strings.Count_Players_Other);

    public string OwnRankText => Entry.Rank is { } rank ? TextFormat.Ordinal(rank) : string.Empty;

    public string RankText => (IsPlayersRow ? Players?.Rank : Entry.Rank)?.ToString(CultureInfo.InvariantCulture) ?? "–";

    public RankTier Tier => IsPlayersRow && Players is not null ? RankTiers.From(Players.Rank) : RankTiers.From(Entry);

    public string? TierLabel => RankTiers.Label(Tier);

    public string? SectionTitle { get; init; }

    public bool HasSection => SectionTitle is not null;

    public string? Poster { get; } = EmbeddedPosters.Find(entry.Movie);

    public string Title => Entry.Movie.DisplayTitle;

    public string Details => string.Join(
        " · ",
        new[] { Entry.Movie.ReleaseYear?.ToString(CultureInfo.InvariantCulture), Entry.Movie.Director }
            .Where(part => !string.IsNullOrEmpty(part)));

    public bool IsExcluded => Entry.IsExcluded;

    public bool CanRestoreInPlace => IsExcluded && !IsPlayersRow;

    public MovieExclusion? Exclusion => Entry.Movie.Exclusion;

    public string EloText => Entry.IsRanked
        ? Math.Round(Entry.Movie.EloRating).ToString("0", CultureInfo.InvariantCulture)
        : "–";

    public string DuelsText => Entry.Movie.DuelCount.ToString(CultureInfo.InvariantCulture);

    public string MainFigureText => IsPlayersRow ? OwnRankText : EloText;

    public string SecondFigureText => IsPlayersRow ? Players?.Players.ToString("N0", TextFormat.Culture) ?? string.Empty : DuelsText;

    public string RecordText => Entry.Movie.DuelCount > 0
        ? TextFormat.Record(Entry.Movie.WinCount, Entry.LossCount)
        : string.Empty;

    public string WinRateText => Entry.WinRate is { } rate
        ? TextFormat.Fill(Strings.Format_Percent, rate)
        : string.Empty;

    public bool Matches(string search) =>
        Title.Contains(search, StringComparison.CurrentCultureIgnoreCase)
        || Entry.Movie.Title.Contains(search, StringComparison.CurrentCultureIgnoreCase)
        || (Entry.Movie.OriginalTitle?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false)
        || (Entry.Movie.Director?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false);

    public bool IsSameAs(RankingRowViewModel other) =>
        other is not null
        && MovieId == other.MovieId
        && Entry.Rank == other.Entry.Rank
        && Players == other.Players
        && IsPlayersRow == other.IsPlayersRow
        && Exclusion == other.Exclusion
        && SectionTitle == other.SectionTitle
        && Entry.Movie.EloRating == other.Entry.Movie.EloRating
        && Entry.Movie.DuelCount == other.Entry.Movie.DuelCount;
}
