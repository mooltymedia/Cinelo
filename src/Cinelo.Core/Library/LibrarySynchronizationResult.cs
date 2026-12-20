namespace Cinelo.Core.Library;

public sealed record LibrarySynchronizationResult(
    bool IsDirectoryAvailable,
    int PresentCount,
    int AddedCount,
    int UpdatedCount,
    int ReturnedCount,
    int MissingCount,
    IReadOnlyList<string> IgnoredDuplicateFiles)
{
    public static LibrarySynchronizationResult Unavailable(int presentCount) =>
        new(false, presentCount, 0, 0, 0, 0, []);
}
