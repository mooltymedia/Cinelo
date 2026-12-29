using Microsoft.Data.Sqlite;
using MooltyMovie.Core.Configuration;

namespace MooltyMovie.Tests.Configuration;

public sealed class StartupFailureTests
{
    private const string Directory = @"C:\Programmes\MooltyMovie";

    [Theory]
    [InlineData(8)]
    [InlineData(14)]
    public void Describe_ExplainsAProtectedDirectoryWhenTheDatabaseCannotBeWritten(int errorCode)
    {
        var message = StartupFailure.Describe(new SqliteException("unable to open", errorCode), Directory);

        Assert.Contains(Directory, message);
        Assert.Contains("Déplace le dossier", message);
        Assert.DoesNotContain("unable to open", message);
    }

    [Fact]
    public void Describe_ExplainsAProtectedDirectoryWhenAccessIsDenied()
    {
        var message = StartupFailure.Describe(new UnauthorizedAccessException("Access denied"), Directory);

        Assert.Contains("Déplace le dossier", message);
        Assert.DoesNotContain("Access denied", message);
    }

    [Fact]
    public void Describe_KeepsTheMessageOfOtherFailures()
    {
        var message = StartupFailure.Describe(new InvalidOperationException("Cause inconnue"), Directory);

        Assert.Contains("Cause inconnue", message);
    }
}
