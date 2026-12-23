using Cinelo.Core.Movies;

namespace Cinelo.Core.Ranking;

public static class RankingBuilder
{
    public static IReadOnlyList<RankingEntry> Build(IEnumerable<Movie> movies)
    {
        ArgumentNullException.ThrowIfNull(movies);

        var present = movies.Where(movie => movie.IsPresent).ToList();

        var ranked = present
            .Where(movie => !movie.IsExcluded && movie.DuelCount > 0)
            .OrderByDescending(movie => movie.EloRating)
            .ThenByDescending(movie => movie.DuelCount)
            .ThenBy(movie => movie.DisplayTitle, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var unranked = present
            .Where(movie => !movie.IsExcluded && movie.DuelCount == 0)
            .OrderBy(movie => movie.DisplayTitle, StringComparer.CurrentCultureIgnoreCase);

        var excluded = present
            .Where(movie => movie.IsExcluded)
            .OrderBy(movie => movie.DisplayTitle, StringComparer.CurrentCultureIgnoreCase);

        var entries = new List<RankingEntry>(present.Count);
        for (var index = 0; index < ranked.Count; index++)
        {
            var rank = index > 0 && ranked[index].EloRating == ranked[index - 1].EloRating
                ? entries[index - 1].Rank
                : index + 1;

            entries.Add(new RankingEntry(rank, ranked[index]));
        }

        entries.AddRange(unranked.Select(movie => new RankingEntry(null, movie)));
        entries.AddRange(excluded.Select(movie => new RankingEntry(null, movie)));
        return entries;
    }
}
