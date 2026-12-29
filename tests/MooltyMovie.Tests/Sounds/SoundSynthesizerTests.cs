using MooltyMovie.Core.Sounds;

namespace MooltyMovie.Tests.Sounds;

public sealed class SoundSynthesizerTests
{
    public static TheoryData<SoundEffect, int> Effects
    {
        get
        {
            var data = new TheoryData<SoundEffect, int>();
            foreach (var effect in Enum.GetValues<SoundEffect>())
            {
                for (var variant = 0; variant < SoundSynthesizer.GetVariantCount(effect); variant++)
                {
                    data.Add(effect, variant);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Effects))]
    public void Create_ReturnsAnAudibleClipThatNeverClipsAndEndsInSilence(SoundEffect effect, int variant)
    {
        var samples = SoundSynthesizer.Create(effect, variant);

        Assert.Equal(0, samples.Length % SoundSynthesizer.ChannelCount);
        Assert.True(samples.All(float.IsFinite));
        Assert.InRange(samples.Max(Math.Abs), 0.1f, 0.6f);
        Assert.InRange(Math.Abs(samples[^1]), 0f, 0.001f);
    }

    [Fact]
    public void ShowdownTiming_GetsLongerWithTheLevel()
    {
        var timings = Enumerable.Range(0, 4).Select(level => new ShowdownTiming(level)).ToList();

        Assert.All(timings, timing => Assert.True(ShowdownTiming.Start < timing.Impact && timing.Impact < timing.Exit && timing.Exit < timing.Reveal));
        Assert.Equal(timings.Select(timing => timing.Reveal).Order(), timings.Select(timing => timing.Reveal));
    }

    [Fact]
    public void Create_GivesEachChoiceVariantItsOwnSound()
    {
        var clips = Enumerable.Range(0, SoundSynthesizer.GetVariantCount(SoundEffect.Choice))
            .Select(variant => SoundSynthesizer.Create(SoundEffect.Choice, variant))
            .ToList();

        Assert.True(clips.Count > 1);
        Assert.All(clips.Skip(1), clip => Assert.False(clip.AsSpan().SequenceEqual(clips[0])));
    }
}
