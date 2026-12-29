namespace MooltyMovie.Core.Sync;

public sealed class RemoteChangesEventArgs(IReadOnlyList<long> profileIds) : EventArgs
{
    public IReadOnlyList<long> ProfileIds { get; } = profileIds;
}
