namespace Darkseed.Core;

public readonly record struct Rgb(byte R, byte G, byte B);

/// <summary>Paleta EGA de 16 colores: 48 bytes, 6 bits por canal (ROOMn.PAL).</summary>
public sealed class Palette
{
    public const int ColorCount = 16;
    public const int ByteCount = ColorCount * 3;

    private readonly Rgb[] _colors = new Rgb[ColorCount];

    public static Palette Load(ReadOnlySpan<byte> data)
    {
        if (data.Length < ByteCount)
        {
            throw new InvalidDataException($"paleta truncada: {data.Length} < {ByteCount}");
        }

        var palette = new Palette();
        for (int i = 0; i < ColorCount; i++)
        {
            // Pal::loadFromStream: el fichero guarda 6 bits por canal y el
            // motor original hace << 2 (no 255/63) para pasarlo a VGA.
            byte r = (byte)(data[i * 3 + 0] << 2);
            byte g = (byte)(data[i * 3 + 1] << 2);
            byte b = (byte)(data[i * 3 + 2] << 2);
            palette._colors[i] = new Rgb(r, g, b);
        }
        return palette;
    }

    public static Palette LoadFile(string path) => Load(File.ReadAllBytes(path));

    /// <summary>Copia de los 16 colores (para interpolaciones de fundido).</summary>
    public Rgb[] ToArray() => (Rgb[])_colors.Clone();

    public static Palette FromColors(Rgb[] colors)
    {
        var palette = new Palette();
        for (int i = 0; i < ColorCount && i < colors.Length; i++)
        {
            palette._colors[i] = colors[i];
        }
        return palette;
    }

    public Rgb this[int index] => _colors[index & 15];
}
