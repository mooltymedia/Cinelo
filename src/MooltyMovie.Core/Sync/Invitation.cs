namespace MooltyMovie.Core.Sync;

public sealed class Invitation : IDisposable
{
    internal Invitation(string code, InviteExchange exchange, DateTimeOffset expiresAt, string groupId, byte[] groupKey, bool isNewGroup)
    {
        Code = code;
        Exchange = exchange;
        ExpiresAt = expiresAt;
        GroupId = groupId;
        GroupKey = groupKey;
        IsNewGroup = isNewGroup;
    }

    public string Code { get; }

    public string DisplayCode => InviteCode.Format(Code);

    public DateTimeOffset ExpiresAt { get; }

    internal InviteExchange Exchange { get; }

    internal string GroupId { get; }

    internal byte[] GroupKey { get; }

    internal bool IsNewGroup { get; set; }

    public void Dispose() => Exchange.Dispose();
}
