using Android.Media;
using MooltyMovie.Core.Sounds;

namespace MooltyMovie.Services;

public sealed partial class SoundVoice
{
    private const int BlockSize = 8192;
    private const int FadeStepCount = 10;

    private readonly byte[] _wave;
    private readonly float _volume;
    private readonly AudioTrack _track;
    private Task _feeding = Task.CompletedTask;
    private volatile bool _isStopped;

    public SoundVoice(byte[] wave, float volume)
    {
        _wave = wave;
        _volume = volume;
        Duration = DurationOf(wave);
        using var attributes = new AudioAttributes.Builder().SetUsage(AudioUsageKind.Game)!.SetContentType(AudioContentType.Sonification)!.Build()!;
        using var format = new AudioFormat.Builder()
            .SetEncoding(Encoding.Pcm16bit)!
            .SetSampleRate(SoundSynthesizer.SampleRate)!
            .SetChannelMask(ChannelOut.Stereo)!
            .Build()!;
        var minimum = AudioTrack.GetMinBufferSize(SoundSynthesizer.SampleRate, ChannelOut.Stereo, Encoding.Pcm16bit);
        _track = new AudioTrack.Builder()
            .SetAudioAttributes(attributes)
            .SetAudioFormat(format)
            .SetBufferSizeInBytes(Math.Max(minimum, BlockSize) * 2)
            .SetTransferMode(AudioTrackMode.Stream)
            .Build();
    }

    public TimeSpan Duration { get; }

    private void Start()
    {
        _track.SetVolume(_volume);
        _track.Play();
        _feeding = Task.Run(() =>
        {
            for (var position = HeaderSize; position < _wave.Length && !_isStopped;)
            {
                var written = _track.Write(_wave, position, Math.Min(BlockSize, _wave.Length - position));
                if (written <= 0)
                {
                    return;
                }

                position += written;
            }

            if (!_isStopped)
            {
                _track.Stop();
            }
        });
    }

    private async Task FadeAsync()
    {
        for (var step = FadeStepCount - 1; step >= 0; step--)
        {
            _track.SetVolume(_volume * step / FadeStepCount);
            await Task.Delay(FadeMilliseconds / FadeStepCount);
        }

        _isStopped = true;
        _track.Pause();
        _track.Flush();
        await _feeding;
    }

    private void Release()
    {
        _isStopped = true;
        _track.Release();
        _track.Dispose();
    }
}
