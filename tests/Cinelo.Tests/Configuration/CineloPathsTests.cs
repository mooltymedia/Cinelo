using Cinelo.Core.Configuration;

namespace Cinelo.Tests.Configuration;

public sealed class CineloPathsTests
{
    private const string ApplicationDirectory = @"C:\Apps\Cinelo";

    [Theory]
    [InlineData("", ApplicationDirectory)]
    [InlineData("data", @"C:\Apps\Cinelo\data")]
    [InlineData(@"D:\Cinelo", @"D:\Cinelo")]
    public void FromSettings_ResolvesTheDataDirectory(string dataDirectory, string expected) =>
        Assert.Equal(expected, CineloPaths.FromSettings(new CineloSettings { DataDirectory = dataDirectory }, ApplicationDirectory).DataDirectory);

    [Fact]
    public void FromSettings_ExpandsEnvironmentVariables() =>
        Assert.Equal(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MooltyMedia", "Cinelo"),
            CineloPaths.FromSettings(new CineloSettings { DataDirectory = @"%LOCALAPPDATA%\MooltyMedia\Cinelo" }, ApplicationDirectory).DataDirectory);
}
