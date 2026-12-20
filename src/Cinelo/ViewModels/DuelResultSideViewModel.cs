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

    public string RankText => rankAfter is { } rank ? FrenchFormat.Ordinal(rank) : "–";

    public int RankMove => rankBefore is { } before && rankAfter is { } after ? before - after : 0;

    public bool IsNewEntry => rankBefore is null && rankAfter is not null;

    public bool IsRankUp => RankMove > 0 || IsNewEntry;

    public bool IsRankDown => RankMove < 0;

    public string RankMoveText => (rankBefore, rankAfter) switch
    {
        (null, not null) => "Nouveau",
        _ when RankMove > 0 => $"▲ {FrenchFormat.Places(RankMove)}",
        _ when RankMove < 0 => $"▼ {FrenchFormat.Places(-RankMove)}",
        _ => "rang inchangé",
    };

    public string EloText => eloAfter.ToString("0", CultureInfo.InvariantCulture);

    public bool IsGain => Math.Round(eloChange) >= 0;

    public string ChangeText => FrenchFormat.Change(eloChange);

    public string RecordText => FrenchFormat.Record(winCount, lossCount);
}
