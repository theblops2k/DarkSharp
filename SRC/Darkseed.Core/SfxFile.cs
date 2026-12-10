namespace Darkseed.Core;

/// <summary>
/// Efecto de sonido .SFX de SOUND/ (Creative Voice File, VOC). El motor
/// original los reproduce con <c>makeVOCStream(..., FLAG_UNSIGNED)</c>, asi que
/// el PCM util es de 8 bits sin signo y mono.
///
/// Estructura verificada en BUBBLESI.SFX / CHIME.SFX:
///   "Creative Voice File\x1A" (20 B)
///   uint16 tamanoCabecera (0x1A), uint16 version, uint16 checksum
///   bloques desde el offset de cabecera:
///     1 -> uint24 longitud, byte frecuencia, byte codec, PCM
///     2 -> uint24 longitud, PCM (continuacion del bloque anterior)
///     8 -> uint24 longitud, uint16 constante, byte codec, byte modo, PCM
///     9 -> uint32 longitud, uint32 frecuencia, byte codec, byte reservado, PCM
///     0 -> fin
/// </summary>
public sealed class SfxFile
{
    private const string Signature = "Creative Voice File\u001A";

    public byte[] Pcm { get; private set; } = [];
    public int SampleRate { get; private set; }
    public int Codec { get; private set; }
    public bool IsSixteenBit => Codec == 4;

    /// <summary>Duracion en milisegundos (PCM de 8 bits mono).</summary>
    public int DurationMs =>
        SampleRate > 0 ? (int)(Pcm.Length * 1000L / (IsSixteenBit ? 2 : 1) / SampleRate) : 0;

    public static SfxFile Load(string path) => Parse(File.ReadAllBytes(path));

    public static SfxFile Parse(byte[] data)
    {
        var sfx = new SfxFile();
        if (data.Length < 26 ||
            System.Text.Encoding.ASCII.GetString(data, 0, 20) != Signature)
        {
            return sfx;
        }
        int headerSize = data[20] | (data[21] << 8);
        int offset = headerSize;
        using var pcm = new MemoryStream();
        int rate = 0;
        int codec = 0;
        while (offset < data.Length)
        {
            byte type = data[offset++];
            if (type == 0)
            {
                break;
            }
            bool wideLength = type == 9;
            int length;
            if (wideLength)
            {
                if (offset + 4 > data.Length)
                {
                    break;
                }
                length = data[offset] | (data[offset + 1] << 8) |
                         (data[offset + 2] << 16) | (data[offset + 3] << 24);
                offset += 4;
            }
            else
            {
                if (offset + 3 > data.Length)
                {
                    break;
                }
                length = data[offset] | (data[offset + 1] << 8) |
                         (data[offset + 2] << 16);
                offset += 3;
            }
            if (length < 0 || offset + length > data.Length)
            {
                break;
            }
            int end = offset + length;
            switch (type)
            {
                case 1:
                    if (length >= 2)
                    {
                        int timeConstant = data[offset];
                        codec = data[offset + 1];
                        rate = 1000000 / (256 - timeConstant);
                        pcm.Write(data, offset + 2, length - 2);
                    }
                    break;
                case 2:
                    pcm.Write(data, offset, length);
                    break;
                case 8:
                    if (length >= 4)
                    {
                        int timeConstant = data[offset] | (data[offset + 1] << 8);
                        codec = data[offset + 2];
                        rate = 256000000 / (65536 - timeConstant);
                        pcm.Write(data, offset + 4, length - 4);
                    }
                    break;
                case 9:
                    if (length >= 6)
                    {
                        rate = data[offset] | (data[offset + 1] << 8) |
                               (data[offset + 2] << 16) | (data[offset + 3] << 24);
                        codec = data[offset + 4];
                        pcm.Write(data, offset + 6, length - 6);
                    }
                    break;
                default:
                    // Tipos 3 (silencio), 4 (marca), 5 (texto), 6 (repeticion),
                    // 7 (fin de repeticion): se ignoran como el motor original.
                    break;
            }
            offset = end;
        }
        sfx.Pcm = pcm.ToArray();
        sfx.SampleRate = rate > 0 ? rate : 22050;
        sfx.Codec = codec;
        return sfx;
    }

    /// <summary>
    /// WAV RIFF mono de 16 bits con signo, listo para reproductores y para
    /// construir la Wave de raylib. La conversion es signo = muestra - 128.
    /// </summary>
    public byte[] ToWave16()
    {
        int samples = IsSixteenBit ? Pcm.Length / 2 : Pcm.Length;
        int dataSize = samples * 2;
        using var stream = new MemoryStream(44 + dataSize);
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + dataSize);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(SampleRate);
        writer.Write(SampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(dataSize);
        if (IsSixteenBit)
        {
            writer.Write(Pcm);
        }
        else
        {
            foreach (byte sample in Pcm)
            {
                writer.Write((short)((sample - 128) * 256));
            }
        }
        writer.Flush();
        return stream.ToArray();
    }
}
