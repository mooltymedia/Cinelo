using System.IO;
using System.Reflection;
using Cinelo.Core.Localization;

namespace Cinelo.Services;

public static class EmbeddedPosters
{
    private static readonly Assembly _assembly = typeof(EmbeddedPosters).Assembly;

    public static string? Find(string? catalogId) =>
        catalogId is null
            ? null
            : new[] { $"posters/{TextFormat.Language.Code}/{catalogId}.jpg", $"posters/{catalogId}.jpg" }
                .FirstOrDefault(name => _assembly.GetManifestResourceInfo(name) is not null);

    public static Stream Open(string name) =>
        _assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException("The poster is not embedded.", name);
}
