using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Cinelo.Core.Configuration;
using Cinelo.Core.Movies;
using Cinelo.Core.Profiles;
using Cinelo.Core.Ranking;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cinelo.ViewModels;

public partial class AboutViewModel(IMovieRepository movieRepository, ProfileContext profileContext, CineloPaths paths) : ObservableObject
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
            LibrarySummary = $"{Pluralize(entries.Count, "film")} dans la bibliothèque · {Pluralize(ranked, "classé")} · {Pluralize(excluded, "écarté")}";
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

    private static string Pluralize(int count, string word) => count > 1 ? $"{count} {word}s" : $"{count} {word}";

    private static void Open(string target) =>
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
}
