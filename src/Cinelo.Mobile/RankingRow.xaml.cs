using System.Globalization;
using Cinelo.Services;
using Cinelo.ViewModels;

namespace Cinelo.Mobile;

public partial class RankingRow : ContentView
{
    public static readonly BindableProperty ShowSectionsProperty =
        BindableProperty.Create(nameof(ShowSections), typeof(bool), typeof(RankingRow), true, propertyChanged: (row, _, _) => ((RankingRow)row).UpdateSection());

    private static readonly Color _primary = Color.FromArgb("#F2F2F5");
    private static readonly Color _secondary = Color.FromArgb("#9A9AA8");

    public RankingRow()
    {
        InitializeComponent();
    }

    public event EventHandler<RankingRowViewModel>? Selected;

    public bool ShowSections
    {
        get => (bool)GetValue(ShowSectionsProperty);
        set => SetValue(ShowSectionsProperty, value);
    }

    public static string DetailsOf(RankingRowViewModel row) => string.Join(
        " · ",
        new[] { row.Entry.Movie.ReleaseYear?.ToString(CultureInfo.InvariantCulture), row.Entry.Movie.Director }
            .Where(part => !string.IsNullOrEmpty(part)));

    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();
        if (BindingContext is not RankingRowViewModel row)
        {
            return;
        }

        var medal = MedalStyle.From(row.Tier);
        Medal.IsVisible = medal is not null;
        Medal.Background = medal?.MedalBrush;
        RowBox.Background = medal?.RowBrush ?? new SolidColorBrush(Colors.Transparent);
        Ring.IsVisible = medal is not null || row.Tier == RankTier.Top10;
        Ring.Stroke = medal is null ? Color.FromArgb("#80E5A00D") : Color.FromArgb("#66FFFFFF");
        Ring.WidthRequest = Ring.HeightRequest = medal is null ? 36 : 32;
        RankLabel.TextColor = medal?.RankColor ?? (row.Tier is RankTier.Other or RankTier.None ? _secondary : _primary);
        RankLabel.FontSize = row.RankText.Length > 3 ? 13 : 17;
        EloLabel.TextColor = medal?.TextColor ?? _primary;
        Figures.IsVisible = row.Entry.IsRanked;
        DetailsLabel.Text = DetailsOf(row);
        UndefeatedPill.IsVisible = row.IsUndefeated;
        PosterFrame.StrokeThickness = row.IsUndefeated ? 2 : 0;
        PosterFrame.WidthRequest = medal is null ? 48 : 64;
        PosterFrame.HeightRequest = medal is null ? 72 : 96;
        PosterFrame.Opacity = row.IsExcluded ? 0.45 : 1;
        Poster.Source = DrawnPosterLoader.Load(row.Entry.Movie.CatalogId);
        UpdateSection();
    }

    private void UpdateSection() =>
        Section.IsVisible = ShowSections && BindingContext is RankingRowViewModel { HasSection: true };

    private void OnTapped(object? sender, TappedEventArgs e)
    {
        if (BindingContext is RankingRowViewModel row)
        {
            Selected?.Invoke(this, row);
        }
    }
}
