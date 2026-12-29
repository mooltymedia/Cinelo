using System.IO;
using System.Runtime.InteropServices;

namespace MooltyMovie.Services;

internal static class StorePackage
{
    private const int Success = 0;

    private const int FamilyNameCapacity = 256;

    public static string? DataDirectory { get; } = FindDataDirectory();

    public static bool IsCurrent => DataDirectory is not null;

    public static string? BackupDirectory => IsCurrent && Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) is { Length: > 0 } documents
        ? Path.Combine(documents, "MooltyMovie")
        : null;

    private static string? FindDataDirectory()
    {
        var length = FamilyNameCapacity;
        var name = new char[length];
        if (GetCurrentPackageFamilyName(ref length, name) != Success)
        {
            return null;
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Packages",
            new string(name, 0, length - 1),
            "LocalState");
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetCurrentPackageFamilyName(ref int length, [Out] char[] name);
}
