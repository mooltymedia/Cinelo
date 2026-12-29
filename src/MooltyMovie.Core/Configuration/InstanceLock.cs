using System.Security.Cryptography;
using System.Text;

namespace MooltyMovie.Core.Configuration;

public sealed class InstanceLock : IDisposable
{
    public const string DevelopmentName = "Development";

    private const string Prefix = "MooltyMedia.MooltyMovie";

    private readonly InstanceSignals _application;
    private readonly InstanceSignals _directory;

    private InstanceLock(InstanceSignals application, InstanceSignals directory)
    {
        _application = application;
        _directory = directory;
    }

    public static InstanceLockResult AcquireOrShowExisting(string instanceName, Func<string> readDataDirectory, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(instanceName);
        ArgumentNullException.ThrowIfNull(readDataDirectory);

        var application = InstanceSignals.AcquireOrShowExisting(ApplicationName(instanceName), timeout, out var existingWasShown);
        if (application is null)
        {
            return new InstanceLockResult(null, existingWasShown);
        }

        InstanceSignals? directory = null;
        try
        {
            directory = InstanceSignals.AcquireOrShowExisting(DirectoryName(readDataDirectory()), timeout, out existingWasShown);
        }
        finally
        {
            if (directory is null)
            {
                application.Dispose();
            }
        }

        return directory is null
            ? new InstanceLockResult(null, existingWasShown)
            : new InstanceLockResult(new InstanceLock(application, directory), false);
    }

    public void OnShowRequested(Action<Action> show)
    {
        ArgumentNullException.ThrowIfNull(show);

        _application.OnShowRequested(show);
        _directory.OnShowRequested(show);
    }

    public void Dispose()
    {
        _directory.Dispose();
        _application.Dispose();
    }

    internal static string DirectoryName(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);

        var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataDirectory)).ToUpperInvariant();
        return $"{Prefix}.{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)))}";
    }

    private static string ApplicationName(string instanceName) =>
        instanceName.Length == 0 ? $"{Prefix}.Instance" : $"{Prefix}.Instance.{instanceName}";
}
