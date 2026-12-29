using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MooltyMovie.Core.Configuration;
using MooltyMovie.Core.Localization;
using MooltyMovie.Core.Movies;
using MooltyMovie.Core.Profiles;
using MooltyMovie.Core.Ranking;

namespace MooltyMovie.ViewModels;

public partial class AboutViewModel(IMovieRepository movieRepository, ProfileContext profileContext, MooltyMoviePaths paths) : ObservableObject
{
    public string Version { get; } = AppInfo.Version;

    public string Author { get; } = AppInfo.Author;

    public string Copyright { get; } = AppInfo.Copyright;

    public string RepositoryUrl { get; } = AppInfo.RepositoryUrl;

    public string TmdbUrl { get; } = AppInfo.TmdbUrl;

    public string DataDirectory => paths.DataDirectory;

    public string Runtime { get; } = $"{RuntimeInformation.FrameworkDescription} · {RuntimeInformation.OSDescription}";

    [ObservableProperty]
    public partial string LibrarySummary { get; private set; } = string.Empty;

    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            var entries = RankingBuilder.Build(await movieRepository.GetForProfileAsync(profileContext.Current, cancellationToken));
            var ranked = entries.Count(entry => entry.IsRanked);
            var excluded = entries.Count(entry => entry.IsExcluded);
            LibrarySummary = TextFormat.Fill(
                Strings.About_LibrarySummary,
                TextFormat.Count(entries.Count, Strings.Count_Movies_One, Strings.Count_Movies_Other),
                TextFormat.Count(ranked, Strings.Count_Ranked_One, Strings.Count_Ranked_Other),
                TextFormat.Count(excluded, Strings.Count_Excluded_One, Strings.Count_Excluded_Other));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LibrarySummary = string.Empty;
        }
    }

    [RelayCommand]
    private void OpenLink(string? url) => Open(string.IsNullOrEmpty(url) ? RepositoryUrl : url);

    [RelayCommand]
    private void OpenDataDirectory()
    {
        if (Directory.Exists(DataDirectory))
        {
            Open(DataDirectory);
        }
    }

    private static void Open(string target) =>
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
}
