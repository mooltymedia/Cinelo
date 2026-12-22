using Cinelo.Core.Sounds;

namespace Cinelo.Services;

public interface ISoundPlayer
{
    void Prepare();

    void Play(SoundEffect effect);

    void StopShowdown();

    void StopAll();
}
