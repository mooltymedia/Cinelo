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
        File.WriteAllText(FilePath, """{ "Cinelo": { "TmdbApiKey": "kept" } }""");

        Assert.False(CineloSettingsFile.EnsureExists(FilePath));
        Assert.Contains("kept", File.ReadAllText(FilePath), StringComparison.Ordinal);
    }

    [Fact]
    public void EnsureExists_WithoutDataDirectory_OmitsIt()
    {
        CineloSettingsFile.EnsureExists(FilePath, includeDataDirectory: false);

        var section = ReadSection();
        Assert.False(section.ContainsKey(nameof(CineloSettings.DataDirectory)));
        Assert.Equal(string.Empty, section[nameof(CineloSettings.MoviesDirectory)]?.GetValue<string>());
    }

    [Fact]
    public void SaveUserSettings_UpdatesEditableValuesAndKeepsTheOthers()
    {
        File.WriteAllText(FilePath, """
            {
              "Cinelo": { "DataDirectory": "D:\\Cinelo", "MoviesDirectory": "old", "TmdbApiKey": "" },
              "Other": { "Value": 42 }
            }
            """);

        CineloSettingsFile.SaveUserSettings(FilePath, new CineloSettings
        {
            DataDirectory = "ignored",
            MoviesDirectory = @"\\NAS\Films",
            TmdbApiKey = "new-key",
            Sounds = false,
            CheckForUpdates = false,
        });

        var document = JsonNode.Parse(File.ReadAllText(FilePath))!;
        var section = ReadSection();
        Assert.Equal(@"D:\Cinelo", section[nameof(CineloSettings.DataDirectory)]?.GetValue<string>());
        Assert.Equal(@"\\NAS\Films", section[nameof(CineloSettings.MoviesDirectory)]?.GetValue<string>());
        Assert.Equal("new-key", section[nameof(CineloSettings.TmdbApiKey)]?.GetValue<string>());
        Assert.False(section[nameof(CineloSettings.Sounds)]?.GetValue<bool>());
        Assert.False(section[nameof(CineloSettings.CheckForUpdates)]?.GetValue<bool>());
        Assert.Equal(42, document["Other"]?["Value"]?.GetValue<int>());
    }

    [Fact]
    public void SaveUserSettings_WhenFileIsMissing_CreatesIt()
    {
        CineloSettingsFile.SaveUserSettings(FilePath, new CineloSettings { TmdbApiKey = "key" });

        Assert.Equal("key", ReadSection()[nameof(CineloSettings.TmdbApiKey)]?.GetValue<string>());
    }

    [Fact]
    public void SaveLanguage_ChangesNothingElse()
    {
        File.WriteAllText(FilePath, """{ "Cinelo": { "TmdbApiKey": "kept" } }""");

        CineloSettingsFile.SaveLanguage(FilePath, "en");

        var section = ReadSection();
        Assert.Equal("en", section[nameof(CineloSettings.Language)]?.GetValue<string>());
        Assert.Equal("kept", section[nameof(CineloSettings.TmdbApiKey)]?.GetValue<string>());
        Assert.Equal(2, section.Count);
    }

    private JsonObject ReadSection() =>
        JsonNode.Parse(File.ReadAllText(FilePath))![CineloSettings.SectionName]!.AsObject();
}
