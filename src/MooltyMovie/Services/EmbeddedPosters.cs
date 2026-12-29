using System.IO;
using System.Reflection;
using MooltyMovie.Core.Movies;
using MooltyMovie.Core.Profiles;

namespace MooltyMovie.Services;

public static class EmbeddedPosters
{
    private static readonly Assembly _assembly = typeof(EmbeddedPosters).Assembly;

    public static string? Find(Movie movie)
    {
        ArgumentNullException.ThrowIfNull(movie);

        var name = $"posters/{movie.CatalogId}.jpg";
        var frenchName = $"posters/fr/{movie.CatalogId}.jpg";
        return movie.Selection == MovieSelection.French && Exists(frenchName) ? frenchName : Exists(name) ? name : null;
    }

    public static Stream Open(string name) =>
        _assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException("The poster is not embedded.", name);

    private static bool Exists(string name) => _assembly.GetManifestResourceInfo(name) is not null;
}
