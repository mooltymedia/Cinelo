using MooltyMovie.Core.Profiles;

namespace MooltyMovie.ViewModels;

public sealed record MovieSelectionChoice(MovieSelection Value, string Name)
{
    public static IReadOnlyList<MovieSelectionChoice> All =>
        [.. MovieSelections.All.Select(selection => new MovieSelectionChoice(selection, MovieSelections.DisplayName(selection)))];
}
