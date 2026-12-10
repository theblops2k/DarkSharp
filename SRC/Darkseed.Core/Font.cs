namespace Darkseed.Core;

/// <summary>
/// TOSFONT.NSP: 72 glifos usados. Orden verificado en FUN_1e10_0b8d.
/// 0..25 a-z, 26..51 A-Z, 52..58 , . ! ( ) ? ", 59..68 0-9, 69 ', 70 espacio, 71 :
/// </summary>
public sealed class Font
{
    public const int GlyphCount = 72;
    public const int LineHeight = 10;
    public const int SpaceAdvance = 10;

    public SpriteSet Set { get; }

    private Font(SpriteSet set)
    {
        Set = set;
    }

    public static Font Load(ReadOnlySpan<byte> data) => new(SpriteSet.Load(data));

    public static Font LoadFile(string path) => Load(File.ReadAllBytes(path));

    public static int GlyphIndex(char ch)
    {
        if (ch is >= 'a' and <= 'z') return ch - 'a';
        if (ch is >= 'A' and <= 'Z') return 26 + ch - 'A';
        if (ch is >= '0' and <= '9') return 59 + ch - '0';
        return ch switch
        {
            ',' => 52,
            '.' => 53,
            '!' => 54,
            '(' => 55,
            ')' => 56,
            '?' => 57,
            '"' => 58,
            '\'' => 69,
            ':' => 71,
            _ => -1,
        };
    }

    public int Advance(char ch)
    {
        int index = GlyphIndex(ch);
        return index < 0 ? SpaceAdvance : Set.Sprites[index].Width + 1;
    }
}
