using System.Text.Json;
using System.Text.Json.Serialization;
using MooltyMovie.Core.Movies;

namespace MooltyMovie.Core.Players;

public sealed record PlayerScore(string Id, double Elo, int Duels);

public sealed record PlayersMovie(string Id, double Score, int Players);

public sealed record PlayerRank(int Rank, int Players);

public sealed record PlayersRanking(IReadOnlyList<PlayersMovie> Movies)
{
    public static PlayersRanking Empty { get; } = new([]);

    public static PlayersRanking? FromJson(ReadOnlySpan<byte> json)
    {
        try
        {
            var ranking = JsonSerializer.Deserialize(json, PlayersJsonContext.Default.PlayersRanking);
            return ranking?.Movies is null || ranking.Movies.Any(movie => string.IsNullOrEmpty(movie?.Id)) ? null : ranking;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public IReadOnlyDictionary<long, PlayerRank> RankAmong(IEnumerable<Movie> movies)
    {
        ArgumentNullException.ThrowIfNull(movies);

        var ids = movies.Where(movie => movie.IsSelected).ToDictionary(movie => movie.CatalogId, movie => movie.Id, StringComparer.Ordinal);
        var ranked = Movies.Where(movie => ids.ContainsKey(movie.Id)).DistinctBy(movie => movie.Id).OrderByDescending(movie => movie.Score).ToList();
        var ranks = new Dictionary<long, PlayerRank>(ranked.Count);
        var rank = 0;

        for (var index = 0; index < ranked.Count; index++)
        {
            if (index == 0 || ranked[index].Score != ranked[index - 1].Score)
            {
                rank = index + 1;
            }

            ranks.Add(ids[ranked[index].Id], new PlayerRank(rank, ranked[index].Players));
        }

        return ranks;
    }
}

internal sealed record PlayerScoresBody(long AcceptedAt, IReadOnlyList<PlayerScore> Movies);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(PlayersRanking))]
[JsonSerializable(typeof(PlayerScoresBody))]
internal sealed partial class PlayersJsonContext : JsonSerializerContext;
