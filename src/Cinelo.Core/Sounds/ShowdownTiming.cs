namespace Cinelo.Core.Sounds;

public sealed record ShowdownTiming(int Level)
{
    public const int Start = 60;

    public bool HasCurtain => Level >= 2;

    public int Impact => HasCurtain ? 580 : 420;

    public int Exit => Impact + 800 + (200 * Level);

    public int Reveal => Exit + (HasCurtain ? 420 : 300);
}
