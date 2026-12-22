namespace Cinelo.Services;

public sealed record MoviePoster(string? FilePath, CatalogArtwork? Artwork);

public sealed record CatalogArtwork(string CatalogId, string Title, int? ReleaseYear, string? Director, string? Themes);
