using System.Globalization;
using MooltyMovie.Core.Localization;

namespace MooltyMovie.ViewModels;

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

    public string RoleText => IsWinner ? Strings.Result_Winner : Strings.Result_Loser;

    public int? RankBefore { get; } = rankBefore;

    public int? RankAfter { get; } = rankAfter;

    public double EloBefore => EloAfter - EloChange;

    public double EloAfter { get; } = eloAfter;

    public double EloChange { get; } = eloChange;

    public string RankText => RankAfter is { } rank ? TextFormat.Ordinal(rank) : "–";

    public int RankMove => RankBefore is { } before && RankAfter is { } after ? before - after : 0;

    public bool IsNewEntry => RankBefore is null && RankAfter is not null;

    public bool IsRankUp => RankMove > 0 || IsNewEntry;

    public bool IsRankDown => RankMove < 0;

    public string RankMoveText => (RankBefore, RankAfter) switch
    {
        (null, not null) => Strings.Result_NewEntry,
        _ when RankMove > 0 => $"▲ {TextFormat.Places(RankMove)}",
        _ when RankMove < 0 => $"▼ {TextFormat.Places(-RankMove)}",
        _ => Strings.Result_RankUnchanged,
    };

    public string EloText => EloAfter.ToString("0", CultureInfo.InvariantCulture);

    public bool IsGain => Math.Round(EloChange) >= 0;

    public string ChangeText => TextFormat.Change(EloChange);

    public string RecordText => TextFormat.Record(winCount, lossCount);
}
