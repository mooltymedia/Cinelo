using MooltyMovie.Core.Configuration;

namespace MooltyMovie.Tests.Configuration;

public sealed class MooltyMoviePathsTests
{
    private const string ApplicationDirectory = @"C:\Apps\MooltyMovie";

    [Theory]
    [InlineData("", ApplicationDirectory)]
    [InlineData("data", @"C:\Apps\MooltyMovie\data")]
    [InlineData(@"D:\MooltyMovie", @"D:\MooltyMovie")]
    public void FromSettings_ResolvesTheDataDirectory(string dataDirectory, string expected) =>
        Assert.Equal(expected, MooltyMoviePaths.FromSettings(new MooltyMovieSettings { DataDirectory = dataDirectory }, ApplicationDirectory).DataDirectory);

    [Fact]
    public void FromSettings_ExpandsEnvironmentVariables() =>
        Assert.Equal(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MooltyMedia", "MooltyMovie"),
            MooltyMoviePaths.FromSettings(new MooltyMovieSettings { DataDirectory = @"%LOCALAPPDATA%\MooltyMedia\MooltyMovie" }, ApplicationDirectory).DataDirectory);
}
