using System.Collections.Concurrent;

namespace MooltyMovie.Core.Sounds;

internal enum Instrument
{
    Strings,
    Brass,
    Choir,
}

internal static class Orchestra
{
    public const int TableSize = 2048;

    private static readonly ConcurrentDictionary<(Instrument Instrument, int Harmonics, int Pitch, bool Bright), float[]> Tables = new();

    public static float[] GetTable(Instrument instrument, double frequency, bool bright)
    {
        var harmonics = Math.Clamp((int)(13000 / frequency), 1, 48);
        var pitch = (int)Math.Round(12 * Math.Log2(frequency / 440));
        return Tables.GetOrAdd((instrument, harmonics, pitch, bright), key => CreateTable(key.Instrument, key.Harmonics, frequency, key.Bright));
    }

    private static float[] CreateTable(Instrument instrument, int harmonics, double frequency, bool bright)
    {
        var table = new float[TableSize];
        double energy = 0;
        for (var harmonic = 1; harmonic <= harmonics; harmonic++)
        {
            var level = GetLevel(instrument, harmonic, harmonic * frequency, bright);
            energy += level * level;
            for (var index = 0; index < TableSize; index++)
            {
                table[index] += (float)(level * Math.Sin((2 * Math.PI * harmonic * index / TableSize) + (harmonic * harmonic * 0.7)));
            }
        }

        var scale = (float)(1 / Math.Sqrt(energy));
        for (var index = 0; index < TableSize; index++)
        {
            table[index] *= scale;
        }

        return table;
    }

    private static double GetLevel(Instrument instrument, int harmonic, double frequency, bool bright) => instrument switch
    {
        Instrument.Strings => Math.Pow(harmonic, bright ? -1.05 : -1.9) * (1 + (0.8 * Peak(frequency, 500, 250)) + (0.6 * Peak(frequency, 2800, 900))) * RollOff(frequency, 6500),
        Instrument.Brass => Math.Pow(harmonic, bright ? -0.6 : -1.8) * (0.7 + Peak(frequency, 1100, 800)) * RollOff(frequency, bright ? 3600 : 1500),
        _ => Math.Pow(harmonic, -0.7) * (0.05 + Peak(frequency, 720, 160) + (0.7 * Peak(frequency, 1150, 200)) + (bright ? 0.35 : 0.12) * Peak(frequency, 2700, 400)),
    };

    private static double Peak(double frequency, double center, double width) =>
        Math.Exp(-Math.Pow((frequency - center) / width, 2));

    private static double RollOff(double frequency, double cutoff) => 1 / (1 + Math.Pow(frequency / cutoff, 4));
}
