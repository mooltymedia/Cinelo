using Cinelo.Core.Movies;

namespace Cinelo.Tests.Movies;

public sealed class ArthouseMoviesTests
{
    [Theory]
    [InlineData(1492, "1492 : Christophe Colomb", 1992, "Action, Aventure, Drame, Histoire", "Ridley Scott")]
    [InlineData(597, "Titanic", 1997, "Drame, Romance", "James Cameron")]
    [InlineData(19995, "Avatar", 2009, "Science-Fiction, Action, Aventure", "James Cameron")]
    [InlineData(539, "Psychose", 1960, "Horreur, Thriller, Mystère", "Alfred Hitchcock")]
    [InlineData(43194, "Ulysse", 1954, "Aventure, Fantastique", "Mario Camerini")]
    [InlineData(2011, "Persepolis", 2007, "Animation, Drame", "Marjane Satrapi, Vincent Paronnaud")]
    [InlineData(1084736, "Le Comte de Monte-Cristo", 2024, "Aventure, Action, Drame", "Matthieu Delaporte")]
    [InlineData(null, "L’avare", 1999, null, null)]
    [InlineData(1430, "Bowling for Columbine", 2002, "Documentaire, Drame", "Michael Moore")]
    public void Matches_AcceptsArthouseHistoricalLiteraryAndCultMovies(int? tmdbId, string title, int year, string? genres, string? director) =>
        Assert.True(ArthouseMovies.Matches(CreateMovie(tmdbId, title, year, genres, director)));

    [Theory]
    [InlineData(299534, "Avengers : Endgame", 2019, "Aventure, Science-Fiction, Action", "Joe Russo, Anthony Russo")]
    [InlineData(9799, "Fast and Furious", 2001, "Action, Crime, Thriller", "Rob Cohen")]
    [InlineData(1374, "Rocky IV", 1985, "Drame", "Sylvester Stallone")]
    [InlineData(10895, "Pinocchio", 1940, "Animation, Familial, Fantastique", "Hamilton Luske")]
    [InlineData(18239, "Twilight, chapitre 2 : Tentation", 2009, "Aventure, Fantastique, Drame, Romance", "Chris Weitz")]
    [InlineData(37652, "Didier", 1997, "Comédie", "Alain Chabat")]
    [InlineData(null, "Objectif Planète Terre", null, null, null)]
    public void Matches_RejectsMainstreamMovies(int? tmdbId, string title, int? year, string? genres, string? director) =>
        Assert.False(ArthouseMovies.Matches(CreateMovie(tmdbId, title, year, genres, director)));

    private static Movie CreateMovie(int? tmdbId, string title, int? year, string? genres, string? director) => new()
    {
        TmdbId = tmdbId,
        FileName = $"{title}.mkv",
        Title = title,
        ReleaseYear = year,
        Genres = genres,
        Director = director,
    };
}
