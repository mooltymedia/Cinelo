using Cinelo.Core.Sounds;

namespace Cinelo.Tests.Sounds;

public sealed class SoundSynthesizerTests
{
    public static TheoryData<SoundEffect> Effects => [.. Enum.GetValues<SoundEffect>()];

    [Theory]
    [MemberData(nameof(Effects))]
    public void Create_ReturnsAnAudibleClipThatNeverClipsAndEndsInSilence(SoundEffect effect)
    {
        var samples = SoundSynthesizer.Create(effect);

        Assert.Equal(0, samples.Length % SoundSynthesizer.ChannelCount);
        Assert.All(samples, sample => Assert.True(float.IsFinite(sample)));
        Assert.InRange(samples.Max(Math.Abs), 0.1f, 0.6f);
        Assert.InRange(Math.Abs(samples[^1]), 0f, 0.001f);
    }

    [Fact]
    public void ShowdownTiming_GetsLongerWithTheLevel()
    {
        var timings = Enumerable.Range(0, 4).Select(level => new ShowdownTiming(level)).ToList();

        Assert.All(timings, timing => Assert.True(ShowdownTiming.Start < timing.Impact && timing.Impact < timing.Exit && timing.Exit < timing.Reveal));
        Assert.Equal(timings.Select(timing => timing.Reveal).Order(), timings.Select(timing => timing.Reveal));
        Assert.Equal([false, false, true, true], timings.Select(timing => timing.HasCurtain));
    }
}
