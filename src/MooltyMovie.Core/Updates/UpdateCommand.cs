using System.Diagnostics;
using System.Globalization;
using MooltyMovie.Core.Localization;

namespace MooltyMovie.Core.Updates;

public sealed record UpdateCommand(string ExecutablePath, int ProcessId, IReadOnlyList<string> Arguments)
{
    private const string Name = "--install-update";

    private static readonly TimeSpan ExitTimeout = TimeSpan.FromSeconds(30);

    public static UpdateCommand? Parse(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        return arguments.Count >= 3
            && arguments[0] == Name
            && Path.IsPathFullyQualified(arguments[1])
            && int.TryParse(arguments[2], NumberStyles.None, CultureInfo.InvariantCulture, out var processId)
                ? new UpdateCommand(arguments[1], processId, [.. arguments.Skip(3)])
                : null;
    }

    public IReadOnlyList<string> ToArguments() =>
        [Name, ExecutablePath, ProcessId.ToString(CultureInfo.InvariantCulture), .. Arguments];

    public async Task InstallAsync(string sourceDirectory)
    {
        await WaitForExitAsync();
        await Task.Run(() => UpdateFiles.Replace(sourceDirectory, ExecutablePath));
    }

    private async Task WaitForExitAsync()
    {
        Process process;
        try
        {
            process = Process.GetProcessById(ProcessId);
        }
        catch (ArgumentException)
        {
            return;
        }

        using (process)
        using (var timeout = new CancellationTokenSource(ExitTimeout))
        {
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException(Strings.Update_StillRunning);
            }
        }
    }
}
