namespace Cinelo.Core.Sounds;

public static class SoundSynthesizer
{
    public const int SampleRate = 44100;
    public const int ChannelCount = 2;

    private static readonly double[] BFlatMajor = [116.54, 233.08, 293.66, 349.23, 466.16];
    private static readonly double[] CMajor = [130.81, 261.63, 329.63, 392.00, 523.25];
    private static readonly double[] DMajor = [146.83, 293.66, 369.99, 440.00, 587.33];
    private static readonly double[] Sparkles = [1174.66, 1479.98, 1760.00, 2349.32, 2959.96];

    public static float[] Create(SoundEffect effect) => effect switch
    {
        SoundEffect.Choice => CreateChoice(),
        SoundEffect.Skip => CreateSkip(),
        SoundEffect.Exclusion => CreateExclusion(),
        SoundEffect.Undo => CreateUndo(),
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

    private static float[] CreateShowdown(int level)
    {
        var timing = new ShowdownTiming(level);
        var canvas = new SoundCanvas(timing.Reveal + 1700 + (300 * level));
        var gain = 0.1 + (0.02 * level);
        var brightness = 0.35 + (0.12 * level);
        var hold = timing.Exit - timing.Impact;

        canvas.Whoosh(ShowdownTiming.Start, timing.Impact - ShowdownTiming.Start + 80, 350, timing.HasCurtain ? 1600 : 2600, 0.35);

        switch (level)
        {
            case 0:
                canvas.Chord(DMajor, timing.Impact - 40, hold + 1300, gain, brightness, 120);
                break;
            case 1:
                canvas.Chord(CMajor, timing.Impact - 40, hold + 250, gain, brightness, 90);
                break;
            case 2:
                canvas.Chord(CMajor, timing.Impact - 40, hold + 250, gain, brightness);
                canvas.Drum(timing.Impact, 0.35);
                break;
            default:
                canvas.Chord(BFlatMajor, timing.Impact - 40, (hold / 2) + 200, gain, brightness);
                canvas.Chord(CMajor, timing.Impact + (hold / 2) - 40, (hold / 2) + 250, gain * 1.1, brightness);
                canvas.Drum(timing.Impact, 0.4);
                canvas.Drum(timing.Impact + (hold / 2), 0.4);
                break;
        }

        if (level >= 1)
        {
            canvas.Chord(DMajor, timing.Exit - 20, 1500 + (300 * level), gain * 1.25, brightness, 60);
            canvas.Whoosh(timing.Exit, 620, 1500, 500, timing.HasCurtain ? 0.4 : 0.2);
            for (var index = 0; index < 2 + (2 * level); index++)
            {
                canvas.Shutter(timing.Impact + 160 + (index * (hold - 260) / (2 + (2 * level))), 0.05, index % 2 == 0 ? -0.6 : 0.6);
            }
        }

        if (level >= 2)
        {
            canvas.Drum(timing.Exit, 0.45);
        }

        for (var index = 0; index < 2 + level; index++)
        {
            canvas.Bell(Sparkles[index], timing.Reveal + (index * 80), 0.16, 0.45, -0.5 + (index * 0.25));
        }

        return canvas.Finish(0.34 + (0.07 * level), 0.7);
    }
}
