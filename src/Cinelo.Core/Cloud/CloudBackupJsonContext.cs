using System.Text.Json.Serialization;

namespace Cinelo.Core.Cloud;

[JsonSerializable(typeof(CloudBackupInfo))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
internal sealed partial class CloudBackupJsonContext : JsonSerializerContext;
