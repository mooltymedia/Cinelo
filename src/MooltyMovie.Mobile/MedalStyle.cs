using MooltyMovie.ViewModels;

namespace MooltyMovie.Mobile;

public sealed record MedalStyle(Brush MedalBrush, Brush RowBrush, Color RankColor, Color TextColor)
{
    private static readonly MedalStyle _gold = Create("#FFF1B0", "#FFC93C", "#B8860B", "#33FFC93C", "#3A2A00", "#FFD24A");
    private static readonly MedalStyle _silver = Create("#FFFFFF", "#C9CFD8", "#7D8794", "#29C9CFD8", "#2B3038", "#D9DEE7");
    private static readonly MedalStyle _bronze = Create("#FFD2A8", "#CD7F32", "#7A4318", "#29CD7F32", "#3A1E08", "#E0955A");

    public static MedalStyle? From(RankTier tier) => tier switch
    {
        RankTier.Gold => _gold,
        RankTier.Silver => _silver,
        RankTier.Bronze => _bronze,
        _ => null,
    };

    private static MedalStyle Create(string light, string middle, string dark, string row, string rank, string text)
    {
        var rowColor = Color.FromArgb(row);
        return new MedalStyle(
            new LinearGradientBrush(
                [new GradientStop(Color.FromArgb(light), 0f), new GradientStop(Color.FromArgb(middle), 0.45f), new GradientStop(Color.FromArgb(dark), 1f)],
                new Point(0, 0),
                new Point(1, 1)),
            new LinearGradientBrush(
                [new GradientStop(rowColor, 0f), new GradientStop(rowColor.WithAlpha(0f), 0.85f)],
                new Point(0, 0),
                new Point(1, 0)),
            Color.FromArgb(rank),
            Color.FromArgb(text));
    }
}
