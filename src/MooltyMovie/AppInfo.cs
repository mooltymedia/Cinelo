using System.Reflection;
using MooltyMovie.Core.Updates;

namespace MooltyMovie;

public static class AppInfo
{
    public const string Name = "MooltyMovie";

    public const string Author = "Mathieu Colin";

    public const string RepositoryUrl = UpdateClient.RepositoryUrl;

    public const string TmdbUrl = "https://www.themoviedb.org";

    public static string Copyright { get; } =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? $"© {Author}";

    public static string Version { get; } = ReadVersion();

    public static string Title { get; } = $"{Name} {Version}";

    public static string SyncServer { get; } = ReadMetadata("MooltyMovieSyncServer");

    public static string PlayersServer { get; } = ReadMetadata("MooltyMoviePlayersServer");

    public static string UserAgent { get; } = $"{Name}/{Version}";

    private static string ReadMetadata(string key) =>
        typeof(AppInfo).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(metadata => metadata.Key == key)?.Value ?? string.Empty;

    private static string ReadVersion()
    {
        var informationalVersion = typeof(AppInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        return informationalVersion?.Split('+')[0]
            ?? typeof(AppInfo).Assembly.GetName().Version?.ToString(3)
            ?? "0.0.0";
    }
}
