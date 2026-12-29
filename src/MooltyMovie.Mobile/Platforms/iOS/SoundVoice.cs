using AVFoundation;
using Foundation;

namespace MooltyMovie.Services;

public sealed partial class SoundVoice
{
    private readonly AVAudioPlayer _player;

    static SoundVoice()
    {
        var session = AVAudioSession.SharedInstance();
        session.SetCategory(AVAudioSessionCategory.Ambient);
        session.SetActive(true);
    }

    public SoundVoice(byte[] wave, float volume)
    {
        Duration = DurationOf(wave);
        using var data = NSData.FromArray(wave);
        _player = AVAudioPlayer.FromData(data, out var error) ?? throw new InvalidOperationException(error?.LocalizedDescription);
        _player.Volume = volume;
    }

    public TimeSpan Duration { get; }

    private void Start() => _player.Play();

    private async Task FadeAsync()
    {
        _player.SetVolume(0, FadeMilliseconds / 1000.0);
        await Task.Delay(FadeMilliseconds);
    }

    private void Release()
    {
        _player.Stop();
        _player.Dispose();
    }
}
