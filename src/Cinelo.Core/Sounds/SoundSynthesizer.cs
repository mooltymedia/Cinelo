namespace Cinelo.Core.Sounds;

public static class SoundSynthesizer
{
    public const int SampleRate = 44100;
    public const int ChannelCount = 2;

    private static readonly double[] DMinor = [73.42, 146.83, 220.00, 293.66, 349.23];
    private static readonly double[] BFlatMajor = [58.27, 116.54, 233.08, 293.66, 349.23];
    private static readonly double[] ASuspended = [55.00, 110.00, 220.00, 293.66, 329.63];
    private static readonly double[] DMajor = [73.42, 146.83, 220.00, 293.66, 369.99, 440.00];

    public static float[] Create(SoundEffect effect) => effect switch
    {
        SoundEffect.Choice => CreateChoice(),
        SoundEffect.Skip => CreateSkip(),
        SoundEffect.Exclusion => CreateExclusion(),
        SoundEffect.Undo => CreateUndo(),
        SoundEffect.ShowdownChoice => CreateShowdownChoice(),
        SoundEffect.ShowdownTop100 => CreateShowdown(0),
        SoundEffect.ShowdownTop50 => CreateShowdown(1),
        SoundEffect.ShowdownTop20 => CreateShowdown(2),
        SoundEffect.ShowdownTop10 => CreateShowdown(3),
        _ => throw new ArgumentOutOfRangeException(nameof(effect), effect, null),
    };

    private static float[] CreateChoice()
    {
        var canvas = new SoundCanvas(1100);
        canvas.Bell(587.33, 0, 0.7, 0.22, -0.2);
        canvas.Bell(880.00, 75, 0.8, 0.28, 0.1);
        canvas.Bell(1174.66, 150, 0.7, 0.35, 0.25);
        canvas.Whoosh(0, 380, 900, 4200, 0.12);
        return canvas.Finish(0.3, 0.5);
    }

    private static float[] CreateSkip()
    {
        var canvas = new SoundCanvas(480);
        canvas.Whoosh(0, 320, 2600, 700, 0.6, -0.4, 0.4);
        return canvas.Finish(0.14, 0.25);
    }

    private static float[] CreateExclusion()
    {
        var canvas = new SoundCanvas(800);
        canvas.Whoosh(0, 340, 1800, 350, 0.5);
        canvas.Bell(440.00, 0, 0.5, 0.12);
        canvas.Bell(293.66, 110, 0.6, 0.16);
        return canvas.Finish(0.22, 0.3);
    }

    private static float[] CreateUndo()
    {
        var canvas = new SoundCanvas(700);
        canvas.Whoosh(0, 260, 600, 2200, 0.3, 0.4, -0.4);
        canvas.Bell(880.00, 0, 0.5, 0.12);
        canvas.Bell(587.33, 90, 0.5, 0.16);
        return canvas.Finish(0.2, 0.3);
    }

    private static float[] CreateShowdownChoice()
    {
        var canvas = new SoundCanvas(2900);
        canvas.Ensemble(Instrument.Brass, [220.00, 293.66], 0, 130, 0.5, 20, 60);
        canvas.Ensemble(Instrument.Brass, [220.00, 293.66], 140, 130, 0.6, 20, 60);
        canvas.Ensemble(Instrument.Brass, DMajor, 290, 1500, 0.55, 35, 900);
        canvas.Ensemble(Instrument.Strings, [146.83, 293.66, 440.00, 587.33], 290, 1700, 0.4, 60, 1000);
        canvas.Ensemble(Instrument.Choir, [293.66, 369.99, 440.00], 290, 1700, 0.35, 90, 1000);
        canvas.Timpani(73.42, 0, 0.35, 0.3);
        canvas.Timpani(73.42, 140, 0.4, 0.3);
        canvas.Timpani(73.42, 290, 1.1);
        canvas.Cymbal(290, 1900, 0.3, false);
        return canvas.Finish(0.46, 0.8, true);
    }

    private static float[] CreateShowdown(int level)
    {
        var timing = new ShowdownTiming(level);
        var canvas = new SoundCanvas(timing.Reveal + timing.TensionDuration + 900);
        AddSuspense(canvas, timing);
        AddImpact(canvas, timing);
        AddTension(canvas, timing);
        return canvas.Finish(0.4 + (0.06 * level), 0.75, true);
    }

    private static void AddSuspense(SoundCanvas canvas, ShowdownTiming timing)
    {
        var level = timing.Level;
        var end = timing.Impact - (level >= 2 ? 110 : 40);
        var duration = end - ShowdownTiming.Start;
        var gain = 0.34 + (0.05 * level);

        canvas.Ensemble(Instrument.Strings, [73.42, 110.00], ShowdownTiming.Start, duration, gain * 0.9, 250, 60, 0.7);
        canvas.Ensemble(Instrument.Strings, [293.66, 311.13, 440.00], ShowdownTiming.Start, duration, gain, 200, 50, 1.5, 0.75, level switch { 3 => 12, 2 => 7, _ => 3 });
        if (level >= 2)
        {
            canvas.Ensemble(Instrument.Choir, [146.83, 220.00, 233.08], ShowdownTiming.Start + (duration / 3), duration * 2 / 3, gain * 0.6, 300, 50, 1.6);
        }

        double beat = ShowdownTiming.Start + 40;
        var gap = level == 0 ? 520.0 : 760.0;
        while (beat < end - 260)
        {
            canvas.Heartbeat((int)beat, 0.75);
            beat += gap;
            gap = Math.Max(400, gap * 0.86);
        }

        var roll = Math.Min(1300, duration * 6 / 10);
        canvas.TimpaniRoll(73.42, end - roll, roll, 0.36 + (0.05 * level));
        canvas.Cymbal(end - roll, roll, 0.2 + (0.04 * level), true);
    }

    private static void AddImpact(SoundCanvas canvas, ShowdownTiming timing)
    {
        var level = timing.Level;
        var hold = timing.Exit - timing.Impact;
        var power = 0.75 + (0.13 * level);
        var hits = level switch
        {
            0 => [(timing.Impact, hold + 700, DMinor)],
            3 => [(timing.Impact, (hold / 2) + 150, DMinor), (timing.Impact + (hold / 2), (hold / 2) + 150, BFlatMajor), (timing.Exit, 2000, ASuspended)],
            _ => new[] { (timing.Impact, hold + 150, DMinor), (timing.Exit, 1700, ASuspended) },
        };

        foreach (var (start, duration, notes) in hits)
        {
            canvas.Ensemble(Instrument.Brass, notes, start, duration, 0.6 * power, 45, duration * 55 / 100);
            canvas.Ensemble(Instrument.Strings, [.. notes.Skip(1).Select(note => note * 2)], start, duration, 0.4 * power, 70, duration * 55 / 100);
            if (level >= 1)
            {
                canvas.Ensemble(Instrument.Choir, [.. notes.Skip(2)], start, duration, 0.45 * power, 90, duration * 55 / 100);
            }

            canvas.Timpani(notes[0] < 60 ? notes[0] * 2 : notes[0], start, 1.2 * power);
            canvas.Cymbal(start, 2200, 0.32 * power, false);
        }

        if (level >= 1)
        {
            canvas.Whoosh(timing.Exit, 700, 1500, 450, timing.HasCurtain ? 0.3 : 0.12);
        }
    }

    private static void AddTension(SoundCanvas canvas, ShowdownTiming timing)
    {
        var start = timing.Reveal + 300;
        var duration = timing.TensionDuration;
        var gain = 0.13 + (0.015 * timing.Level);
        canvas.Ensemble(Instrument.Strings, [73.42, 146.83], start, duration, gain, 1200, duration / 2, players: 3);
        canvas.Ensemble(Instrument.Strings, [440.00, 466.16], start, duration, gain * 0.55, 1500, duration / 2, tremolo: 0.8, players: 4);
        for (var beat = 700; beat < duration - 600; beat += 1050)
        {
            canvas.Heartbeat(start + beat, 0.42 * Math.Min(1, 2.0 * (duration - beat) / duration));
        }
    }
}
