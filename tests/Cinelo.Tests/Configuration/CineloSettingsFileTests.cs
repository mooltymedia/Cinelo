using System.Text.Json.Nodes;
using Cinelo.Core.Configuration;

namespace Cinelo.Tests.Configuration;

public sealed class CineloSettingsFileTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "cinelo-tests", Guid.NewGuid().ToString("N"));

    public CineloSettingsFileTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private string FilePath => Path.Combine(_directory, CineloSettingsFile.FileName);

    [Fact]
    public void EnsureExists_WritesDefaultsOnlyOnce()
    {
        Assert.True(CineloSettingsFile.EnsureExists(FilePath));
        File.WriteAllText(FilePath, """{ "Cinelo": { "Unknown": "kept" } }""");

        Assert.False(CineloSettingsFile.EnsureExists(FilePath));
        Assert.Contains("kept", File.ReadAllText(FilePath), StringComparison.Ordinal);
    }

    [Fact]
    public void EnsureExists_WithoutDataDirectory_OmitsIt()
    {
        CineloSettingsFile.EnsureExists(FilePath, includeDataDirectory: false);

        var section = ReadSection();
        Assert.False(section.ContainsKey(nameof(CineloSettings.DataDirectory)));
        Assert.True(section[nameof(CineloSettings.Sounds)]?.GetValue<bool>());
    }

    [Fact]
    public void SaveUserSettings_UpdatesEditableValuesAndKeepsTheOthers()
    {
        File.WriteAllText(FilePath, """
            {
              "Cinelo": { "DataDirectory": "D:\\Cinelo", "MoviesDirectory": "old", "Sounds": true },
              "Other": { "Value": 42 }
            }
            """);

        CineloSettingsFile.SaveUserSettings(FilePath, new CineloSettings
        {
            DataDirectory = "ignored",
            Sounds = false,
            CheckForUpdates = false,
        });

        var document = JsonNode.Parse(File.ReadAllText(FilePath))!;
        var section = ReadSection();
        Assert.Equal(@"D:\Cinelo", section[nameof(CineloSettings.DataDirectory)]?.GetValue<string>());
        Assert.Equal("old", section["MoviesDirectory"]?.GetValue<string>());
        Assert.False(section[nameof(CineloSettings.Sounds)]?.GetValue<bool>());
        Assert.False(section[nameof(CineloSettings.CheckForUpdates)]?.GetValue<bool>());
        Assert.Equal(42, document["Other"]?["Value"]?.GetValue<int>());
    }

    [Fact]
    public void SaveUserSettings_WhenFileIsMissing_CreatesIt()
    {
        CineloSettingsFile.SaveUserSettings(FilePath, new CineloSettings { Sounds = false });

        Assert.False(ReadSection()[nameof(CineloSettings.Sounds)]?.GetValue<bool>());
    }

    [Fact]
    public void SaveLanguage_ChangesNothingElse()
    {
        File.WriteAllText(FilePath, """{ "Cinelo": { "Unknown": "kept" } }""");

        CineloSettingsFile.SaveLanguage(FilePath, "en");

        var section = ReadSection();
        Assert.Equal("en", section[nameof(CineloSettings.Language)]?.GetValue<string>());
        Assert.Equal("kept", section["Unknown"]?.GetValue<string>());
        Assert.Equal(2, section.Count);
    }

    private JsonObject ReadSection() =>
        JsonNode.Parse(File.ReadAllText(FilePath))![CineloSettings.SectionName]!.AsObject();
}
