namespace Cinelo.Core.Updates;

public static class InstallationKinds
{
    public static InstallationKind? Detect(string applicationDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationDirectory);

        if (File.Exists(Path.Combine(applicationDirectory, "Cinelo.dll")))
        {
            return null;
        }

        if (Directory.EnumerateFiles(applicationDirectory, "unins???.exe").Any())
        {
            return InstallationKind.Setup;
        }

        return File.Exists(Path.Combine(applicationDirectory, "wpfgfx_cor3.dll"))
            ? InstallationKind.PortableWithRuntime
            : InstallationKind.PortableWithoutRuntime;
    }

    public static string FileName(this InstallationKind kind, Version version) => kind switch
    {
        InstallationKind.Setup => $"Cinelo-{version}-setup.exe",
        InstallationKind.PortableWithRuntime => $"Cinelo-{version}-portable.zip",
        InstallationKind.PortableWithoutRuntime => $"Cinelo-{version}-portable-sans-dotnet.zip",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
