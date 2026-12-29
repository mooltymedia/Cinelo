using MooltyMovie.Core.Configuration;

namespace MooltyMovie.Tests.Configuration;

public sealed class LegacyNameTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mooltymovie-tests-").FullName;

    [Fact]
    public void EnsureDirectoriesExist_TakesOverTheCineloDatabase()
    {
        Write("cinelo.db", "duels");
        Write("cinelo.db-wal", "last duels");

        new MooltyMoviePaths(_directory).EnsureDirectoriesExist();

        Assert.Equal("duels", Read("mooltymovie.db"));
        Assert.Equal("last duels", Read("mooltymovie.db-wal"));
        Assert.Empty(Directory.GetFiles(_directory, "cinelo.db*"));
    }

    [Fact]
    public void EnsureDirectoriesExist_NeverReplacesTheCurrentDatabase()
    {
        Write("cinelo.db", "old");
        Write("mooltymovie.db", "current");

        new MooltyMoviePaths(_directory).EnsureDirectoriesExist();

        Assert.Equal("current", Read("mooltymovie.db"));
        Assert.Equal("old", Read("cinelo.db"));
    }

    [Fact]
    public void EnsureDirectoriesExist_LeavesADatabaseStillInUseUntouched()
    {
        Write("cinelo.db", "duels");
        Write("cinelo.db-wal", "last duels");

        using (new FileStream(Path.Combine(_directory, "cinelo.db"), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
        {
            Assert.Throws<IOException>(new MooltyMoviePaths(_directory).EnsureDirectoriesExist);
        }

        Assert.Equal("last duels", Read("cinelo.db-wal"));
        Assert.False(File.Exists(Path.Combine(_directory, "mooltymovie.db")));
    }

    [Fact]
    public void ReadLegacy_ReturnsTheCineloSettingsUnderTheNewName()
    {
        Write("config.json", """{ "Cinelo": { "DataDirectory": "D:\\Films", "Sounds": false } }""");

        var values = MooltyMovieSettingsFile.ReadLegacy(Path.Combine(_directory, "config.json"));

        Assert.Equal("D:\\Films", values["MooltyMovie:DataDirectory"]);
        Assert.Equal("false", values["MooltyMovie:Sounds"]);
    }

    [Fact]
    public void SaveLanguage_MovesTheCineloSettingsToTheNewName()
    {
        Write("config.json", """{ "Cinelo": { "DataDirectory": "D:\\Films" } }""");

        MooltyMovieSettingsFile.SaveLanguage(Path.Combine(_directory, "config.json"), "en");

        var json = Read("config.json");
        Assert.DoesNotContain("Cinelo", json);
        Assert.Contains("\"MooltyMovie\"", json);
        Assert.Contains("D:\\\\Films", json);
        Assert.Contains("\"en\"", json);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private void Write(string name, string content) => File.WriteAllText(Path.Combine(_directory, name), content);

    private string Read(string name) => File.ReadAllText(Path.Combine(_directory, name));
}
