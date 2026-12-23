using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cinelo.Core.Configuration;

public static class CineloSettingsFile
{
    public const string FileName = "config.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static bool EnsureExists(string filePath, bool includeDataDirectory = true)
    {
        if (File.Exists(filePath))
        {
            return false;
        }

        Save(filePath, new CineloSettings(), includeDataDirectory);
        return true;
    }

    public static void SaveUserSettings(string filePath, CineloSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        Update(filePath, section =>
        {
            section[nameof(CineloSettings.Language)] = settings.Language;
            section[nameof(CineloSettings.MoviesDirectory)] = settings.MoviesDirectory;
            section[nameof(CineloSettings.TmdbApiKey)] = settings.TmdbApiKey;
            section[nameof(CineloSettings.OfficialPosters)] = settings.OfficialPosters;
            section[nameof(CineloSettings.QuickKeyboardChoice)] = settings.QuickKeyboardChoice;
            section[nameof(CineloSettings.ShowDuelStats)] = settings.ShowDuelStats;
            section[nameof(CineloSettings.Animations)] = settings.Animations;
            section[nameof(CineloSettings.Sounds)] = settings.Sounds;
            section[nameof(CineloSettings.CheckForUpdates)] = settings.CheckForUpdates;
        });
    }

    public static void SaveLanguage(string filePath, string language) =>
        Update(filePath, section => section[nameof(CineloSettings.Language)] = language);

    private static void Update(string filePath, Action<JsonObject> apply)
    {
        var document = File.Exists(filePath)
            ? JsonNode.Parse(File.ReadAllText(filePath)) as JsonObject ?? []
            : [];

        if (document[CineloSettings.SectionName] is not JsonObject section)
        {
            section = [];
            document[CineloSettings.SectionName] = section;
        }

        apply(section);

        var temporaryPath = $"{filePath}.tmp";
        File.WriteAllText(temporaryPath, document.ToJsonString(SerializerOptions));
        File.Move(temporaryPath, filePath, overwrite: true);
    }

    public static void Save(string filePath, CineloSettings settings, bool includeDataDirectory = true)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var section = JsonSerializer.SerializeToNode(settings, SerializerOptions)!.AsObject();
        if (!includeDataDirectory)
        {
            section.Remove(nameof(CineloSettings.DataDirectory));
        }

        var document = new JsonObject { [CineloSettings.SectionName] = section };
        File.WriteAllText(filePath, document.ToJsonString(SerializerOptions));
    }
}
