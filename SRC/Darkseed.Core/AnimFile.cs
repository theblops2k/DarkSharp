namespace Darkseed.Core;

/// <summary>
/// Secuencia .ANM de ART/ (anm.cpp de ScummVM): uint16 numero de imagenes,
/// uint16 id de asset, tabla de offsets uint16 y bloques .IMG empaquetados a
/// partir de <c>4 + count*2</c>. Cada offset se multiplica por 16 y se le suma
/// <c>deltaOffset</c>, que en valves.anm es -9340 (offsets absolutos del CD).
/// </summary>
public sealed class AnimFile
{
    private readonly byte[] _data;
    private readonly int _count;
    private readonly int _deltaOffset;
    private readonly int _tableOffset;

    private AnimFile(byte[] data, int count, int deltaOffset)
    {
        _data = data;
        _count = count;
        _deltaOffset = deltaOffset;
        _tableOffset = 4 + count * 2;
    }

    public static AnimFile Load(string path, int deltaOffset)
    {
        byte[] data = File.ReadAllBytes(path);
        int count = data[0] | (data[1] << 8);
        return new AnimFile(data, count, deltaOffset);
    }

    public int Count => _count;

    public ImageFile GetImage(int index, bool includesPosition = true)
    {
        int entry = 4 + index * 2;
        int offset = (_data[entry] | (_data[entry + 1] << 8)) + _deltaOffset;
        int start = offset * 16 + _tableOffset;
        if (start < 0 || start >= _data.Length)
        {
            return new ImageFile();
        }
        return ImageFile.Load(_data, start, includesPosition, out _);
    }
}
