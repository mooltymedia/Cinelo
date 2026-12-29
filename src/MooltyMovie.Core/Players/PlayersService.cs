using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using MooltyMovie.Core.Movies;

namespace MooltyMovie.Core.Players;

public sealed class PlayersService(PlayersStore store, IPlayersServer? server, TimeProvider timeProvider) : IDisposable
{
    public const int MinimumDuels = 30;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan ReadInterval = TimeSpan.FromHours(6);
    private static readonly TimeSpan SendInterval = TimeSpan.FromDays(1);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private volatile CancellationTokenSource? _refreshing;
    private volatile PlayersRanking _ranking = PlayersRanking.Empty;

    public bool IsAvailable => server is not null;

    public bool IsShared { get; private set; }

    public bool NeedsAnswer { get; private set; }

    private long Now => timeProvider.GetUtcNow().ToUnixTimeSeconds();

    public IReadOnlyDictionary<long, PlayerRank> RankAmong(IEnumerable<Movie> movies) => _ranking.RankAmong(movies);

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            return;
        }

        var state = await store.ReadStateAsync(cancellationToken);
        Follow(state);
        _ranking = state.Ranking is { } ranking ? PlayersRanking.FromJson(ranking) ?? PlayersRanking.Empty : PlayersRanking.Empty;
    }

    public async Task AnswerAsync(bool isShared, CancellationToken cancellationToken = default)
    {
        if (!IsAvailable || (!NeedsAnswer && IsShared == isShared))
        {
            return;
        }

        await store.SaveAnswerAsync(isShared, Now, cancellationToken);
        IsShared = isShared;
        NeedsAnswer = false;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        if (!IsAvailable)
        {
            return;
        }

        try
        {
            while (true)
            {
                await RefreshAsync(cancellationToken);
                await Task.Delay(CheckInterval, timeProvider, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (server is null)
        {
            return;
        }

        await _lock.WaitAsync(cancellationToken);
        using var refreshing = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _refreshing = refreshing;
        try
        {
            await TryAsync(() => ReadRankingAsync(server, refreshing.Token));
            await TryAsync(() => SendAsync(server, refreshing.Token));
        }
        finally
        {
            _refreshing = null;
            _lock.Release();
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    public async Task ReplaceDatabaseAsync(Func<Task> replace)
    {
        ArgumentNullException.ThrowIfNull(replace);

        StopRefreshing();
        await _lock.WaitAsync();
        try
        {
            var state = await store.ReadStateAsync();
            var sent = await store.ReadSentAsync();
            await replace();
            await store.KeepAsync(state, sent);
            await InitializeAsync();
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Dispose() => _lock.Dispose();

    private void StopRefreshing()
    {
        try
        {
            _refreshing?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private static async Task TryAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            Trace.TraceWarning(exception.Message);
        }
    }

    private static bool IsDue(long last, long now, TimeSpan interval) => last > now || now - last >= (long)interval.TotalSeconds;

    private static string Hash(IReadOnlyList<PlayerScore> scores) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new PlayerScoresBody(0, scores), PlayersJsonContext.Default.PlayerScoresBody)));

    private async Task ReadRankingAsync(IPlayersServer remote, CancellationToken cancellationToken)
    {
        var state = await store.ReadStateAsync(cancellationToken);
        if (!IsDue(state.RankingReadAt, Now, ReadInterval))
        {
            return;
        }

        if (await remote.ReadRankingAsync(state.Ranking is null ? null : state.RankingTag, cancellationToken) is not { } download)
        {
            await store.MarkRankingReadAsync(Now, cancellationToken);
            return;
        }

        if (PlayersRanking.FromJson(download.Content) is { } ranking)
        {
            await store.SaveRankingAsync(download.Content, download.Tag, Now, cancellationToken);
            _ranking = ranking;
        }
    }

    private async Task SendAsync(IPlayersServer remote, CancellationToken cancellationToken)
    {
        var state = await store.ReadStateAsync(cancellationToken);
        var sent = (await store.ReadSentAsync(cancellationToken)).ToDictionary(scores => scores.PlayerId, StringComparer.Ordinal);

        if (state.IsShared != true)
        {
            foreach (var scores in sent.Values)
            {
                if (await remote.WithdrawAsync(scores.Player, state.AnsweredAt, cancellationToken) == PlayersSendResult.Done)
                {
                    await store.DeleteSentAsync(scores.PlayerId, cancellationToken);
                }
            }

            return;
        }

        foreach (var (syncId, profileId) in await store.ReadProfilesAsync(cancellationToken))
        {
            var player = PlayerIdentity.ForProfile(syncId);
            sent.Remove(player.Id, out var last);
            if (last is not null && !IsDue(last.SentAt, Now, SendInterval))
            {
                continue;
            }

            var scores = await store.ReadScoresAsync(profileId, cancellationToken);
            var hash = Hash(scores);
            if (last is null ? scores.Sum(score => score.Duels) / 2 < MinimumDuels : last.ContentHash == hash)
            {
                continue;
            }

            switch (await remote.SaveAsync(player, state.AnsweredAt, scores, cancellationToken))
            {
                case PlayersSendResult.Done:
                    await store.SaveSentAsync(player, hash, Now, cancellationToken);
                    break;
                case PlayersSendResult.Withdrawn:
                    await store.FollowWithdrawalAsync(state.AnsweredAt, cancellationToken);
                    Follow(await store.ReadStateAsync(cancellationToken));
                    return;
            }
        }

        foreach (var orphan in sent.Values)
        {
            if (await remote.SaveAsync(orphan.Player, state.AnsweredAt, [], cancellationToken) != PlayersSendResult.Failed)
            {
                await store.DeleteSentAsync(orphan.PlayerId, cancellationToken);
            }
        }
    }

    private void Follow(PlayersState state)
    {
        IsShared = state.IsShared == true;
        NeedsAnswer = state.IsShared is null;
    }
}
