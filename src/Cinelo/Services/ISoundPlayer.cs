using Cinelo.Core.Sounds;

namespace Cinelo.Services;

public interface ISoundPlayer
{
    void Play(SoundEffect effect);

    void StopShowdown();
}
