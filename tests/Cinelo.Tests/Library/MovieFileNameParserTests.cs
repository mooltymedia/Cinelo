using Cinelo.Core.Library;

namespace Cinelo.Tests.Library;

public sealed class MovieFileNameParserTests
{
    [Theory]
    [InlineData("Jurassic Park (1993) [BDRip][tmdbid=329].mkv", "Jurassic Park", 1993, 329)]
    [InlineData("Les Misérables (2012) [BDRip][tmdbid=82695].mkv", "Les Misérables", 2012, 82695)]
    [InlineData("Pirates des Caraïbes - La Malédiction du Black Pearl (2003) [BDRip][tmdbid=22].mkv", "Pirates des Caraïbes - La Malédiction du Black Pearl", 2003, 22)]
    [InlineData("Sonic 3, le film (2024) [BDRip][tmdbid=939243].mkv", "Sonic 3, le film", 2024, 939243)]
    [InlineData("L'Auberge Espagnole (2002) [tmdbid=1555].avi", "L'Auberge Espagnole", 2002, 1555)]
    [InlineData("Jurassic World - Le Monde d’après (2022) [BDRip][tmdbid=507086].mp4", "Jurassic World - Le Monde d’après", 2022, 507086)]
    [InlineData("La Pat' Patrouille Valiente - Tracker dans la Jungle des Ombres [tmdbid=1543542].mkv", "La Pat' Patrouille Valiente - Tracker dans la Jungle des Ombres", null, 1543542)]
    [InlineData("L'avare (1999) [DVDRip].mkv", "L'avare", 1999, null)]
    [InlineData("Les 3 Petits Cochons.mp4", "Les 3 Petits Cochons", null, null)]
    [InlineData("Blade Runner 2049 (2017) [tmdbid=335984].mkv", "Blade Runner 2049", 2017, 335984)]
    [InlineData("1917 (2019) [tmdbid=530915].mkv", "1917", 2019, 530915)]
    [InlineData("2001 l'odyssée de l'espace.mkv", "2001 l'odyssée de l'espace", null, null)]
    [InlineData("Film  avec   espaces (1990).MKV", "Film avec espaces", 1990, null)]
    public void TryParse_ReadsTitleYearAndTmdbId(string fileName, string title, int? releaseYear, int? tmdbId)
    {
        Assert.True(MovieFileNameParser.TryParse(fileName, out var movieFile));
        Assert.Equal(new MovieFile(fileName, title, releaseYear, tmdbId), movieFile);
    }

    [Theory]
    [InlineData("Jurassic Park (1993) [BDRip][tmdbid=329]-trailer.mp4")]
    [InlineData("Moi, moche et méchant (2010) [BDRip][tmdbid=20352]-trailer2.mp4")]
    [InlineData("Valérian et la cité des mille planètes (2017) [BDRip][tmdbid=339964]-trailer-final.mp4")]
    [InlineData("Premier Contact (2016) [tmdbid=329865]-trailer-international.mp4")]
    [InlineData("Film (2020) [tmdbid=1]-trailer-teaser.mp4")]
    [InlineData("Film (2020) [tmdbid=1]-trailer-chapters.mp4")]
    [InlineData("Film (2020) [tmdbid=1]-sample.mkv")]
    [InlineData("Film (2020) [tmdbid=1]-featurette.mkv")]
    [InlineData("L'avare (1999) [DVDRip]-poster.jpg")]
    [InlineData("Thumbs.db")]
    [InlineData("movie.nfo")]
    [InlineData(".mkv")]
    public void TryParse_IgnoresExtrasAndOtherFiles(string fileName)
    {
        Assert.False(MovieFileNameParser.TryParse(fileName, out _));
    }
}
