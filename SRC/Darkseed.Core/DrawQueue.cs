namespace Darkseed.Core;

/// <summary>Entrada de la cola de dibujo: un sprite con su Y para ordenar.</summary>
public readonly record struct DrawItem(int Y, Sprite Sprite, int X, int YOffset,
                                      bool FlipX, int Scale, int Width = 0,
                                      int Height = 0);

/// <summary>
/// Cola de dibujo por prioridad de Y (equivalente a FUN_143e_03ae): los
/// objetos se dibujan de mas lejos a mas cerca, de forma que el jugador
/// queda por delante de los objetos que tiene delante.
/// Scale va en 1/1000 (1000 = tamano original, ver RoomScaling).
/// </summary>
public sealed class DrawQueue
{
    private readonly List<DrawItem> _items = [];

    public int Count => _items.Count;

    public void Add(int y, Sprite sprite, int x, int yOffset, bool flipX = false,
                    int scale = 1000) =>
        _items.Add(new DrawItem(y, sprite, x, yOffset, flipX, scale));

    /// <summary>
    /// Entrada con tamano ya calculado (las animaciones escalan con otra Y o
    /// con un umbral distinto al de la velocidad de caminata).
    /// </summary>
    public void AddSized(int y, Sprite sprite, int x, int yOffset, int width,
                         int height, bool flipX = false) =>
        _items.Add(new DrawItem(y, sprite, x, yOffset, flipX, 1000, width, height));

    /// <summary>
    /// Ventana de dibujo de sprites: x in [70,571), y in [40,240). Sale del
    /// blitter FUN_1295_1289 (cmp 0x46 / 0x23B / 0x28 / DS:0x5936) y coincide
    /// con el rectangulo sucio de darkseed.cpp:326 (0x45,0x28,501x200).
    /// </summary>
    public static readonly ClipRect RoomClip =
        new(RoomDefinition.RoomX + 1, RoomDefinition.RoomY,
            RoomDefinition.RoomW, RoomDefinition.RoomH);

    /// <summary>Dibuja la cola en orden de Y (estable: desempate por orden de alta).</summary>
    public void Flush(Screen screen, ClipRect? clip = null)
    {
        ClipRect area = clip ?? RoomClip;
        List<DrawItem> ordered = _items
            .Select((item, index) => (item, index))
            .OrderBy(pair => pair.item.Y)
            .ThenBy(pair => pair.index)
            .Select(pair => pair.item)
            .ToList();

        foreach (DrawItem item in ordered)
        {
            if (item.Width > 0 && item.Height > 0)
            {
                screen.DrawSpriteScaled(item.Sprite, item.X, item.YOffset,
                                        item.Width, item.Height,
                                        SpriteSet.TransparentIndex, item.FlipX,
                                        area);
                continue;
            }
            if (item.Scale == 1000)
            {
                screen.DrawSprite(item.Sprite, item.X, item.YOffset,
                                 SpriteSet.TransparentIndex, item.FlipX, area);
                continue;
            }
            int w = item.Sprite.Width * item.Scale / 1000;
            int h = item.Sprite.Height * item.Scale / 1000;
            screen.DrawSpriteScaled(item.Sprite, item.X, item.YOffset, w, h,
                                   SpriteSet.TransparentIndex, item.FlipX, area);
        }
    }
}
