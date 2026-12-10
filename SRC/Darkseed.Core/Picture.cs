namespace Darkseed.Core;

/// <summary>Imagen .PIC: cabecera BE16 (w,h) y RLE de nibbles.</summary>
public sealed class Picture
{
    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; }

    private Picture(int width, int height, byte[] pixels)
    {
        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public static Picture Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length < 4)
        {
            throw new InvalidDataException("PIC truncada");
        }

        int width = (data[0] << 8) | data[1];
        int height = (data[2] << 8) | data[3];
        long total = (long)width * height;
        if (width == 0 || height == 0 || total > int.MaxValue)
        {
            throw new InvalidDataException($"dimensiones PIC invalidas: {width}x{height}");
        }

        var pixels = new byte[total];
        int produced = 0;
        var reader = new NibbleReader(data[4..]);

        while (produced < total)
        {
            byte code = reader.Next();
            if (code < 8)
            {
                int count = code + 1;
                while (count-- > 0 && produced < total)
                {
                    pixels[produced++] = reader.Next();
                }
            }
            else
            {
                byte color = reader.Next();
                int count = 17 - code;
                while (count-- > 0 && produced < total)
                {
                    pixels[produced++] = color;
                }
            }
        }

        return new Picture(width, height, pixels);
    }

    public static Picture Load(string path) => Decode(File.ReadAllBytes(path));

    private ref struct NibbleReader
    {
        private readonly ReadOnlySpan<byte> _data;
        private int _pos;
        private bool _high;
        private byte _current;

        public NibbleReader(ReadOnlySpan<byte> data)
        {
            _data = data;
            _pos = 0;
            _high = true;
            _current = 0;
        }

        public byte Next()
        {
            if (_pos >= _data.Length)
            {
                throw new InvalidDataException("PIC truncada durante el RLE");
            }
            if (_high)
            {
                _current = _data[_pos];
                _high = false;
                return (byte)(_current >> 4);
            }
            _high = true;
            _pos++;
            return (byte)(_current & 0x0F);
        }
    }
}
