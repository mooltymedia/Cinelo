using Windows.Media.Core;
using Windows.Media.Playback;

namespace MooltyMovie.Services;

public sealed partial class SoundVoice
{
    private const int FadeStepCount = 10;

    private readonly MediaPlayer _player;
    private readonly MediaSource _source;
    private readonly float _volume;

    public SoundVoice(byte[] wave, float volume)
    {
        _volume = volume;
        Duration = DurationOf(wave);
        _source = MediaSource.CreateFromStream(new MemoryStream(wave).AsRandomAccessStream(), "audio/wav");
        _player = new MediaPlayer { Source = _source, Volume = volume, AudioCategory = MediaPlayerAudioCategory.GameEffects };
        _player.CommandManager.IsEnabled = false;
    }

    public TimeSpan Duration { get; }

    private void Start() => _player.Play();

    private async Task FadeAsync()
    {
        for (var step = FadeStepCount - 1; step >= 0; step--)
        {
            _player.Volume = _volume * step / FadeStepCount;
            await Task.Delay(FadeMilliseconds / FadeStepCount);
        }
    }

    private void Release()
    {
        _player.Dispose();
        _source.Dispose();
    }
}
