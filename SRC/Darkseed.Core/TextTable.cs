using System.Text;

namespace Darkseed.Core;

/// <summary>
/// TOSTEXT.BIN: 978 offsets LE16; cada entrada ocupa [offset[i], offset[i+1])
/// sin NUL y normalmente termina en CRLF.
/// </summary>
public sealed class TextTable
{
    private readonly byte[] _data;
    private readonly int[] _offsets;

    private TextTable(byte[] data, int[] offsets)
    {
        _data = data;
        _offsets = offsets;
    }

    public int Count => _offsets.Length - 1;

    public static TextTable Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < 4)
        {
            throw new InvalidDataException("TOSTEXT.BIN truncado");
        }

        int first = data[0] | (data[1] << 8);
        if (first < 2 || (first & 1) != 0 || first > data.Length)
        {
            throw new InvalidDataException("cabecera de TOSTEXT.BIN invalida");
        }

        int count = first / 2;
        var offsets = new int[count + 1];
        int previous = first;
        for (int i = 0; i < count; i++)
        {
            int offset = data[i * 2] | (data[i * 2 + 1] << 8);
            if (offset < first || offset < previous || offset > data.Length)
            {
                throw new InvalidDataException($"offset {i} de texto invalido");
            }
            offsets[i] = offset;
            previous = offset;
        }
        offsets[count] = data.Length;

        return new TextTable(data.ToArray(), offsets);
    }

    public static TextTable LoadFile(string path) =>
        Parse(File.ReadAllBytes(path));

    public ReadOnlySpan<byte> GetBytes(int index)
    {
        if ((uint)index >= (uint)_offsets.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        return _data.AsSpan(_offsets[index], _offsets[index + 1] - _offsets[index]);
    }

    public string GetString(int index) =>
        Encoding.Latin1.GetString(GetBytes(index));

    private Dictionary<string, int>? _byText;

    /// <summary>
    /// Indice de la primera entrada cuyo texto (sin CRLF ni espacios finales)
    /// coincide con <paramref name="text"/>; -1 si no hay ninguna. Se usa para
    /// localizar la voz de un mensaje que ya viene formateado.
    /// </summary>
    public int FindIndex(string text)
    {
        _byText ??= BuildIndex();
        string key = text.TrimEnd('\r', '\n', ' ');
        return _byText.TryGetValue(key, out int index) ? index : -1;
    }

    private Dictionary<string, int> BuildIndex()
    {
        var map = new Dictionary<string, int>(Count, StringComparer.Ordinal);
        for (int i = 0; i < Count; i++)
        {
            string text = GetString(i).TrimEnd('\r', '\n', ' ');
            map.TryAdd(text, i);
        }
        return map;
    }
}
