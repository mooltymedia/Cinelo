using MooltyMovie.Core.Sounds;

namespace MooltyMovie.Services;

public interface ISoundPlayer
{
    void Prepare();

    void Play(SoundEffect effect);

    void StopShowdown();

    void StopAll();
}
