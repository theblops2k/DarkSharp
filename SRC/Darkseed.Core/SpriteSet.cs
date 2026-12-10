namespace Darkseed.Core;

/// <summary>Sprite .NSP: 96 cabeceras (w,h) y datos 4bpp, nibble alto primero.</summary>
public sealed class Sprite
{
    public int Width { get; }
    public int Height { get; }
    public byte[] Data { get; }

    internal Sprite(int width, int height, byte[] data)
    {
        Width = width;
        Height = height;
        Data = data;
    }

    public byte GetPixel(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            return 0;
        }
        int row = y * ((Width + 1) / 2);
        byte value = Data[row + (x / 2)];
        return (x & 1) != 0 ? (byte)(value & 0x0F) : (byte)(value >> 4);
    }
}

public sealed class SpriteSet
{
    public const int Count = 96;
    public const int HeaderSize = Count * 2;
    public const byte TransparentIndex = 0x0F;

    public Sprite[] Sprites { get; } = new Sprite[Count];

    private SpriteSet()
    {
    }

    public static SpriteSet Load(ReadOnlySpan<byte> data)
    {
        if (data.Length < HeaderSize)
        {
            throw new InvalidDataException("NSP truncado");
        }

        var set = new SpriteSet();
        int offset = HeaderSize;
        for (int i = 0; i < Count; i++)
        {
            int width = data[i * 2];
            int height = data[i * 2 + 1];
            int size = height * ((width + 1) / 2);
            if (offset + size > data.Length)
            {
                throw new InvalidDataException($"sprite {i} fuera del fichero");
            }
            set.Sprites[i] = new Sprite(width, height,
                data.Slice(offset, size).ToArray());
            offset += size;
        }
        return set;
    }

    public static SpriteSet LoadFile(string path) =>
        Load(File.ReadAllBytes(path));
}
