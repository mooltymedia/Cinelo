namespace Cinelo.Core.Sounds;

public sealed record ShowdownTiming(int Level)
{
    public const int Start = 60;

    public bool HasCurtain => Level >= 2;

    public int Impact => Start + Level switch
    {
        0 => 800,
        1 => 1300,
        2 => 1900,
        _ => 2700,
    };

    public int Exit => Impact + 900 + (250 * Level);

    public int Reveal => Exit + (HasCurtain ? 420 : 300);

    public int TensionDuration => 4000 + (4000 * Level);
}
