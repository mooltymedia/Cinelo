namespace MooltyMovie.Core.Sounds;

public sealed record ShowdownTiming(int Level)
{
    public const int Start = 60;

    public int Impact => Start + Level switch
    {
        0 => 800,
        1 => 1200,
        2 => 1600,
        _ => 2200,
    };

    public int Exit => Impact + 900 + (150 * Level);

    public int Reveal => Exit + 300;

    public int TensionDuration => 4000 + (2000 * Level);
}
