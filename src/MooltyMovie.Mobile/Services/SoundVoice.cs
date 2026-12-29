using MooltyMovie.Core.Sounds;

namespace MooltyMovie.Services;

public sealed partial class SoundVoice : IDisposable
{
    public const int HeaderSize = 44;

    private const int FadeMilliseconds = 200;

    private readonly CancellationTokenSource _fading = new();

    public async Task PlayAsync()
    {
        Start();
        try
        {
            await Task.Delay(Duration + TimeSpan.FromMilliseconds(400), _fading.Token);
        }
        catch (OperationCanceledException)
        {
            await FadeAsync();
        }
    }

    public void FadeOut()
    {
        try
        {
            _fading.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public void Dispose()
    {
        Release();
        _fading.Dispose();
    }

    private static TimeSpan DurationOf(byte[] wave) => TimeSpan.FromSeconds(
        (wave.Length - HeaderSize) / (double)(SoundSynthesizer.SampleRate * SoundSynthesizer.ChannelCount * sizeof(short)));
}
