namespace Darkseed.Core;

/// <summary>
/// Imagen .IMG de ART/ (img.cpp de ScummVM): bloque RLE y datos planares de
/// 4 bits. Formato verificado contra <c>Img::unpackRLE</c> / <c>Img::unpackPlanarData</c>.
///
/// El flujo es:
///   uint16 size;  pares RLE hasta size bytes descomprimidos
///   [x:int16][y:int16]  (solo si la imagen lleva posicion)
///   [alto:int16][ancho/8:int16][modo:byte][planos de 1 bit intercalados]
/// El ancho real es el valor de cabecera * 8.
/// </summary>
public sealed class ImageFile
{
    public int X { get; private set; }
    public int Y { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public byte Mode { get; private set; }
    public byte[] Pixels { get; private set; } = [];

    public static ImageFile Load(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        return Load(data, 0, includesPosition: true, out _);
    }

    /// <summary>
    /// Carga desde un buffer ya en memoria (los .ANM encadenan imagenes) y
    /// devuelve la posicion siguiente al bloque leido.
    /// </summary>
    public static ImageFile Load(byte[] data, int offset, bool includesPosition,
                                 out int nextOffset)
    {
        var image = new ImageFile();
        byte[] block = UnpackRle(data, ref offset);
        image.Parse(block, includesPosition);
        nextOffset = offset;
        return image;
    }

    private void Parse(byte[] block, bool includesPosition)
    {
        int header = 0;
        if (includesPosition)
        {
            if (block.Length < 4)
            {
                return;
            }
            X = ReadInt16(block, 0);
            Y = ReadInt16(block, 2);
            header = 4;
        }
        if (block.Length < header + 5)
        {
            return;
        }
        Height = ReadInt16(block, header);
        Width = ReadInt16(block, header + 2) * 8;
        Mode = block[header + 4];

        Pixels = new byte[Math.Max(0, Width * Height)];
        int rowBytes = Width / 8;
        for (int py = 0; py < Height; py++)
        {
            for (int plane = 0; plane < 4; plane++)
            {
                for (int px = 0; px < Width; px++)
                {
                    int bitPos = 7 - (px % 8);
                    int index = header + 5 + (px / 8) + rowBytes * plane + py * rowBytes * 4;
                    if (index < 0 || index >= block.Length)
                    {
                        continue;
                    }
                    int bit = (block[index] >> bitPos) & 1;
                    Pixels[px + py * Width] |= (byte)(bit << (3 - plane));
                }
            }
        }
    }

    private static byte[] UnpackRle(byte[] data, ref int offset)
    {
        if (offset + 1 >= data.Length)
        {
            offset = data.Length;
            return [];
        }
        int size = data[offset] | (data[offset + 1] << 8);
        offset += 2;
        byte[] buffer = new byte[size + 1];
        int index = 0;
        while (index <= size)
        {
            // El bucle original (idx <= size) puede pedir un token mas alla del
            // final; el fichero NMF1.IMG acaba exactamente en el limite.
            if (offset >= data.Length)
            {
                break;
            }
            byte value = data[offset++];
            if ((value & 0x80) != 0)
            {
                int count = (value & 0x7f) + 1;
                if (offset >= data.Length)
                {
                    break;
                }
                byte run = data[offset++];
                for (int i = 0; i < count && index + i < size; i++)
                {
                    buffer[index + i] = run;
                }
                index += count;
            }
            else
            {
                int count = value + 1;
                for (int i = 0; i < count && index + i < size; i++)
                {
                    if (offset >= data.Length)
                    {
                        break;
                    }
                    buffer[index + i] = data[offset++];
                }
                index += count;
            }
        }
        return buffer;
    }

    private static int ReadInt16(byte[] data, int offset) =>
        data[offset] | (data[offset + 1] << 8);

    /// <summary>
    /// Img::drawAt. modos: 0 copia, 1 XOR con los pixeles distintos de 0,
    /// 2 AND saltando el 15, 3 OR con los distintos de 0.
    /// </summary>
    public void Draw(Screen screen, int drawMode, int drawWidth = 0)
        => DrawAt(screen, X, Y, drawMode, drawWidth);

    public void DrawAt(Screen screen, int x, int y, int drawMode, int drawWidth = 0)
    {
        int w = drawWidth != 0 ? drawWidth : Width;
        w = Math.Min(w, Width);
        for (int sy = 0; sy < Height; sy++)
        {
            int dy = y + sy;
            if (dy < 0 || dy >= Screen.Height)
            {
                continue;
            }
            int row = sy * Width;
            for (int sx = 0; sx < w; sx++)
            {
                int dx = x + sx;
                if (dx < 0 || dx >= Screen.Width)
                {
                    continue;
                }
                byte source = Pixels[row + sx];
                ref byte target = ref screen.Pixels[dy * Screen.Width + dx];
                switch (drawMode)
                {
                    case 1:
                        if (source != 0)
                        {
                            target ^= source;
                        }
                        break;
                    case 2:
                        if (source != 15)
                        {
                            target &= source;
                        }
                        break;
                    case 3:
                        if (source != 0)
                        {
                            target |= source;
                        }
                        break;
                    default:
                        target = source;
                        break;
                }
            }
        }
    }
}
