using Dapper;
using MooltyMovie.Core.Data;

namespace MooltyMovie.Core.Players;

public sealed class PlayersState
{
    public bool? IsShared { get; init; }

    public long AnsweredAt { get; init; }

    public byte[]? Ranking { get; init; }

    public string? RankingTag { get; init; }

    public long RankingReadAt { get; init; }
}

public sealed class SentScores
{
    public string PlayerId { get; init; } = string.Empty;

    public string Secret { get; init; } = string.Empty;

    public string ContentHash { get; init; } = string.Empty;

    public long SentAt { get; init; }

    public PlayerIdentity Player => new(PlayerId, Secret);
}

public sealed class PlayersStore(ISqliteConnectionFactory connectionFactory)
{
    public async Task<PlayersState> ReadStateAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        return await connection.QuerySingleAsync<PlayersState>(new CommandDefinition(
            "SELECT is_shared, answered_at, ranking, ranking_tag, ranking_read_at FROM players_state;", cancellationToken: cancellationToken));
    }

    public Task SaveAnswerAsync(bool isShared, long answeredAt, CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            "UPDATE players_state SET is_shared = @IsShared, answered_at = MAX(@AnsweredAt, answered_at + 1);",
            new { IsShared = isShared, AnsweredAt = answeredAt },
            cancellationToken);

    public Task FollowWithdrawalAsync(long answeredAt, CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            "UPDATE players_state SET is_shared = 0 WHERE answered_at = @AnsweredAt;", new { AnsweredAt = answeredAt }, cancellationToken);

    public async Task KeepAsync(PlayersState state, IReadOnlyList<SentScores> sent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(sent);

        if (state.IsShared is { } isShared)
        {
            await ExecuteAsync(
                "UPDATE players_state SET is_shared = @IsShared, answered_at = @AnsweredAt WHERE answered_at < @AnsweredAt;",
                new { IsShared = isShared, state.AnsweredAt },
                cancellationToken);
        }

        if (state.Ranking is { } ranking)
        {
            await SaveRankingAsync(ranking, state.RankingTag, state.RankingReadAt, cancellationToken);
        }

        foreach (var scores in sent)
        {
            await SaveSentAsync(scores.Player, scores.ContentHash, scores.SentAt, cancellationToken);
        }
    }

    public Task SaveRankingAsync(byte[] ranking, string? tag, long readAt, CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            "UPDATE players_state SET ranking = @Ranking, ranking_tag = @Tag, ranking_read_at = @ReadAt;",
            new { Ranking = ranking, Tag = tag, ReadAt = readAt },
            cancellationToken);

    public Task MarkRankingReadAsync(long readAt, CancellationToken cancellationToken = default) =>
        ExecuteAsync("UPDATE players_state SET ranking_read_at = @ReadAt;", new { ReadAt = readAt }, cancellationToken);

    public async Task<IReadOnlyDictionary<string, long>> ReadProfilesAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var profiles = await connection.QueryAsync<(string SyncId, long Id)>(new CommandDefinition(
            "SELECT sync_id, id FROM profiles ORDER BY id;", cancellationToken: cancellationToken));
        return profiles.ToDictionary(profile => profile.SyncId, profile => profile.Id, StringComparer.Ordinal);
    }

    public async Task<IReadOnlyList<PlayerScore>> ReadScoresAsync(long profileId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var scores = await connection.QueryAsync<(string Id, double Elo, long Duels)>(new CommandDefinition(
            """
            SELECT m.catalog_id, ROUND(p.elo_rating, 1), p.duel_count
            FROM profile_movies p
            JOIN movies m ON m.id = p.movie_id
            WHERE p.profile_id = @ProfileId AND p.duel_count > 0 AND p.exclusion_reason IS NULL AND m.is_in_catalog = 1
            ORDER BY m.catalog_id;
            """,
            new { ProfileId = profileId },
            cancellationToken: cancellationToken));
        return [.. scores.Select(score => new PlayerScore(score.Id, score.Elo, (int)score.Duels))];
    }

    public async Task<IReadOnlyList<SentScores>> ReadSentAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        return [.. await connection.QueryAsync<SentScores>(new CommandDefinition(
            "SELECT player_id, secret, content_hash, sent_at FROM players_sent;", cancellationToken: cancellationToken))];
    }

    public Task SaveSentAsync(PlayerIdentity player, string contentHash, long sentAt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(player);

        return ExecuteAsync(
            """
            INSERT INTO players_sent (player_id, secret, content_hash, sent_at)
            VALUES (@Id, @Secret, @ContentHash, @SentAt)
            ON CONFLICT (player_id) DO UPDATE SET content_hash = excluded.content_hash, sent_at = excluded.sent_at;
            """,
            new { player.Id, player.Secret, ContentHash = contentHash, SentAt = sentAt },
            cancellationToken);
    }

    public Task DeleteSentAsync(string playerId, CancellationToken cancellationToken = default) =>
        ExecuteAsync("DELETE FROM players_sent WHERE player_id = @PlayerId;", new { PlayerId = playerId }, cancellationToken);

    private async Task ExecuteAsync(string sql, object parameters, CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));
    }
}
