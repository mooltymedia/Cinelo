using System.Text.Json.Nodes;
using MooltyMovie.Core.Configuration;

namespace MooltyMovie.Tests.Configuration;

public sealed class MooltyMovieSettingsFileTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "mooltymovie-tests", Guid.NewGuid().ToString("N"));

    public MooltyMovieSettingsFileTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private string FilePath => Path.Combine(_directory, MooltyMovieSettingsFile.FileName);

    [Fact]
    public void EnsureExists_WritesDefaultsOnlyOnce()
    {
        Assert.True(MooltyMovieSettingsFile.EnsureExists(FilePath));
        File.WriteAllText(FilePath, """{ "MooltyMovie": { "Unknown": "kept" } }""");

        Assert.False(MooltyMovieSettingsFile.EnsureExists(FilePath));
        Assert.Contains("kept", File.ReadAllText(FilePath), StringComparison.Ordinal);
    }

    [Fact]
    public void EnsureExists_WithoutDataDirectory_OmitsIt()
    {
        MooltyMovieSettingsFile.EnsureExists(FilePath, includeDataDirectory: false);

        var section = ReadSection();
        Assert.False(section.ContainsKey(nameof(MooltyMovieSettings.DataDirectory)));
        Assert.True(section[nameof(MooltyMovieSettings.Sounds)]?.GetValue<bool>());
    }

    [Fact]
    public void SaveUserSettings_UpdatesEditableValuesAndKeepsTheOthers()
    {
        File.WriteAllText(FilePath, """
            {
              "MooltyMovie": { "DataDirectory": "D:\\MooltyMovie", "MoviesDirectory": "old", "Sounds": true },
              "Other": { "Value": 42 }
            }
            """);

        MooltyMovieSettingsFile.SaveUserSettings(FilePath, new MooltyMovieSettings
        {
            DataDirectory = "ignored",
            Sounds = false,
            CheckForUpdates = false,
        });

        var document = JsonNode.Parse(File.ReadAllText(FilePath))!;
        var section = ReadSection();
        Assert.Equal(@"D:\MooltyMovie", section[nameof(MooltyMovieSettings.DataDirectory)]?.GetValue<string>());
        Assert.Equal("old", section["MoviesDirectory"]?.GetValue<string>());
        Assert.False(section[nameof(MooltyMovieSettings.Sounds)]?.GetValue<bool>());
        Assert.False(section[nameof(MooltyMovieSettings.CheckForUpdates)]?.GetValue<bool>());
        Assert.Equal(42, document["Other"]?["Value"]?.GetValue<int>());
    }

    [Fact]
    public void SaveUserSettings_WhenFileIsMissing_CreatesIt()
    {
        MooltyMovieSettingsFile.SaveUserSettings(FilePath, new MooltyMovieSettings { Sounds = false });

        Assert.False(ReadSection()[nameof(MooltyMovieSettings.Sounds)]?.GetValue<bool>());
    }

    [Fact]
    public void SaveLanguage_ChangesNothingElse()
    {
        File.WriteAllText(FilePath, """{ "MooltyMovie": { "Unknown": "kept" } }""");

        MooltyMovieSettingsFile.SaveLanguage(FilePath, "en");

        var section = ReadSection();
        Assert.Equal("en", section[nameof(MooltyMovieSettings.Language)]?.GetValue<string>());
        Assert.Equal("kept", section["Unknown"]?.GetValue<string>());
        Assert.Equal(2, section.Count);
    }

    private JsonObject ReadSection() =>
        JsonNode.Parse(File.ReadAllText(FilePath))![MooltyMovieSettings.SectionName]!.AsObject();
}
