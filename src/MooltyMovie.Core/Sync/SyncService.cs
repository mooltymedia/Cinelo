using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MooltyMovie.Core.Sync;

public sealed class SyncService(ISyncStore store, ISyncServer? server, string backupsDirectory, TimeProvider timeProvider) : IDisposable
{
    public const int LongPollSeconds = 25;

    private const int PushBatchSize = 200;
    private const int AnswerAttempts = 8;
    private const int AnswerWaitSeconds = 15;
    private const int EraseAttempts = 3;

    private static readonly TimeSpan PushInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan IdleInterval = TimeSpan.FromSeconds(1);

    private readonly SemaphoreSlim _pushGate = new(1, 1);
    private volatile SyncState _state = new(string.Empty);
    private SyncFailure? _pushFailure;
    private SyncFailure? _pullFailure;
    private int _generation;

    public event EventHandler? StatusChanged;

    public event EventHandler<RemoteChangesEventArgs>? RemoteChangesApplied;

    internal TimeSpan RetryInterval { get; init; } = TimeSpan.FromSeconds(10);

    public bool IsAvailable => server is not null;

    public bool IsLinked => _state.IsLinked;

    public DateTimeOffset? LastSyncedAt => _state.LastSyncedAt;

    public SyncStatus Status => !IsLinked
        ? SyncStatus.NotLinked
        : _pushFailure == SyncFailure.Full
            ? SyncStatus.Full
            : _pushFailure is null && _pullFailure is null ? SyncStatus.UpToDate : SyncStatus.Waiting;

    public async Task InitializeAsync(string deviceLocation, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _generation);
        await store.IdentifyDeviceAsync(deviceLocation, cancellationToken);
        _pushFailure = null;
        _pullFailure = null;
        await ReloadAsync(cancellationToken);
    }

    public async Task<Invitation> InviteAsync(CancellationToken cancellationToken = default)
    {
        var remote = RequireServer();
        var state = _state;
        var isNewGroup = !state.IsLinked;
        var groupId = state.GroupId ?? SyncCrypto.NewId();
        var groupKey = state.GroupKey ?? SyncCrypto.NewKey();
        var accessToken = SyncCrypto.AccessToken(groupKey);

        if (isNewGroup)
        {
            await remote.CreateGroupAsync(groupId, SyncCrypto.AccessHash(accessToken), cancellationToken);
        }

        var code = InviteCode.Generate();
        var exchange = new InviteExchange();
        try
        {
            var lifetime = await remote.CreateInviteAsync(groupId, accessToken, InviteCode.Hash(code), exchange.PublicKey, cancellationToken);
            return new Invitation(code, exchange, timeProvider.GetUtcNow() + lifetime, groupId, groupKey, isNewGroup);
        }
        catch
        {
            exchange.Dispose();
            if (isNewGroup)
            {
                await TryDeleteGroupAsync(groupId, accessToken);
            }

            throw;
        }
    }

    public async Task<bool> WaitForGuestAsync(Invitation invitation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(invitation);

        var remote = RequireServer();
        var accessToken = SyncCrypto.AccessToken(invitation.GroupKey);
        var codeHash = InviteCode.Hash(invitation.Code);

        while (timeProvider.GetUtcNow() < invitation.ExpiresAt)
        {
            byte[]? guestKey;
            try
            {
                guestKey = await remote.WaitForGuestAsync(invitation.GroupId, accessToken, codeHash, LongPollSeconds, cancellationToken);
            }
            catch (SyncServerException exception) when (exception.Failure == SyncFailure.NotFound)
            {
                return false;
            }

            if (guestKey is null)
            {
                continue;
            }

            if (invitation.Exchange.DeriveKey(guestKey, invitation.Code) is not { } key)
            {
                return false;
            }

            await WelcomeAsync(remote, invitation, key, codeHash, cancellationToken);
            return true;
        }

        return false;
    }

    public async Task AbandonAsync(Invitation invitation)
    {
        ArgumentNullException.ThrowIfNull(invitation);

        if (invitation.IsNewGroup)
        {
            invitation.IsNewGroup = false;
            await TryDeleteGroupAsync(invitation.GroupId, SyncCrypto.AccessToken(invitation.GroupKey));
        }
    }

    public async Task<JoinResult> RequestJoinAsync(string? input, CancellationToken cancellationToken = default)
    {
        var remote = RequireServer();
        if (InviteCode.Normalize(input) is not { } code)
        {
            return new JoinResult(JoinOutcome.UnknownCode);
        }

        try
        {
            using var exchange = new InviteExchange();
            var codeHash = InviteCode.Hash(code);

            if (await remote.JoinInviteAsync(codeHash, exchange.PublicKey, cancellationToken) is not { } hostKey)
            {
                return new JoinResult(JoinOutcome.UnknownCode);
            }

            if (exchange.DeriveKey(hostKey, code) is not { } key)
            {
                return new JoinResult(JoinOutcome.Failed);
            }

            byte[]? payload = null;
            for (var attempt = 0; attempt < AnswerAttempts && payload is null; attempt++)
            {
                payload = await remote.WaitForAnswerAsync(codeHash, AnswerWaitSeconds, cancellationToken);
            }

            if (payload is null)
            {
                return new JoinResult(JoinOutcome.NoAnswer);
            }

            if (ReadAnswer(SyncCrypto.Decrypt(key, payload, Encoding.UTF8.GetBytes(codeHash))) is not { } answer)
            {
                return new JoinResult(JoinOutcome.UnknownCode);
            }

            var records = new List<SyncRecord>();
            var reader = SyncCrypto.NewId();
            var page = new SyncPage([], 0, true);
            while (page.HasMore)
            {
                page = await remote.PullAsync(answer.GroupId, SyncCrypto.AccessToken(answer.GroupKey), reader, page.Cursor, 0, cancellationToken);
                records.AddRange(Decode(page, answer.GroupId, answer.GroupKey));
            }

            var localProfiles = await store.ReadLocalProfilesAsync(cancellationToken);
            return new JoinResult(JoinOutcome.Ready, new GroupJoin(answer.GroupId, answer.GroupKey, records, page.Cursor, localProfiles));
        }
        catch (SyncServerException exception)
        {
            return new JoinResult(exception.Failure switch
            {
                SyncFailure.Offline or SyncFailure.Busy => JoinOutcome.Offline,
                SyncFailure.NotFound => JoinOutcome.UnknownCode,
                _ => JoinOutcome.Failed,
            });
        }
    }

    public async Task JoinAsync(GroupJoin group, IReadOnlyDictionary<long, string> sharedProfileIds, CancellationToken cancellationToken = default)
    {
        await store.BackUpAsync(backupsDirectory, cancellationToken);
        Interlocked.Increment(ref _generation);
        await store.JoinAsync(group, sharedProfileIds, cancellationToken);
        _pushFailure = null;
        _pullFailure = null;
        await ReloadAsync(cancellationToken);

        var profiles = await store.ReadLocalProfilesAsync(cancellationToken);
        RemoteChangesApplied?.Invoke(this, new RemoteChangesEventArgs([.. profiles.Select(profile => profile.Id)]));
    }

    public async Task LeaveAsync(CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _generation);
        await store.LeaveAsync(cancellationToken);
        _pushFailure = null;
        _pullFailure = null;
        await ReloadAsync(cancellationToken);
    }

    public async Task EraseAsync(CancellationToken cancellationToken = default)
    {
        var remote = RequireServer();
        var state = _state;
        if (!state.IsLinked)
        {
            return;
        }

        await _pushGate.WaitAsync(cancellationToken);
        try
        {
            await EraseGroupAsync(remote, state, cancellationToken);
        }
        finally
        {
            _pushGate.Release();
        }

        await LeaveAsync(cancellationToken);
    }

    public async Task<bool> PushAsync(CancellationToken cancellationToken = default)
    {
        if (server is null || !IsLinked)
        {
            return false;
        }

        await _pushGate.WaitAsync(cancellationToken);
        try
        {
            var state = _state;
            if (!state.IsLinked)
            {
                return false;
            }

            var dataKey = SyncCrypto.DataKey(state.GroupKey);
            var associatedData = Encoding.UTF8.GetBytes(state.GroupId!);
            var hasPushed = false;

            while (true)
            {
                var generation = Volatile.Read(ref _generation);
                var batch = await store.ReadOutboxAsync(PushBatchSize, cancellationToken);
                if (batch.LastSeq == 0 || generation != Volatile.Read(ref _generation) || _state.GroupId != state.GroupId)
                {
                    return hasPushed;
                }

                foreach (var records in batch.Records.Chunk(PushBatchSize))
                {
                    await server.PushAsync(
                        state.GroupId!,
                        Token(state),
                        state.DeviceId,
                        [.. records.Select(record => SyncCrypto.Encrypt(dataKey, record.ToJson(), associatedData))],
                        cancellationToken);
                }

                if (generation != Volatile.Read(ref _generation))
                {
                    return hasPushed;
                }

                await store.AcknowledgeAsync(batch.LastSeq, cancellationToken);
                hasPushed = true;
            }
        }
        finally
        {
            _pushGate.Release();
        }
    }

    public async Task<IReadOnlyList<long>> PullAsync(int waitSeconds = 0, CancellationToken cancellationToken = default)
    {
        var state = _state;
        if (server is null || !state.IsLinked)
        {
            return [];
        }

        var generation = Volatile.Read(ref _generation);
        var page = await server.PullAsync(state.GroupId!, Token(state), state.DeviceId, state.Cursor, waitSeconds, cancellationToken);
        if (generation != Volatile.Read(ref _generation))
        {
            return [];
        }

        var changedProfileIds = await store.ApplyAsync(state.GroupId!, Decode(page, state.GroupId!, state.GroupKey!), page.Cursor, cancellationToken);
        await ReloadAsync(cancellationToken);

        if (changedProfileIds.Count > 0)
        {
            RemoteChangesApplied?.Invoke(this, new RemoteChangesEventArgs(changedProfileIds));
        }

        if (_state is { Cursor: > 0, CursorProof: null } current && current.GroupId == state.GroupId)
        {
            await SaveProofAsync(current, await ReadProofAsync(server, current, cancellationToken), cancellationToken);
        }

        return changedProfileIds;
    }

    public async Task<bool> RepairAsync(CancellationToken cancellationToken = default)
    {
        var state = _state;
        if (server is null || !state.IsLinked)
        {
            return false;
        }

        var isMissing = false;
        try
        {
            var proof = await ReadProofAsync(server, state, cancellationToken);
            if (state.Cursor == 0)
            {
                return false;
            }

            if (proof is not null && (state.CursorProof is null || proof.AsSpan().SequenceEqual(state.CursorProof)))
            {
                await SaveProofAsync(state, state.CursorProof is null ? proof : null, cancellationToken);
                return false;
            }
        }
        catch (SyncServerException exception) when (exception.Failure == SyncFailure.Refused)
        {
            isMissing = true;
        }

        if (isMissing && !await RecreateGroupAsync(server, state, cancellationToken))
        {
            await LeaveAsync(cancellationToken);
            return false;
        }

        return await RestartAsync(state.GroupId!, cancellationToken);
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.WhenAll(RunPushesAsync(cancellationToken), RunPullsAsync(cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    public void Dispose() => _pushGate.Dispose();

    private static string Token(SyncState state) => SyncCrypto.AccessToken(state.GroupKey);

    private static List<SyncRecord> Decode(SyncPage page, string groupId, byte[] groupKey)
    {
        var dataKey = SyncCrypto.DataKey(groupKey);
        var associatedData = Encoding.UTF8.GetBytes(groupId);

        return [.. page.Payloads
            .Select(payload => SyncCrypto.Decrypt(dataKey, payload, associatedData))
            .OfType<byte[]>()
            .Select(json => SyncRecord.FromJson(json))
            .OfType<SyncRecord>()];
    }

    private static (string GroupId, byte[] GroupKey)? ReadAnswer(byte[]? json)
    {
        try
        {
            return json is not null
                && JsonSerializer.Deserialize(json, SyncAnswerJsonContext.Default.InviteAnswer) is { GroupId.Length: > 0, Key.Length: SyncCrypto.KeySize } answer
                    ? (answer.GroupId, answer.Key)
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task<byte[]?> ReadProofAsync(ISyncServer remote, SyncState state, CancellationToken cancellationToken)
    {
        var page = await remote.PullAsync(state.GroupId!, Token(state), SyncCrypto.NewId(), Math.Max(0, state.Cursor - 1), 0, cancellationToken);
        return page.Payloads.Count == 0 ? null : SHA256.HashData(page.Payloads[0]);
    }

    private static async Task<bool> RecreateGroupAsync(ISyncServer remote, SyncState state, CancellationToken cancellationToken)
    {
        try
        {
            await remote.CreateGroupAsync(state.GroupId!, SyncCrypto.AccessHash(Token(state)), cancellationToken);
            return true;
        }
        catch (SyncServerException exception) when (exception.Failure == SyncFailure.Conflict)
        {
            try
            {
                await ReadProofAsync(remote, state, cancellationToken);
                return true;
            }
            catch (SyncServerException refusal) when (refusal.Failure == SyncFailure.Refused)
            {
                return false;
            }
        }
    }

    private static async Task EraseGroupAsync(ISyncServer remote, SyncState state, CancellationToken cancellationToken)
    {
        var isTaken = false;

        for (var attempt = 0; attempt < EraseAttempts; attempt++)
        {
            try
            {
                await remote.DeleteGroupAsync(state.GroupId!, Token(state), cancellationToken);
            }
            catch (SyncServerException exception) when (exception.Failure == SyncFailure.Refused)
            {
                if (isTaken)
                {
                    return;
                }
            }

            try
            {
                var closedAccess = SyncCrypto.AccessHash(SyncCrypto.AccessToken(SyncCrypto.NewKey()));
                await remote.CreateGroupAsync(state.GroupId!, closedAccess, cancellationToken);
                return;
            }
            catch (SyncServerException exception) when (exception.Failure == SyncFailure.Conflict)
            {
                isTaken = true;
            }
        }

        throw new SyncServerException(SyncFailure.Conflict, "The group could not be erased.");
    }

    private async Task WelcomeAsync(ISyncServer remote, Invitation invitation, byte[] key, string codeHash, CancellationToken cancellationToken)
    {
        var isNewGroup = invitation.IsNewGroup;
        if (isNewGroup)
        {
            await store.BackUpAsync(backupsDirectory, cancellationToken);
            Interlocked.Increment(ref _generation);
            await store.StartAsync(invitation.GroupId, invitation.GroupKey, cancellationToken);
            invitation.IsNewGroup = false;
            await ReloadAsync(cancellationToken);
        }

        try
        {
            await PushAsync(cancellationToken);

            var answer = JsonSerializer.SerializeToUtf8Bytes(
                new InviteAnswer(invitation.GroupId, invitation.GroupKey), SyncAnswerJsonContext.Default.InviteAnswer);
            await remote.AnswerInviteAsync(
                invitation.GroupId,
                SyncCrypto.AccessToken(invitation.GroupKey),
                codeHash,
                SyncCrypto.Encrypt(key, answer, Encoding.UTF8.GetBytes(codeHash)),
                cancellationToken);
        }
        catch when (isNewGroup)
        {
            await LeaveAsync(CancellationToken.None);
            invitation.IsNewGroup = true;
            throw;
        }
    }

    private async Task TryDeleteGroupAsync(string groupId, string accessToken)
    {
        try
        {
            await RequireServer().DeleteGroupAsync(groupId, accessToken, CancellationToken.None);
        }
        catch (SyncServerException)
        {
        }
    }

    private async Task SaveProofAsync(SyncState state, byte[]? proof, CancellationToken cancellationToken)
    {
        if (proof is null)
        {
            return;
        }

        await store.SaveCursorProofAsync(state.GroupId!, state.Cursor, proof, cancellationToken);
        await ReloadAsync(cancellationToken);
    }

    private async Task<bool> RestartAsync(string groupId, CancellationToken cancellationToken)
    {
        await _pushGate.WaitAsync(cancellationToken);
        try
        {
            Interlocked.Increment(ref _generation);
            var isRestarted = await store.RestartAsync(groupId, cancellationToken);
            await ReloadAsync(cancellationToken);
            return isRestarted;
        }
        finally
        {
            _pushGate.Release();
        }
    }

    private async Task RunPushesAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var failure = await TryAsync(() => PushAsync(cancellationToken), cancellationToken);
            Report(() => _pushFailure = failure);
            await Task.Delay(failure is null ? PushInterval : RetryInterval, timeProvider, cancellationToken);
        }
    }

    private async Task RunPullsAsync(CancellationToken cancellationToken)
    {
        var needsCheck = true;

        while (true)
        {
            if (server is null || !IsLinked)
            {
                needsCheck = true;
                await Task.Delay(IdleInterval, timeProvider, cancellationToken);
                continue;
            }

            var failure = await TryAsync(
                async () =>
                {
                    if (needsCheck)
                    {
                        await RepairAsync(cancellationToken);
                        Report(() => _pullFailure = null);
                    }

                    await PullAsync(LongPollSeconds, cancellationToken);
                },
                cancellationToken);
            needsCheck = failure is not null;
            Report(() => _pullFailure = failure);

            if (failure is not null)
            {
                await Task.Delay(RetryInterval, timeProvider, cancellationToken);
            }
        }
    }

    private static async Task<SyncFailure?> TryAsync(Func<Task> action, CancellationToken cancellationToken)
    {
        try
        {
            await action();
            return null;
        }
        catch (SyncServerException exception)
        {
            return exception.Failure;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return SyncFailure.Unexpected;
        }
    }

    private ISyncServer RequireServer() => server ?? throw new InvalidOperationException("No sync server is configured.");

    private async Task ReloadAsync(CancellationToken cancellationToken)
    {
        _state = await store.GetStateAsync(cancellationToken);
        StatusChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Report(Action change)
    {
        var previous = Status;
        change();
        if (Status != previous)
        {
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}

internal sealed record InviteAnswer(string GroupId, byte[] Key);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(InviteAnswer))]
internal sealed partial class SyncAnswerJsonContext : JsonSerializerContext;
