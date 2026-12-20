using Cinelo.Core.Library;

namespace Cinelo.Core.Movies;

public sealed record MovieLibraryChanges(
    IReadOnlyList<MovieFile> AddedFiles,
    IReadOnlyList<MovieFileUpdate> UpdatedFiles,
    IReadOnlyList<long> MissingMovieIds,
    DateTimeOffset Timestamp)
{
    public bool HasChanges => AddedFiles.Count > 0 || UpdatedFiles.Count > 0 || MissingMovieIds.Count > 0;
}

public sealed record MovieFileUpdate(long MovieId, MovieFile File, bool UpdateTitleAndYear);
