using System.Text;

namespace Darkseed.Core;

/// <summary>
/// Nombres de objeto (`objectNameTbl`) leidos del DGROUP de `TOS.EXE`.
///
/// Son 199 cadenas de longitud fija, pero el ancho cambia con la traduccion:
/// 21 B en la version inglesa y 34 B en la espanola (los nombres traducidos son
/// mas largos). El ancho no se supone: <see cref="ObjectCatalog"/> lo detecta
/// a partir del primer nombre del bloque y aplica el desplazamiento que eso
/// provoca en las tablas posteriores.
/// </summary>
public sealed class ObjectNames
{
    public const int Count = 199;

    private readonly string[] _names;

    private ObjectNames(string[] names) => _names = names;

    public int Length => _names.Length;

    public string Name(int objNum) =>
        objNum >= 0 && objNum < _names.Length ? _names[objNum] : "";

    /// <summary>Lee <see cref="Count"/> nombres de <paramref name="stride"/> bytes.</summary>
    public static ObjectNames Parse(ReadOnlySpan<byte> dgroup, int offset, int stride)
    {
        var names = new string[Count];
        for (int i = 0; i < Count; i++)
        {
            int start = offset + i * stride;
            if (start < 0 || start + stride > dgroup.Length)
            {
                names[i] = "";
                continue;
            }
            ReadOnlySpan<byte> slot = dgroup.Slice(start, stride);
            int end = slot.IndexOf((byte)0);
            if (end < 0)
            {
                end = slot.Length;
            }
            names[i] = Encoding.Latin1.GetString(slot[..end]);
        }
        return new ObjectNames(names);
    }
}
