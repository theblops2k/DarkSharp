using System.IO.Compression;
using System.Text;

namespace Darkseed.Core;

/// <summary>
/// Escritor PNG RGB de 8 bits sin dependencias externas. Sirve para volcar
/// fotogramas desde la CLI y revisarlos sin abrir la ventana del juego.
/// </summary>
public static class PngWriter
{
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static void Save(string path, Screen screen, Palette palette)
    {
        using FileStream stream = File.Create(path);
        stream.Write(Signature);

        byte[] header = new byte[13];
        WriteInt(header, 0, Screen.Width);
        WriteInt(header, 4, Screen.Height);
        header[8] = 8;   // bits por canal
        header[9] = 2;   // color RGB
        WriteChunk(stream, "IHDR", header);

        using var raw = new MemoryStream();
        for (int y = 0; y < Screen.Height; y++)
        {
            raw.WriteByte(0); // filtro "none"
            for (int x = 0; x < Screen.Width; x++)
            {
                Rgb color = palette[screen.Pixels[y * Screen.Width + x]];
                raw.WriteByte(color.R);
                raw.WriteByte(color.G);
                raw.WriteByte(color.B);
            }
        }

        using var compressed = new MemoryStream();
        using (var deflate = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            raw.Position = 0;
            raw.CopyTo(deflate);
        }
        WriteChunk(stream, "IDAT", compressed.ToArray());
        WriteChunk(stream, "IEND", []);
    }

    private static void WriteChunk(Stream stream, string type, byte[] data)
    {
        byte[] length = new byte[4];
        WriteInt(length, 0, data.Length);
        stream.Write(length);

        byte[] typeBytes = Encoding.ASCII.GetBytes(type);
        stream.Write(typeBytes);
        stream.Write(data);

        uint crc = 0xFFFFFFFFu;
        crc = UpdateCrc(crc, typeBytes);
        crc = UpdateCrc(crc, data);
        byte[] crcBytes = new byte[4];
        WriteInt(crcBytes, 0, (int)(crc ^ 0xFFFFFFFFu));
        stream.Write(crcBytes);
    }

    private static uint UpdateCrc(uint crc, byte[] data)
    {
        foreach (byte value in data)
        {
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }
        return crc;
    }

    private static uint[] BuildCrcTable()
    {
        uint[] table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }
            table[n] = c;
        }
        return table;
    }

    private static void WriteInt(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }
}
