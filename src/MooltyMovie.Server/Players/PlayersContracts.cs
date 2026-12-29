using System.Text.Json.Serialization;

namespace MooltyMovie.Server.Players;

public sealed record PlayerMovie(string? Id, double Elo, int Duels);

public sealed record PlayerScoresRequest(long AcceptedAt, IReadOnlyList<PlayerMovie>? Movies);

public sealed record RankedMovie(string Id, double Score, int Players);

public sealed record PlayersRanking(DateTimeOffset ComputedAt, int Players, IReadOnlyList<RankedMovie> Movies);

[JsonSourceGenerationOptions(System.Text.Json.JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(PlayersRanking))]
[JsonSerializable(typeof(IReadOnlyList<PlayerMovie>))]
internal sealed partial class PlayersJsonContext : JsonSerializerContext;
