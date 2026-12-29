namespace MooltyMovie.Server;

public sealed record CreateGroupRequest(string? GroupId, string? AccessHash);

public sealed record PushRequest(string? DeviceId, IReadOnlyList<string>? Changes);

public sealed record PushResponse(long Cursor);

public sealed record ChangeResponse(long Seq, string Payload);

public sealed record PullResponse(IReadOnlyList<ChangeResponse> Changes, long Cursor, bool HasMore);

public sealed record CreateInviteRequest(string? CodeHash, string? PublicKey);

public sealed record InviteResponse(int ExpiresInSeconds);

public sealed record KeyMessage(string? PublicKey);

public sealed record PayloadMessage(string? Payload);
