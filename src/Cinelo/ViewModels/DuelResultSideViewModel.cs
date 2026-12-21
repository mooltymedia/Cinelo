using System.Globalization;

namespace Cinelo.ViewModels;

public sealed class DuelResultSideViewModel(
    string title,
    bool isWinner,
    int? rankBefore,
    int? rankAfter,
    double eloAfter,
    double eloChange,
    int winCount,
    int lossCount)
{
    public string Title { get; } = title;

    public bool IsWinner { get; } = isWinner;

    public string RoleText => IsWinner ? "Gagnant" : "Perdant";

    public int? RankBefore { get; } = rankBefore;

    public int? RankAfter { get; } = rankAfter;

    public double EloBefore => EloAfter - EloChange;

    public double EloAfter { get; } = eloAfter;

    public double EloChange { get; } = eloChange;

    public string RankText => RankAfter is { } rank ? FrenchFormat.Ordinal(rank) : "–";

    public int RankMove => RankBefore is { } before && RankAfter is { } after ? before - after : 0;

    public bool IsNewEntry => RankBefore is null && RankAfter is not null;

    public bool IsRankUp => RankMove > 0 || IsNewEntry;

    public bool IsRankDown => RankMove < 0;

    public string RankMoveText => (RankBefore, RankAfter) switch
    {
        (null, not null) => "Nouveau",
        _ when RankMove > 0 => $"▲ {FrenchFormat.Places(RankMove)}",
        _ when RankMove < 0 => $"▼ {FrenchFormat.Places(-RankMove)}",
        _ => "rang inchangé",
    };

    public string EloText => EloAfter.ToString("0", CultureInfo.InvariantCulture);

    public bool IsGain => Math.Round(EloChange) >= 0;

    public string ChangeText => FrenchFormat.Change(EloChange);

    public string RecordText => FrenchFormat.Record(winCount, lossCount);
}
