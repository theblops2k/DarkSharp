namespace Darkseed.Core;

/// <summary>
/// Conjunto de sprites del cursor. El original carga `cbase.nsp` en
/// `_baseSprites` (darkseed.cpp:94) y usa el sprite cuyo indice es el tipo de
/// cursor, con transparencia 0x0F y punto activo (0,0) (`cursor.cpp:33-37`).
/// </summary>
public sealed class CursorSprites
{
    private readonly SpriteSet _set;

    private CursorSprites(SpriteSet set) => _set = set;

    public static CursorSprites Load(string roomDirectory, string name = "CBASE.NSP") =>
        new(SpriteSet.LoadFile(Path.Combine(roomDirectory, name)));

    public static CursorSprites FromSet(SpriteSet set) => new(set);

    public int Count => _set.Sprites.Length;

    public Sprite Get(CursorShape shape) => _set.Sprites[(int)shape];

    public Sprite Get(int index) => _set.Sprites[index];

    public bool Has(int index) =>
        index >= 0 && index < Count &&
        _set.Sprites[index].Width > 0 && _set.Sprites[index].Height > 0;

    public bool Has(CursorShape shape)
    {
        Sprite sprite = Get(shape);
        return sprite.Width > 0 && sprite.Height > 0;
    }
}
