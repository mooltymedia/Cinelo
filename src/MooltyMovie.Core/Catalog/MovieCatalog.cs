using System.Text.Json;

namespace MooltyMovie.Core.Catalog;

public static class MovieCatalog
{
    private const string ResourceName = "MooltyMovie.Core.Catalog.catalog.json";

    public static IReadOnlyList<CatalogMovie> LoadEmbedded()
    {
        using var stream = typeof(MovieCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' was not found.");

        return JsonSerializer.Deserialize(stream, CatalogJsonContext.Default.ListCatalogMovie)
            ?? throw new InvalidOperationException("The embedded movie catalog is empty.");
    }
}
