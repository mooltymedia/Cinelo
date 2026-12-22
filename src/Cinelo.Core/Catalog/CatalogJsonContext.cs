using System.Text.Json.Serialization;

namespace Cinelo.Core.Catalog;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(List<CatalogMovie>))]
internal sealed partial class CatalogJsonContext : JsonSerializerContext;
