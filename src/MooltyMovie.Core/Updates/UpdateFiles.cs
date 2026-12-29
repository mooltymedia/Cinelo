using System.IO.Compression;
using MooltyMovie.Core.Configuration;

namespace MooltyMovie.Core.Updates;

public static class UpdateFiles
{
    public const string ExecutableName = "MooltyMovie.exe";

    private const string DirectoryName = "updates";

    private const string PreviousSuffix = ".old";

    public static string DirectoryIn(string dataDirectory) => Path.Combine(dataDirectory, DirectoryName);

    public static void Clear(string dataDirectory)
    {
        var directory = DirectoryIn(dataDirectory);
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    public static string Extract(string archivePath)
    {
        var directory = Path.ChangeExtension(archivePath, null);
        ZipFile.ExtractToDirectory(archivePath, directory);

        var executablePath = Path.Combine(directory, ExecutableName);
        return File.Exists(executablePath) ? executablePath : throw new UpdateCorruptedException();
    }

    public static void Replace(string sourceDirectory, string executablePath)
    {
        var targetDirectory = Path.GetDirectoryName(Path.GetFullPath(executablePath))!;
        var replacements = Directory.GetFiles(sourceDirectory)
            .Where(source => !IsUserFile(source))
            .Select(source => (Source: source, Target: TargetPath(source, targetDirectory, executablePath)))
            .ToList();
        var done = new List<string>();

        try
        {
            foreach (var (source, target) in replacements)
            {
                if (File.Exists(target))
                {
                    File.Move(target, target + PreviousSuffix, overwrite: true);
                }

                done.Add(target);
                File.Copy(source, target);
            }
        }
        catch
        {
            foreach (var target in done)
            {
                Restore(target);
            }

            throw;
        }

        foreach (var target in done)
        {
            TryDelete(target + PreviousSuffix);
        }
    }

    private static string TargetPath(string source, string targetDirectory, string executablePath) =>
        string.Equals(Path.GetFileName(source), ExecutableName, StringComparison.OrdinalIgnoreCase)
            ? Path.GetFullPath(executablePath)
            : Path.Combine(targetDirectory, Path.GetFileName(source));

    private static bool IsUserFile(string path) =>
        string.Equals(Path.GetFileName(path), MooltyMovieSettingsFile.FileName, StringComparison.OrdinalIgnoreCase)
        || Path.GetFileName(path).StartsWith(MooltyMoviePaths.DatabaseFileName, StringComparison.OrdinalIgnoreCase);

    private static void Restore(string target)
    {
        TryDelete(target);
        if (File.Exists(target + PreviousSuffix))
        {
            File.Move(target + PreviousSuffix, target, overwrite: true);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
