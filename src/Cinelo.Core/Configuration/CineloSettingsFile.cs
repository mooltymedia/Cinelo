using System.Text.Encodings.Web;
using System.Text.Json;

namespace Cinelo.Core.Configuration;

public static class CineloSettingsFile
{
    public const string FileName = "config.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static bool EnsureExists(string filePath)
    {
        if (File.Exists(filePath))
        {
            return false;
        }

        Save(filePath, new CineloSettings());
        return true;
    }

    public static void Save(string filePath, CineloSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var document = new Dictionary<string, CineloSettings> { [CineloSettings.SectionName] = settings };
        File.WriteAllText(filePath, JsonSerializer.Serialize(document, SerializerOptions));
    }
}
