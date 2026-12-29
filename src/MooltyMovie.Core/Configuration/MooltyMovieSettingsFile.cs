using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MooltyMovie.Core.Configuration;

public static class MooltyMovieSettingsFile
{
    public const string FileName = "config.json";

    private const string LegacySectionName = "Cinelo";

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

        Save(filePath, new MooltyMovieSettings(), includeDataDirectory);
        return true;
    }

    public static void SaveUserSettings(string filePath, MooltyMovieSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        Update(filePath, section =>
        {
            section[nameof(MooltyMovieSettings.Language)] = settings.Language;
            section[nameof(MooltyMovieSettings.QuickKeyboardChoice)] = settings.QuickKeyboardChoice;
            section[nameof(MooltyMovieSettings.ShowDuelStats)] = settings.ShowDuelStats;
            section[nameof(MooltyMovieSettings.Animations)] = settings.Animations;
            section[nameof(MooltyMovieSettings.Sounds)] = settings.Sounds;
            section[nameof(MooltyMovieSettings.CheckForUpdates)] = settings.CheckForUpdates;
        });
    }

    public static void SaveLanguage(string filePath, string language) =>
        Update(filePath, section => section[nameof(MooltyMovieSettings.Language)] = language);

    public static IReadOnlyDictionary<string, string?> ReadLegacy(string filePath)
    {
        var section = File.Exists(filePath)
            ? (JsonNode.Parse(File.ReadAllText(filePath)) as JsonObject)?[LegacySectionName] as JsonObject
            : null;
        return (section ?? []).ToDictionary(
            entry => $"{MooltyMovieSettings.SectionName}:{entry.Key}",
            entry => entry.Value?.ToString());
    }

    private static void Update(string filePath, Action<JsonObject> apply)
    {
        var document = File.Exists(filePath)
            ? JsonNode.Parse(File.ReadAllText(filePath)) as JsonObject ?? []
            : [];

        if (document[MooltyMovieSettings.SectionName] is not JsonObject section)
        {
            section = document[LegacySectionName] as JsonObject ?? [];
            document.Remove(LegacySectionName);
            document[MooltyMovieSettings.SectionName] = section;
        }

        apply(section);

        var temporaryPath = $"{filePath}.tmp";
        File.WriteAllText(temporaryPath, document.ToJsonString(SerializerOptions));
        File.Move(temporaryPath, filePath, overwrite: true);
    }

    public static void Save(string filePath, MooltyMovieSettings settings, bool includeDataDirectory = true)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var section = JsonSerializer.SerializeToNode(settings, SerializerOptions)!.AsObject();
        if (!includeDataDirectory)
        {
            section.Remove(nameof(MooltyMovieSettings.DataDirectory));
        }

        var document = new JsonObject { [MooltyMovieSettings.SectionName] = section };
        File.WriteAllText(filePath, document.ToJsonString(SerializerOptions));
    }
}
