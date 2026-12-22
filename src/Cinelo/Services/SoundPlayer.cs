using System.Collections.Concurrent;
using Cinelo.Core.Configuration;
using Cinelo.Core.Sounds;
using Microsoft.Extensions.Logging;
using NAudio.Wave;

namespace Cinelo.Services;

public sealed partial class SoundPlayer : ISoundPlayer, IDisposable
{
    private const int BufferMilliseconds = 40;
    private const int BufferCount = 3;

    private readonly CineloSettings _settings;
    private readonly ILogger<SoundPlayer> _logger;
    private readonly ConcurrentDictionary<SoundEffect, Lazy<float[]>> _clips = new();
    private readonly ConcurrentDictionary<WaveOut, ClipSampleProvider> _playing = new();
    private int _showdownVersion;
    private bool _disposed;

    public SoundPlayer(CineloSettings settings, ILogger<SoundPlayer> logger)
    {
        _settings = settings;
        _logger = logger;
        if (settings.Sounds)
        {
            _ = Task.Run(() =>
            {
                foreach (var effect in Enum.GetValues<SoundEffect>())
                {
                    GetClip(effect);
                }
            });
        }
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
        }

        var version = Volatile.Read(ref _showdownVersion);
        _ = Task.Run(() => Start(effect, isShowdown, version));
    }

    public void StopShowdown()
    {
        Interlocked.Increment(ref _showdownVersion);
        foreach (var clip in _playing.Values.Where(clip => clip.IsShowdown))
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

    private float[] GetClip(SoundEffect effect) =>
        _clips.GetOrAdd(effect, key => new Lazy<float[]>(() => SoundSynthesizer.Create(key))).Value;

    private void Start(SoundEffect effect, bool isShowdown, int version)
    {
        WaveOut? output = null;
        try
        {
            var clip = new ClipSampleProvider(GetClip(effect), isShowdown);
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

    private sealed class ClipSampleProvider(float[] samples, bool isShowdown) : ISampleProvider
    {
        private const int FadeSampleCount = SoundSynthesizer.SampleRate * SoundSynthesizer.ChannelCount / 5;

        private int _position;
        private int _fadeRemaining = FadeSampleCount;
        private volatile bool _isFading;

        public bool IsShowdown { get; } = isShowdown;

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

                buffer[index] = samples[_position++] * (_fadeRemaining / (float)FadeSampleCount);
            }

            return count;
        }
    }
}
