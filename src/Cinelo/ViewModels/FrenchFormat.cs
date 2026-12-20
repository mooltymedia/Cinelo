using System.Globalization;

namespace Cinelo.ViewModels;

public static class FrenchFormat
{
    public static string Ordinal(int rank) => rank == 1 ? "1er" : string.Create(CultureInfo.InvariantCulture, $"{rank}e");

    public static string Count(int count, string singular, string plural) =>
        string.Create(CultureInfo.GetCultureInfo("fr-FR"), $"{count:N0} {(count > 1 ? plural : singular)}");

    public static string Places(int count) => count == 1 ? "1 place" : string.Create(CultureInfo.InvariantCulture, $"{count} places");

    public static string Record(int winCount, int lossCount) =>
        string.Create(CultureInfo.InvariantCulture, $"{winCount} V · {lossCount} D");

    public static string Change(double change)
    {
        var rounded = Math.Round(change);
        return rounded >= 0
            ? string.Create(CultureInfo.InvariantCulture, $"+{rounded:0}")
            : string.Create(CultureInfo.InvariantCulture, $"−{Math.Abs(rounded):0}");
    }
}
