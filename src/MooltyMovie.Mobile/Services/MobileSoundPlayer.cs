using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using MooltyMovie.Core.Configuration;
using MooltyMovie.Core.Sounds;

namespace MooltyMovie.Services;

public sealed class MobileSoundPlayer : ISoundPlayer
{
    private const double QuietestChoice = 0.4;
    private const double ChoiceFading = 0.9;
#if WINDOWS
    private const float Gain = 1;
#else
    private const float Gain = 2;
#endif

    private static readonly TimeSpan _choiceStreakPause = TimeSpan.FromSeconds(20);

    private readonly MooltyMovieSettings _settings;
    private readonly ConcurrentDictionary<(SoundEffect Effect, int Variant), Lazy<byte[]>> _clips = new();
    private readonly ConcurrentDictionary<SoundVoice, SoundEffect> _playing = new();
    private int _stopVersion;
    private int _showdownVariant;
    private int _choiceCount;
    private int _choiceStreak;
    private long _lastChoiceAt;

    public MobileSoundPlayer(MooltyMovieSettings settings)
    {
        _settings = settings;
        Prepare();
    }

    public void Prepare()
    {
        if (!_settings.Sounds)
        {
            return;
        }

        _ = Task.Run(() =>
        {
            foreach (var effect in Enum.GetValues<SoundEffect>())
            {
                for (var variant = 0; variant < SoundSynthesizer.GetVariantCount(effect); variant++)
                {
                    GetClip(effect, variant);
                }
            }
        });
    }

    public void Play(SoundEffect effect)
    {
        if (!_settings.Sounds)
        {
            return;
        }

        if (IsShowdown(effect))
        {
            StopShowdown();
            _showdownVariant = Random.Shared.Next(SoundSynthesizer.GetVariantCount(effect));
        }

        var variant = effect >= SoundEffect.ShowdownChoice ? _showdownVariant : 0;
        var volume = 1.0;
        if (effect == SoundEffect.Choice)
        {
            variant = _choiceCount++ % SoundSynthesizer.GetVariantCount(effect);
            volume = GetChoiceVolume();
            FadeOut(playing => playing == SoundEffect.Choice);
        }

        var version = Volatile.Read(ref _stopVersion);
        _ = Task.Run(() => StartAsync(effect, variant, (float)volume, version));
    }

    public void StopShowdown()
    {
        Interlocked.Increment(ref _stopVersion);
        FadeOut(IsShowdown);
    }

    public void StopAll()
    {
        Interlocked.Increment(ref _stopVersion);
        FadeOut(_ => true);
    }

    private static bool IsShowdown(SoundEffect effect) => effect >= SoundEffect.ShowdownTop100;

    private void FadeOut(Func<SoundEffect, bool> matches)
    {
        foreach (var voice in _playing.Where(playing => matches(playing.Value)).Select(playing => playing.Key))
        {
            voice.FadeOut();
        }
    }

    private double GetChoiceVolume()
    {
        var isChained = _lastChoiceAt != 0 && Stopwatch.GetElapsedTime(_lastChoiceAt) < _choiceStreakPause;
        _choiceStreak = isChained ? _choiceStreak + 1 : 0;
        _lastChoiceAt = Stopwatch.GetTimestamp();
        return Math.Max(QuietestChoice, Math.Pow(ChoiceFading, _choiceStreak));
    }

    private byte[] GetClip(SoundEffect effect, int variant) =>
        _clips.GetOrAdd((effect, variant), key => new Lazy<byte[]>(() => ToWave(SoundSynthesizer.Create(key.Effect, key.Variant)))).Value;

    private async Task StartAsync(SoundEffect effect, int variant, float volume, int version)
    {
        try
        {
            var wave = GetClip(effect, variant);
            if (IsShowdown(effect) && version != Volatile.Read(ref _stopVersion))
            {
                return;
            }

            using var voice = new SoundVoice(wave, volume);
            _playing[voice] = effect;
            try
            {
                if (!IsShowdown(effect) || version == Volatile.Read(ref _stopVersion))
                {
                    await voice.PlayAsync();
                }
            }
            finally
            {
                _playing.TryRemove(voice, out _);
            }
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
        }
    }

    private static byte[] ToWave(float[] samples)
    {
        const int frameSize = SoundSynthesizer.ChannelCount * sizeof(short);
        var dataSize = samples.Length * sizeof(short);
        var wave = new byte[SoundVoice.HeaderSize + dataSize];
        var span = wave.AsSpan();
        "RIFF"u8.CopyTo(span);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], wave.Length - 8);
        "WAVEfmt "u8.CopyTo(span[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(span[20..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(span[22..], SoundSynthesizer.ChannelCount);
        BinaryPrimitives.WriteInt32LittleEndian(span[24..], SoundSynthesizer.SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(span[28..], SoundSynthesizer.SampleRate * frameSize);
        BinaryPrimitives.WriteInt16LittleEndian(span[32..], frameSize);
        BinaryPrimitives.WriteInt16LittleEndian(span[34..], 8 * sizeof(short));
        "data"u8.CopyTo(span[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[40..], dataSize);
        for (var index = 0; index < samples.Length; index++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(
                span[(SoundVoice.HeaderSize + (index * sizeof(short)))..],
                (short)(Math.Clamp(samples[index] * Gain, -1, 1) * short.MaxValue));
        }

        return wave;
    }
}
