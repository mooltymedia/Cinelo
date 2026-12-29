using System.Reflection;
using System.Text.RegularExpressions;

namespace MooltyMovie.Core.Data.Migrations;

public sealed partial record DatabaseMigration(int Version, string Name, string Sql)
{
    public static IReadOnlyList<DatabaseMigration> LoadEmbedded()
    {
        var assembly = typeof(DatabaseMigration).Assembly;

        return
        [
            .. assembly.GetManifestResourceNames()
                .Select(resourceName => (ResourceName: resourceName, Match: ResourceNameRegex().Match(resourceName)))
                .Where(item => item.Match.Success)
                .Select(item => new DatabaseMigration(
                    int.Parse(item.Match.Groups["version"].Value, System.Globalization.CultureInfo.InvariantCulture),
                    item.Match.Groups["name"].Value,
                    ReadResource(assembly, item.ResourceName)))
                .OrderBy(migration => migration.Version),
        ];
    }

    private static string ReadResource(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' was not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [GeneratedRegex(@"\.(?<version>\d{4})_(?<name>[a-z0-9_]+)\.sql$")]
    private static partial Regex ResourceNameRegex();
}
