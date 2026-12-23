using System.IO.Compression;
using Cinelo.Core.Updates;

namespace Cinelo.Tests.Updates;

public sealed class UpdateFilesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "cinelo-tests", Guid.NewGuid().ToString("N"));
    private readonly string _source;
    private readonly string _target;

    public UpdateFilesTests()
    {
        _source = Directory.CreateDirectory(Path.Combine(_root, "source")).FullName;
        _target = Directory.CreateDirectory(Path.Combine(_root, "target")).FullName;
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Replace_ReplacesProgramFilesAndKeepsUserFiles()
    {
        Write(_source, "Cinelo.exe", "new");
        Write(_source, "added.dll", "new");
        Write(_source, "config.json", "new");
        Write(_source, "cinelo.db", "new");
        Write(_target, "Cinelo.exe", "old");
        Write(_target, "config.json", "mine");
        Write(_target, "cinelo.db", "mine");

        UpdateFiles.Replace(_source, Path.Combine(_target, "Cinelo.exe"));

        Assert.Equal("new", Read("Cinelo.exe"));
        Assert.Equal("new", Read("added.dll"));
        Assert.Equal("mine", Read("config.json"));
        Assert.Equal("mine", Read("cinelo.db"));
        Assert.Equal(4, Directory.GetFiles(_target).Length);
    }

    [Fact]
    public void Replace_KeepsTheNameOfARenamedExecutable()
    {
        Write(_source, "Cinelo.exe", "new");
        Write(_target, "Films.exe", "old");

        UpdateFiles.Replace(_source, Path.Combine(_target, "Films.exe"));

        Assert.Equal("new", Read("Films.exe"));
        Assert.Single(Directory.GetFiles(_target));
    }

    [Fact]
    public void Replace_WhenAFileIsLocked_RestoresEverything()
    {
        Write(_source, "Cinelo.exe", "new");
        Write(_source, "added.dll", "new");
        Write(_source, "locked.dll", "new");
        Write(_target, "Cinelo.exe", "old");
        Write(_target, "locked.dll", "old");

        using (new FileStream(Path.Combine(_target, "locked.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.ThrowsAny<IOException>(() => UpdateFiles.Replace(_source, Path.Combine(_target, "Cinelo.exe")));
        }

        Assert.Equal("old", Read("Cinelo.exe"));
        Assert.Equal("old", Read("locked.dll"));
        Assert.Equal(2, Directory.GetFiles(_target).Length);
    }

    [Fact]
    public void Extract_ReturnsTheExecutable()
    {
        Write(_source, "Cinelo.exe", "new");
        var archivePath = Path.Combine(_root, "Cinelo-4.2.0-portable.zip");
        ZipFile.CreateFromDirectory(_source, archivePath);

        var executablePath = UpdateFiles.Extract(archivePath);

        Assert.Equal(Path.Combine(_root, "Cinelo-4.2.0-portable", "Cinelo.exe"), executablePath);
        Assert.Equal("new", File.ReadAllText(executablePath));
    }

    [Fact]
    public void Extract_WithoutTheExecutable_Fails()
    {
        Write(_source, "other.txt", "x");
        var archivePath = Path.Combine(_root, "Cinelo-4.2.0-portable.zip");
        ZipFile.CreateFromDirectory(_source, archivePath);

        Assert.Throws<UpdateCorruptedException>(() => UpdateFiles.Extract(archivePath));
    }

    [Fact]
    public void Clear_RemovesOnlyTheUpdates()
    {
        Write(Directory.CreateDirectory(UpdateFiles.DirectoryIn(_target)).FullName, "Cinelo.zip", "x");
        Write(_target, "cinelo.db", "mine");

        UpdateFiles.Clear(_target);
        UpdateFiles.Clear(_target);

        Assert.False(Directory.Exists(UpdateFiles.DirectoryIn(_target)));
        Assert.Equal("mine", Read("cinelo.db"));
    }

    [Theory]
    [InlineData("Cinelo.dll", null)]
    [InlineData("unins000.exe", InstallationKind.Setup)]
    [InlineData("wpfgfx_cor3.dll", InstallationKind.PortableWithRuntime)]
    [InlineData("e_sqlite3.dll", InstallationKind.PortableWithoutRuntime)]
    public void Detect_ReadsTheKindFromTheFiles(string fileName, InstallationKind? expected)
    {
        Write(_target, "Cinelo.exe", "x");
        Write(_target, fileName, "x");

        Assert.Equal(expected, InstallationKinds.Detect(_target));
    }

    [Fact]
    public void Command_RoundTrips()
    {
        var command = new UpdateCommand(Path.Combine(_target, "Cinelo.exe"), 42, ["--Cinelo:Sounds", "false"]);

        var parsed = UpdateCommand.Parse(command.ToArguments());

        Assert.NotNull(parsed);
        Assert.Equal(command.ExecutablePath, parsed.ExecutablePath);
        Assert.Equal(42, parsed.ProcessId);
        Assert.Equal(command.Arguments, parsed.Arguments);
        Assert.Null(UpdateCommand.Parse([]));
        Assert.Null(UpdateCommand.Parse(["--install-update", "Cinelo.exe", "42"]));
        Assert.Null(UpdateCommand.Parse(["--Cinelo:Sounds", "false", "x"]));
    }

    private static void Write(string directory, string name, string content) => File.WriteAllText(Path.Combine(directory, name), content);

    private string Read(string name) => File.ReadAllText(Path.Combine(_target, name));
}
