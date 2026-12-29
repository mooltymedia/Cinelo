using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using MooltyMovie.Core.Configuration;
using MooltyMovie.Core.Sounds;
using NAudio.Wave;

namespace MooltyMovie.Services;

public sealed partial class SoundPlayer : ISoundPlayer, IDisposable
{
    private const int BufferMilliseconds = 40;
    private const int BufferCount = 3;
    private const double QuietestChoice = 0.4;
    private const double ChoiceFading = 0.9;

    private static readonly TimeSpan ChoiceStreakPause = TimeSpan.FromSeconds(20);

    private readonly MooltyMovieSettings _settings;
    private readonly ILogger<SoundPlayer> _logger;
    private readonly ConcurrentDictionary<(SoundEffect Effect, int Variant), Lazy<float[]>> _clips = new();
    private readonly ConcurrentDictionary<WaveOut, ClipSampleProvider> _playing = new();
    private int _showdownVersion;
    private int _showdownVariant;
    private int _choiceCount;
    private int _choiceStreak;
    private long _lastChoiceAt;
    private bool _disposed;

    public SoundPlayer(MooltyMovieSettings settings, ILogger<SoundPlayer> logger)
    {
        _settings = settings;
        _logger = logger;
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
            var clips = Enum.GetValues<SoundEffect>()
                .SelectMany(effect => Enumerable.Range(0, SoundSynthesizer.GetVariantCount(effect)).Select(variant => (Effect: effect, Variant: variant)));
            Parallel.ForEach(
                Partitioner.Create(clips, EnumerablePartitionerOptions.NoBuffering),
                new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 4, 1, 4) },
                clip => GetClip(clip.Effect, clip.Variant));
        });
    }

    public void Play(SoundEffect effect)
    {
        if (!_settings.Sounds || _disposed)
        {
            return;
        }

        var isShowdown = effect >= SoundEffect.ShowdownTop100;
        if (isShowdown)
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
            FadeOutChoices();
        }

        var version = Volatile.Read(ref _showdownVersion);
        _ = Task.Run(() => Start(effect, variant, (float)volume, isShowdown, version));
    }

    public void StopShowdown()
    {
        Interlocked.Increment(ref _showdownVersion);
        foreach (var clip in _playing.Values.Where(clip => clip.IsShowdown))
        {
            clip.FadeOut();
        }
    }

    public void StopAll()
    {
        Interlocked.Increment(ref _showdownVersion);
        foreach (var clip in _playing.Values)
        {
            clip.FadeOut();
        }
    }

    public void Dispose()
    {
        _disposed = true;
        foreach (var output in _playing.Keys)
        {
            if (_playing.TryRemove(output, out _))
            {
                output.Dispose();
            }
        }
    }

    private double GetChoiceVolume()
    {
        var isChained = _lastChoiceAt != 0 && Stopwatch.GetElapsedTime(_lastChoiceAt) < ChoiceStreakPause;
        _choiceStreak = isChained ? _choiceStreak + 1 : 0;
        _lastChoiceAt = Stopwatch.GetTimestamp();
        return Math.Max(QuietestChoice, Math.Pow(ChoiceFading, _choiceStreak));
    }

    private void FadeOutChoices()
    {
        foreach (var clip in _playing.Values.Where(clip => clip.IsChoice))
        {
            clip.FadeOut();
        }
    }

    private float[] GetClip(SoundEffect effect, int variant) =>
        _clips.GetOrAdd((effect, variant), key => new Lazy<float[]>(() => SoundSynthesizer.Create(key.Effect, key.Variant))).Value;

    private void Start(SoundEffect effect, int variant, float volume, bool isShowdown, int version)
    {
        WaveOut? output = null;
        try
        {
            var requested = Stopwatch.GetTimestamp();
            var samples = GetClip(effect, variant);
            var lateness = isShowdown ? Stopwatch.GetElapsedTime(requested) : TimeSpan.Zero;
            var clip = new ClipSampleProvider(samples, effect, volume, lateness);
            output = new WaveOut { BufferMilliseconds = BufferMilliseconds, NumberOfBuffers = BufferCount };
            output.Init(clip);
            output.PlaybackStopped += (sender, args) =>
            {
                if (sender is WaveOut stopped && _playing.TryRemove(stopped, out _))
                {
                    _ = Task.Run(stopped.Dispose);
                }
            };

            if (_disposed || (isShowdown && version != Volatile.Read(ref _showdownVersion)))
            {
                output.Dispose();
                return;
            }

            _playing[output] = clip;
            output.Play();
            if (isShowdown && version != Volatile.Read(ref _showdownVersion))
            {
                clip.FadeOut();
            }
        }
        catch (Exception exception)
        {
            LogPlaybackFailed(exception, effect);
            if (output is not null)
            {
                _playing.TryRemove(output, out _);
                output.Dispose();
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Lecture du son {Effect} impossible.")]
    private partial void LogPlaybackFailed(Exception exception, SoundEffect effect);

    private sealed class ClipSampleProvider(float[] samples, SoundEffect effect, float volume, TimeSpan lateness) : ISampleProvider
    {
        private const int FadeSampleCount = SoundSynthesizer.SampleRate * SoundSynthesizer.ChannelCount / 5;

        private int _position = Math.Min(samples.Length, (int)(lateness.TotalSeconds * SoundSynthesizer.SampleRate) * SoundSynthesizer.ChannelCount);
        private int _fadeRemaining = FadeSampleCount;
        private volatile bool _isFading;

        public bool IsShowdown { get; } = effect >= SoundEffect.ShowdownTop100;

        public bool IsChoice { get; } = effect == SoundEffect.Choice;

        public WaveFormat WaveFormat { get; } =
            WaveFormat.CreateIeeeFloatWaveFormat(SoundSynthesizer.SampleRate, SoundSynthesizer.ChannelCount);

        public void FadeOut() => _isFading = true;

        public int Read(Span<float> buffer)
        {
            var count = Math.Min(buffer.Length, samples.Length - _position);
            for (var index = 0; index < count; index++)
            {
                if (_isFading && --_fadeRemaining <= 0)
                {
                    _position = samples.Length;
                    return index;
                }

                buffer[index] = samples[_position++] * volume * (_fadeRemaining / (float)FadeSampleCount);
            }

            return count;
        }
    }
}
