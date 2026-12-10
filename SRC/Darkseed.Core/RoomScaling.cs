namespace Darkseed.Core;

/// <summary>
/// Escala pseudo-3D por sala. FUN_1e10_51cc (1e10:5199) calcula
///   DS:0x783a (32 bits, low en 783a y high en 783c) =
///       tabla[sala] - (gradiente[sala] * ((horizonte - 2) - y)) / 5
/// y de ahi saca tambien el tamano del sprite:
///   ancho = ancho * escala / 1000   (DS:0x7753)
///   alto  = alto  * escala / 1000   (DS:0x743c)
/// Las dos tablas estan volcadas del propio TOS.EXE (DGROUP, 69 entradas de
/// 32 bits, high word siempre 0):
///   tabla     DS:0x3145  (valor en el word bajo)
///   gradiente DS:0x3259  (uint8 en el word bajo)
/// Horizonte = DS:0x7d9a, 240 por defecto (8ad5/5292:467); una sala especial
/// lo baja a 203/196/175 segun su estado (5292:131-143). Se usa 240.
/// </summary>
public static class RoomScaling
{
    public const int ScaleBase = 1000;
    public const int SpriteYScalingThreshold = 240;

    private static readonly int[] ScaleTable =
    {
        1000, 1000, 1000, 1000,
        1000, 1000, 1000, 1000,
        1000, 1000, 400, 750,
        800, 1000, 1000, 1000,
        1000, 1000, 1000, 1000,
        1000, 1000, 1000, 1000,
        750, 850, 1000, 1000,
        1000, 1000, 1000, 800,
        1000, 1000, 1000, 900,
        1000, 1000, 1000, 1000,
        1000, 1000, 1000, 830,
        1000, 750, 550, 500,
        650, 1000, 950, 1000,
        500, 750, 700, 800,
        800, 1000, 1000, 1000,
        1000, 1000, 1000, 245,
        750, 800, 500, 700,
        800,
    };

    private static readonly int[] DepthGradient =
    {
        13, 13, 25, 25,
        28, 15, 22, 18,
        18, 13, 15, 15,
        35, 18, 40, 45,
        25, 22, 20, 10,
        10, 10, 10, 10,
        40, 20, 50, 30,
        25, 10, 10, 35,
        55, 35, 10, 45,
        15, 20, 13, 20,
        20, 15, 25, 30,
        20, 20, 30, 40,
        40, 60, 20, 15,
        5, 20, 10, 35,
        40, 15, 45, 10,
        34, 20, 25, 5,
        15, 25, 10, 10,
        15,
    };

    /// <summary>Velocidad de la sala en 1/1000 (1000 = 16 px por tick).</summary>
    /// <param name="threshold">
    /// `_sprite_y_scaling_threshold_maybe`: 240 por defecto; las animaciones
    /// 6/18 lo cambian (240, 203, 196, 175).
    /// </param>
    public static int WalkSpeed(int room, int y, int threshold = SpriteYScalingThreshold)
    {
        int index = room >= 0 && room < ScaleTable.Length ? room : 0;
        int depth = threshold - 2 - y;
        if (depth <= 0)
        {
            depth = 0;
        }
        return ScaleTable[index] - (DepthGradient[index] * depth) / 5;
    }

    /// <summary>Tamano escalado de un sprite apoyado en la Y indicada.</summary>
    public static (int W, int H) ScaledSize(int room, int y, int width, int height,
                                           int threshold = SpriteYScalingThreshold)
    {
        int scale = WalkSpeed(room, y, threshold);
        int w = width * scale / ScaleBase;
        int h = height * scale / ScaleBase;
        return (w < 1 ? 1 : w, h < 1 ? 1 : h);
    }
}
