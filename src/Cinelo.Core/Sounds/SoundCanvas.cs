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

    public void Ensemble(
        Instrument instrument,
        double[] frequencies,
        int start,
        int duration,
        double gain,
        int attack = 60,
        int release = 400,
        double crescendo = 0,
        double tremolo = 0,
        double glide = 0,
        int players = 5)
    {
        var first = ToSample(start);
        var length = duration / 1000.0;
        var total = Math.Min(ToSample(duration), _left.Length - first);
        foreach (var frequency in frequencies)
        {
            var dark = Orchestra.GetTable(instrument, frequency, false);
            var bright = Orchestra.GetTable(instrument, frequency, true);
            for (var player = 0; player < players; player++)
            {
                var spread = players == 1 ? 0 : (2.0 * player / (players - 1)) - 1;
                var tuning = Math.Pow(2, ((spread * 9) + ((_random.NextDouble() - 0.5) * 5)) / 1200);
                var phase = _random.NextDouble() * Orchestra.TableSize;
                var vibratoRate = 4.6 + (_random.NextDouble() * 1.2);
                var vibratoOffset = _random.NextDouble() * 6;
                var tremoloRate = 11.5 + (_random.NextDouble() * 3.5);
                var tremoloOffset = _random.NextDouble() * 6;
                var late = _random.NextDouble() * 0.018;
                var leftLevel = (float)Math.Sqrt((1 - (spread * 0.8)) / 2);
                var rightLevel = (float)Math.Sqrt((1 + (spread * 0.8)) / 2);
                double step = 0;
                double level = 0;
                double target = 0;
                double color = 0;

                for (var index = 0; index < total; index++)
                {
                    if (index % 64 == 0)
                    {
                        var time = (double)index / Rate;
                        var progress = time / length;
                        var vibrato = 0.0035 * Smooth(time / 0.5) * Math.Sin((2 * Math.PI * vibratoRate * time) + vibratoOffset);
                        step = frequency * tuning * Math.Pow(2, glide * progress * progress / 12) * (1 + vibrato) * Orchestra.TableSize / Rate;
                        var envelope = Smooth((time - late) / (attack / 1000.0)) * Smooth((length - time) / (release / 1000.0));
                        if (crescendo > 0)
                        {
                            envelope *= Math.Pow(progress, crescendo);
                        }

                        color = crescendo > 0
                            ? progress
                            : Smooth(time / (attack / 700.0)) * (0.4 + (0.6 * Math.Exp(-time / 0.7)));
                        var shaking = 1 - (tremolo * (0.5 + (0.5 * Math.Sin((2 * Math.PI * tremoloRate * time) + tremoloOffset))));
                        target = envelope * shaking * gain / players;
                    }

                    level += (target - level) * 0.01;
                    var position = (int)phase;
                    var part = (float)(phase - position);
                    var next = (position + 1) & (Orchestra.TableSize - 1);
                    var low = dark[position] + ((dark[next] - dark[position]) * part);
                    var high = bright[position] + ((bright[next] - bright[position]) * part);
                    var value = (float)((low + ((high - low) * color)) * level);
                    _left[first + index] += value * leftLevel;
                    _right[first + index] += value * rightLevel;
                    phase += step;
                    if (phase >= Orchestra.TableSize)
                    {
                        phase -= Orchestra.TableSize;
                    }
                }
            }
        }
    }

    public void Timpani(double frequency, int start, double gain, double decay = 0.75)
    {
        foreach (var (ratio, level, fading) in new[] { (1.0, 1.0, 1.0), (1.5, 0.55, 0.7), (1.99, 0.4, 0.5), (2.44, 0.22, 0.35), (2.9, 0.14, 0.25) })
        {
            var modeDecay = decay * fading;
            Render(start, (int)(modeDecay * 5500), 0, (_, time) =>
                Math.Sin(2 * Math.PI * frequency * ratio * (time + (0.0022 * (1 - Math.Exp(-time * 40)))))
                * Math.Min(1, time / 0.003) * Math.Exp(-time / modeDecay) * gain * level);
        }

        double filtered = 0;
        Render(start, 90, 0, (_, time) =>
        {
            filtered += 0.12 * ((_random.NextDouble() * 2) - 1 - filtered);
            return filtered * Math.Exp(-time / 0.018) * gain * 1.6;
        });
    }

    public void TimpaniRoll(double frequency, int start, int duration, double gain)
    {
        const int gap = 66;
        for (var offset = 0; offset < duration; offset += gap)
        {
            var progress = (double)offset / duration;
            Timpani(frequency, start + offset + _random.Next(10), gain * (0.12 + (0.88 * progress * progress)) * (0.85 + (_random.NextDouble() * 0.3)), 0.28);
        }
    }

    public void Heartbeat(int start, double gain)
    {
        foreach (var (offset, level) in new[] { (0, 1.0), (190, 0.65) })
        {
            Render(start + offset, 420, 0, (_, time) =>
            {
                var turn = 2 * Math.PI * ((56 * time) + (0.9 * (1 - Math.Exp(-time * 30))));
                return (Math.Sin(turn) + (0.45 * Math.Sin(turn * 2)) + (0.18 * Math.Sin(turn * 3)))
                    * Math.Min(1, time / 0.008) * Math.Exp(-time / 0.085) * gain * level;
            });
        }
    }

    public void Cymbal(int start, int duration, double gain, bool isSwell)
    {
        foreach (var pan in new[] { -0.7, 0.7 })
        {
            double previous = 0;
            double smoothed = 0;
            Render(start, duration, pan, (_, time) =>
            {
                var noise = (_random.NextDouble() * 2) - 1;
                var sharp = noise - previous;
                previous = noise;
                smoothed += 0.55 * (sharp - smoothed);
                var progress = time * 1000 / duration;
                var envelope = isSwell
                    ? Math.Pow(progress, 3.2) * Smooth((1 - progress) / 0.04)
                    : Math.Min(1, time / 0.002) * ((0.6 * Math.Exp(-time / 0.12)) + (0.4 * Math.Exp(-time / (duration / 4500.0)))) * Smooth((1 - progress) / 0.3);
                return smoothed * envelope * gain;
            });
        }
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

    public void Piano(double frequency, int start, double gain, double decay = 1.6)
    {
        const double stiffness = 0.0004;
        var first = ToSample(start);
        var available = _left.Length - first;
        var pan = Math.Clamp(Math.Log2(frequency / 262) * 0.22, -0.5, 0.5);
        var leftLevel = Math.Sqrt((1 - pan) / 2);
        var rightLevel = Math.Sqrt((1 + pan) / 2);
        var brightness = 1.7 - Math.Min(0.7, gain);
        foreach (var detune in new[] { 0.99965, 1.00035 })
        {
            for (var partial = 1; partial <= 24; partial++)
            {
                var pitch = frequency * detune * partial * Math.Sqrt(1 + (stiffness * partial * partial));
                if (pitch > 11000)
                {
                    break;
                }

                var level = gain * 0.5 * Math.Pow(partial, -brightness) * (0.15 + Math.Abs(Math.Sin(Math.PI * partial / 7.5)));
                var fading = decay / (1 + (0.22 * partial));
                var count = Math.Min((int)(fading * 5 * Rate), available);
                var damping = Math.Exp(-1 / (fading * Rate));
                var (turnSine, turnCosine) = Math.SinCos(2 * Math.PI * pitch / Rate);
                turnSine *= damping;
                turnCosine *= damping;
                var (sine, cosine) = Math.SinCos(_random.NextDouble() * 0.6);
                for (var index = 0; index < count; index++)
                {
                    var value = index < 90 ? sine * level * index / 90 : sine * level;
                    _left[first + index] += (float)(value * leftLevel);
                    _right[first + index] += (float)(value * rightLevel);
                    var turned = (sine * turnCosine) + (cosine * turnSine);
                    cosine = (cosine * turnCosine) - (sine * turnSine);
                    sine = turned;
                }
            }
        }

        double hammer = 0;
        Render(start, 40, pan, (_, time) =>
        {
            hammer += 0.2 * ((_random.NextDouble() * 2) - 1 - hammer);
            return hammer * Math.Exp(-time / 0.007) * gain * 0.35;
        });
    }

    public void Boom(int start, double gain) =>
        Render(start, 1500, 0, (_, time) =>
            Math.Sin(2 * Math.PI * ((46 * time) + (1.1 * (1 - Math.Exp(-time * 18)))))
            * Math.Min(1, time / 0.004) * Math.Exp(-time / 0.32) * gain);

    public void Tick(int start, double gain, double pan) =>
        Render(start, 60, pan, (_, time) =>
            (Math.Sin(2 * Math.PI * 2150 * time) + (0.6 * Math.Sin(2 * Math.PI * 3420 * time)))
            * Math.Min(1, time / 0.0006) * Math.Exp(-time / 0.007) * gain);

    public float[] Finish(double peak, double reverb, bool isHall = false)
    {
        Reverb.Apply(_left, _right, reverb, isHall ? 2.6 : 1.1);

        var highest = 0.0;
        for (var index = 0; index < _left.Length; index++)
        {
            highest = Math.Max(highest, Math.Max(Math.Abs(_left[index]), Math.Abs(_right[index])));
        }

        var drive = highest > 0 ? (isHall ? 1.7 : 1) / highest : 0;
        var scale = isHall ? peak / Math.Tanh(1.7) : peak;
        var fade = Math.Min(_left.Length, Rate / 5);
        var samples = new float[_left.Length * 2];
        for (var index = 0; index < _left.Length; index++)
        {
            var level = scale * Math.Min(1, (double)(_left.Length - 1 - index) / fade);
            samples[index * 2] = (float)(Shape(_left[index] * drive, isHall) * level);
            samples[(index * 2) + 1] = (float)(Shape(_right[index] * drive, isHall) * level);
        }

        return samples;
    }

    private static double Shape(double value, bool isSoft) => isSoft ? Math.Tanh(value) : value;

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
        var leftLevel = Math.Sqrt((1 - pan) / 2);
        var rightLevel = Math.Sqrt((1 + pan) / 2);
        for (var index = 0; index < count; index++)
        {
            var value = wave(index, (double)index / Rate);
            _left[first + index] += (float)(value * leftLevel);
            _right[first + index] += (float)(value * rightLevel);
        }
    }

    private void Mix(int index, double value, double pan)
    {
        _left[index] += (float)(value * Math.Sqrt((1 - pan) / 2));
        _right[index] += (float)(value * Math.Sqrt((1 + pan) / 2));
    }
}
