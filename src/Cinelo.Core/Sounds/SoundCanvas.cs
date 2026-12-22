namespace Cinelo.Core.Sounds;

internal sealed class SoundCanvas(int durationMilliseconds)
{
    private const int Rate = SoundSynthesizer.SampleRate;

    private readonly Random _random = new(20261222);
    private readonly float[] _left = new float[(int)((long)durationMilliseconds * Rate / 1000)];
    private readonly float[] _right = new float[(int)((long)durationMilliseconds * Rate / 1000)];

    public void Bell(double frequency, int start, double gain, double decay = 0.5, double pan = 0)
    {
        var partials = new[] { (1.0, 1.0, 1.0), (2.0, 0.35, 0.6), (3.01, 0.16, 0.4), (4.2, 0.07, 0.25) };
        foreach (var (ratio, level, fading) in partials)
        {
            var step = 2 * Math.PI * frequency * ratio / Rate;
            var partialDecay = decay * fading;
            Render(start, (int)(partialDecay * 6000), pan, (index, time) =>
                Math.Sin(step * index) * Math.Min(1, time / 0.004) * Math.Exp(-time / partialDecay) * gain * level);
        }
    }

    public void Chord(double[] frequencies, int start, int duration, double gain, double brightness, int attack = 70)
    {
        const int harmonics = 8;
        var release = duration * 0.45 / 1000;
        var length = duration / 1000.0;
        for (var note = 0; note < frequencies.Length; note++)
        {
            foreach (var (detune, pan) in new[] { (0.9975, -0.55), (1.0, 0.0), (1.0025, 0.55) })
            {
                var frequency = frequencies[note] * detune;
                var phase = _random.NextDouble() * Math.PI * 2;
                for (var harmonic = 1; harmonic <= harmonics && frequency * harmonic < 9000; harmonic++)
                {
                    var step = 2 * Math.PI * frequency * harmonic / Rate;
                    var level = gain / Math.Pow(harmonic, 2.1 - brightness);
                    var opening = 0.05 * harmonic;
                    var offset = phase * harmonic;
                    Render(start, duration, pan, (index, time) =>
                        Math.Sin((step * index) + offset + (0.02 * harmonic * Math.Sin(2 * Math.PI * 5 * time)))
                        * level
                        * Smooth(time / ((attack / 1000.0) + opening))
                        * Smooth((length - time) / release));
                }
            }
        }
    }

    public void Drum(int start, double gain)
    {
        Render(start, 900, 0, (_, time) =>
            Math.Sin(2 * Math.PI * ((98 * time) + (1.1 * (1 - Math.Exp(-time * 28))))) * Math.Min(1, time / 0.006) * Math.Exp(-time / 0.2) * gain);
    }

    public void Whoosh(int start, int duration, double fromFrequency, double toFrequency, double gain, double fromPan = 0, double toPan = 0)
    {
        double low = 0;
        double band = 0;
        var first = ToSample(start);
        var count = ToSample(duration);
        for (var index = 0; index < count && first + index < _left.Length; index++)
        {
            var progress = (double)index / count;
            var frequency = fromFrequency * Math.Pow(toFrequency / fromFrequency, progress);
            var tuning = 2 * Math.Sin(Math.PI * frequency / Rate);
            low += tuning * band;
            var high = ((_random.NextDouble() * 2) - 1) - low - (0.9 * band);
            band += tuning * high;
            var envelope = Math.Pow(Math.Sin(Math.PI * progress), 2);
            Mix(first + index, band * envelope * gain, fromPan + ((toPan - fromPan) * progress));
        }
    }

    public void Shutter(int start, double gain, double pan)
    {
        foreach (var offset in new[] { 0, 55 })
        {
            double previous = 0;
            Render(start + offset, 40, pan, (_, time) =>
            {
                var noise = (_random.NextDouble() * 2) - 1;
                var sharp = noise - previous;
                previous = noise;
                return sharp * Math.Exp(-time / 0.007) * gain;
            });
        }
    }

    public float[] Finish(double peak, double reverb)
    {
        AddReverb(_left, reverb, 0);
        AddReverb(_right, reverb, 23);

        var highest = 0.0;
        for (var index = 0; index < _left.Length; index++)
        {
            highest = Math.Max(highest, Math.Max(Math.Abs(_left[index]), Math.Abs(_right[index])));
        }

        var scale = highest > 0 ? peak / highest : 0;
        var fade = Math.Min(_left.Length, Rate / 5);
        var samples = new float[_left.Length * 2];
        for (var index = 0; index < _left.Length; index++)
        {
            var level = (float)(scale * Math.Min(1, (double)(_left.Length - 1 - index) / fade));
            samples[index * 2] = _left[index] * level;
            samples[(index * 2) + 1] = _right[index] * level;
        }

        return samples;
    }

    private static void AddReverb(float[] channel, double amount, int spread)
    {
        if (amount <= 0)
        {
            return;
        }

        var wet = new double[channel.Length];
        foreach (var delay in new[] { 1557, 1617, 1491, 1422, 1277, 1356 })
        {
            var buffer = new double[delay + spread];
            var position = 0;
            double filtered = 0;
            for (var index = 0; index < channel.Length; index++)
            {
                var output = buffer[position];
                filtered = (output * 0.65) + (filtered * 0.35);
                buffer[position] = channel[index] + (filtered * 0.83);
                position = (position + 1) % buffer.Length;
                wet[index] += output / 6;
            }
        }

        foreach (var delay in new[] { 556, 225 })
        {
            var buffer = new double[delay + spread];
            var position = 0;
            for (var index = 0; index < channel.Length; index++)
            {
                var delayed = buffer[position];
                var input = wet[index];
                buffer[position] = input + (delayed * 0.5);
                wet[index] = delayed - (input * 0.5);
                position = (position + 1) % buffer.Length;
            }
        }

        for (var index = 0; index < channel.Length; index++)
        {
            channel[index] += (float)(wet[index] * amount);
        }
    }

    private static double Smooth(double value)
    {
        var limited = Math.Clamp(value, 0, 1);
        return limited * limited * (3 - (2 * limited));
    }

    private static int ToSample(int milliseconds) => (int)((long)milliseconds * Rate / 1000);

    private void Render(int start, int duration, double pan, Func<int, double, double> wave)
    {
        var first = ToSample(start);
        var count = Math.Min(ToSample(duration), _left.Length - first);
        for (var index = 0; index < count; index++)
        {
            Mix(first + index, wave(index, (double)index / Rate), pan);
        }
    }

    private void Mix(int index, double value, double pan)
    {
        _left[index] += (float)(value * Math.Sqrt((1 - pan) / 2));
        _right[index] += (float)(value * Math.Sqrt((1 + pan) / 2));
    }
}
