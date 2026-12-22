namespace Cinelo.Core.Sounds;

public static class SoundSynthesizer
{
    public const int SampleRate = 44100;
    public const int ChannelCount = 2;

    private static readonly (int Low, int High)[] ChoiceNotes = [(74, 81), (76, 81), (78, 86), (81, 86)];
    private static readonly (int Root, int[] Motif)[] Themes = [(38, [0, 7, 8, 7]), (36, [0, 3, 7, 5])];

    private static readonly (int[] Notes, int Melody) Home = ([0, 12, 19, 24, 27], 31);
    private static readonly (int[] Notes, int Melody) Sixth = ([-4, 8, 20, 24, 27], 32);
    private static readonly (int[] Notes, int Melody) Third = ([3, 15, 22, 27, 31], 34);
    private static readonly (int[] Notes, int Melody) Suspended = ([-5, 7, 19, 24, 26], 31);

    public static int GetVariantCount(SoundEffect effect) => effect switch
    {
        SoundEffect.Choice => ChoiceNotes.Length,
        >= SoundEffect.ShowdownChoice => Themes.Length,
        _ => 1,
    };

    public static float[] Create(SoundEffect effect, int variant = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(variant);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(variant, GetVariantCount(effect));

        return effect switch
        {
            SoundEffect.Choice => CreateChoice(variant),
            SoundEffect.Skip => CreateSkip(),
            SoundEffect.Exclusion => CreateExclusion(),
            SoundEffect.Undo => CreateUndo(),
            SoundEffect.ShowdownChoice => CreateShowdownChoice(variant),
            SoundEffect.ShowdownTop100 => CreateShowdown(0, variant),
            SoundEffect.ShowdownTop50 => CreateShowdown(1, variant),
            SoundEffect.ShowdownTop20 => CreateShowdown(2, variant),
            SoundEffect.ShowdownTop10 => CreateShowdown(3, variant),
            _ => throw new ArgumentOutOfRangeException(nameof(effect), effect, null),
        };
    }

    private static double Note(int number) => 440 * Math.Pow(2, (number - 69) / 12.0);

    private static float[] CreateChoice(int variant)
    {
        var (low, high) = ChoiceNotes[variant];
        var canvas = new SoundCanvas(1500);
        canvas.Piano(Note(low - 12), 0, 0.35, 0.8);
        canvas.Piano(Note(low), 0, 0.5, 0.7);
        canvas.Piano(Note(high), 95, 0.6, 0.8);
        canvas.Bell(Note(high + 12), 95, 0.12, 0.35, 0.2);
        return canvas.Finish(0.32, 0.4);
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

    private static float[] CreateShowdownChoice(int variant)
    {
        var root = Themes[variant].Root;
        var canvas = new SoundCanvas(3000);
        var steps = new[] { 24, 28, 31, 36 };
        for (var index = 0; index < steps.Length; index++)
        {
            canvas.Piano(Note(root + steps[index]), index * 75, 0.35 + (0.08 * index), 1.2);
        }

        const int arrival = 300;
        canvas.Piano(Note(root), arrival, 0.6, 1.8);
        canvas.Ensemble(Instrument.Brass, [Note(root + 12), Note(root + 19), Note(root + 24), Note(root + 28)], arrival, 1500, 0.34, 70, 1000);
        canvas.Ensemble(Instrument.Strings, [Note(root + 12), Note(root + 24), Note(root + 31), Note(root + 40)], arrival, 1700, 0.42, 110, 1100);
        canvas.Ensemble(Instrument.Choir, [Note(root + 24), Note(root + 28), Note(root + 31)], arrival, 1700, 0.24, 140, 1100);
        canvas.Timpani(Note(root), arrival, 0.5);
        canvas.Cymbal(arrival, 1800, 0.12, false);
        return canvas.Finish(0.42, 0.45, true);
    }

    private static float[] CreateShowdown(int level, int variant)
    {
        var timing = new ShowdownTiming(level);
        var (root, motif) = Themes[variant];
        var canvas = new SoundCanvas(timing.Reveal + timing.TensionDuration + 1500);
        AddSuspense(canvas, timing, root, motif);
        AddImpact(canvas, timing, root);
        AddTension(canvas, timing, root, motif);
        return canvas.Finish(0.38 + (0.05 * level), 0.45, true);
    }

    private static void AddSuspense(SoundCanvas canvas, ShowdownTiming timing, int root, int[] motif)
    {
        const int step = 190;
        var level = timing.Level;
        var end = timing.Impact - 60 - (20 * level);
        var duration = end - ShowdownTiming.Start;

        canvas.Ensemble(Instrument.Strings, [Note(root), Note(root + 7), Note(root + 12)], ShowdownTiming.Start, duration, 0.26, 200, 60, 0.6);
        canvas.Ensemble(Instrument.Strings, [Note(root + 24), Note(root + 31), Note(root + 36)], ShowdownTiming.Start, duration, 0.2 + (0.03 * level), 200, 50, 1.7, 0.7, level >= 2 ? 1 : 0);
        if (level >= 2)
        {
            canvas.Ensemble(Instrument.Choir, [Note(root + 12), Note(root + 19)], ShowdownTiming.Start + (duration / 3), duration * 2 / 3, 0.2, 300, 60, 1.4);
        }

        var count = duration / step;
        for (var index = 0; index < count; index++)
        {
            var time = end - ((count - index) * step);
            var progress = (index + 1.0) / count;
            canvas.Piano(Note(root + 24 + motif[index % motif.Length]), time, 0.16 + (0.3 * progress), 0.5);
            if (index % 4 == 0)
            {
                canvas.Piano(Note(root), time, 0.25 + (0.3 * progress), 1.1);
            }

            if (index % 2 == 0)
            {
                canvas.Tick(time, 0.05 + (0.05 * progress), index % 4 == 0 ? -0.4 : 0.4);
            }
        }

        var roll = Math.Min(900, duration * 45 / 100);
        canvas.TimpaniRoll(Note(root), end - roll, roll, 0.22 + (0.03 * level));
        canvas.Cymbal(end - roll, roll, 0.09 + (0.02 * level), true);
    }

    private static void AddImpact(SoundCanvas canvas, ShowdownTiming timing, int root)
    {
        var level = timing.Level;
        var hold = timing.Exit - timing.Impact;
        var power = 0.7 + (0.1 * level);
        (int[] Notes, int Melody)[] chords = level switch
        {
            3 => [Home, Sixth, Third],
            2 => [Home, Sixth],
            _ => [Home],
        };

        var beat = hold / chords.Length;
        for (var index = 0; index < chords.Length; index++)
        {
            var isLast = index == chords.Length - 1;
            AddChord(canvas, root, chords[index], timing.Impact + (index * beat), beat + (isLast ? 500 : 180), index == 0 ? power : power * 0.8, level >= 1);
        }

        canvas.Boom(timing.Impact, 0.35);
        canvas.Cymbal(timing.Impact, 2200, 0.16 * power, false);
        if (level >= 1)
        {
            AddChord(canvas, root, Suspended, timing.Exit, 1700, power * 0.75, true);
        }
    }

    private static void AddChord(SoundCanvas canvas, int root, (int[] Notes, int Melody) chord, int start, int duration, double power, bool hasChoir)
    {
        var release = duration * 55 / 100;
        double[] notes = [.. chord.Notes.Select(note => Note(root + note))];
        canvas.Piano(notes[0], start, 0.7 * power, 2);
        canvas.Piano(notes[1], start, 0.6 * power, 1.8);
        canvas.Ensemble(Instrument.Brass, notes, start, duration, 0.42 * power, 60, release);
        canvas.Ensemble(Instrument.Strings, notes[1..], start, duration, 0.36 * power, 80, release);
        canvas.Ensemble(Instrument.Strings, [Note(root + chord.Melody), Note(root + chord.Melody + 12)], start, duration, 0.34 * power, 70, release, players: 7);
        if (hasChoir)
        {
            canvas.Ensemble(Instrument.Choir, notes[2..], start, duration, 0.3 * power, 110, release);
        }

        canvas.Timpani(Note(root + (chord.Notes[0] < 0 ? chord.Notes[0] + 12 : chord.Notes[0])), start, 0.65 * power);
    }

    private static void AddTension(SoundCanvas canvas, ShowdownTiming timing, int root, int[] motif)
    {
        const int step = 850;
        var start = timing.Reveal + 700;
        var duration = timing.TensionDuration;
        canvas.Ensemble(Instrument.Strings, [Note(root + 12), Note(root + 19)], start, duration, 0.1, 1500, duration / 2, players: 4);
        canvas.Ensemble(Instrument.Strings, [Note(root + 36)], start, duration, 0.035, 1800, duration / 2, tremolo: 0.6);
        for (var index = 0; index * step < duration - 500; index++)
        {
            var fading = 1 - (0.75 * index * step / duration);
            canvas.Piano(Note(root + 36 + motif[index % motif.Length]), start + (index * step), 0.2 * fading, 1.4);
            if (index % 2 == 0)
            {
                canvas.Heartbeat(start + (index * step), 0.2 * fading);
            }
        }
    }
}
