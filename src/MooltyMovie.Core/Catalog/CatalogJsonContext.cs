using System.Text.Json.Serialization;

namespace MooltyMovie.Core.Catalog;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(List<CatalogMovie>))]
internal sealed partial class CatalogJsonContext : JsonSerializerContext;
