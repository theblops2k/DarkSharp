using System.Text;

namespace Darkseed.Core;

/// <summary>
/// Catalogo de objetos del juego extraido del segmento DGROUP de TOS.EXE.
///
/// Base en fichero = firma "Turbo C++ - Copyright" - 4. El segmento es 2e47 en
/// la version inglesa (2e41 en la espanola, que recompila el ejecutable); el
/// resto de offsets son relativos a esa base, asi que no se usan valores
/// absolutos del fichero.
///
/// Layout verificado (palabras LE16, 199 entradas = 0x18E bytes por tabla):
///   0x00A0 moneyTextTbl          0x022E crowBarTextTbl
///   0x03BC keysTextTbl           0x054A libraryCardTextTbl
///   0x06D8 axeHandleTextTbl      0x0866 bobbyPinTextTbl
///   0x09F4 glovesTextTbl         0x0B82 binocularsTextTbl
///   0x0D10 gunTextTbl            0x0E9E shovelTextTbl
///   0x102C microFilmTextTbl      0x11BA ropeTextTbl
///   0x1348 specialHammerTextTbl
///   0x14E2 nombres: 199 cadenas de 21 B en EN y de 34 B en ES
///   0x25BF handDescriptionsTbl   0x274D eyeDescriptionsTbl
///   0x2B01 journalTextTbl        0x2C8F delbertsCardTextTbl
///   0x2E1D watchTextTbl          0x2FAB stickTextTbl
///   0x3145 escala de sala (4 bytes por sala)
///
/// <b>Universalidad (EN/ES).</b> Las 19 tablas de texto y la escala de sala son
/// identicas en ambas versiones. Lo unico que cambia es el ancho de la tabla de
/// nombres: 21 B en EN y 34 B en ES, porque los nombres traducidos son mas
/// largos. Por eso todo lo que va detras de los nombres se desplaza
/// <c>(stride - 21) * 199</c> bytes (2587 en ES: las 6 tablas de accion y la
/// escala). El port detecta el stride en el propio bloque (distancia al
/// siguiente byte no nulo tras el NUL del primer nombre) y aplica el
/// desplazamiento a esas tablas; el resto de offsets son iguales.
///
/// <b>0x12E2 no es una tabla</b>: es <c>ropeTextTbl[148]</c>
/// (0x11BA + 2*148). El codigo original solo accede a 0x11BA
/// (<c>14f2:40a5</c>, dentro de <c>useCodeRope</c>) y nunca usa 0x12E2.
///
/// El valor 999 significa "sin texto" y 0 "sin usar".
/// </summary>
public sealed class ObjectCatalog
{
    public const int NoText = 999;
    public const int TableEntries = 199;
    public const int NameCount = 199;

    public const int MoneyText = 0x00A0;
    public const int CrowbarText = 0x022E;
    public const int KeysText = 0x03BC;
    public const int LibraryCardText = 0x054A;
    public const int AxeHandleText = 0x06D8;
    public const int BobbyPinText = 0x0866;
    public const int GlovesText = 0x09F4;
    public const int BinocularsText = 0x0B82;
    public const int GunText = 0x0D10;
    public const int ShovelText = 0x0E9E;
    public const int MicroFilmText = 0x102C;
    public const int RopeText = 0x11BA;
    public const int SpecialHammerText = 0x1348;
    public const int HandText = 0x25BF;
    public const int LookText = 0x274D;
    public const int JournalText = 0x2B01;
    public const int DelbertsCardText = 0x2C8F;
    public const int WatchText = 0x2E1D;
    public const int StickText = 0x2FAB;

    /// <summary>Offset de la tabla de nombres (igual en EN y ES).</summary>
    public const int NamesOffset = 0x14E2;
    /// <summary>Ancho de nombre de la version inglesa (referencia del layout).</summary>
    public const int BaseNameStride = 21;
    /// <summary>Offset de la escala de sala en la version inglesa.</summary>
    public const int BaseRoomScaleOffset = 0x3145;

    private readonly byte[] _data;
    private readonly int _layoutShift;
    private readonly int _roomScaleOffset;

    public string ExecutablePath { get; }

    /// <summary>Nombres de objeto en el idioma del ejecutable.</summary>
    public ObjectNames Names { get; }

    /// <summary>Ancho detectado de la tabla de nombres (21 EN / 34 ES).</summary>
    public int NameStride { get; }

    /// <summary>Desplazamiento de las tablas posteriores a los nombres.</summary>
    public int LayoutShift => _layoutShift;

    private ObjectCatalog(string path, byte[] data, int stride, ObjectNames names)
    {
        ExecutablePath = path;
        _data = data;
        NameStride = stride;
        _layoutShift = (stride - BaseNameStride) * TableEntries;
        _roomScaleOffset = BaseRoomScaleOffset + _layoutShift;
        Names = names;
    }

    /// <summary>
    /// Carga el catalogo desde TOS.EXE (localiza DGROUP por la firma y detecta
    /// el layout EN/ES por el ancho de la tabla de nombres).
    /// </summary>
    public static ObjectCatalog Load(string executablePath)
    {
        byte[] file = File.ReadAllBytes(executablePath);
        int marker = IndexOf(file, Encoding.ASCII.GetBytes("Turbo C++ - Copyright"));
        if (marker < 4)
        {
            throw new InvalidDataException("TOS.EXE no parece el ejecutable original");
        }
        int baseOffset = marker - 4;
        var data = new byte[file.Length - baseOffset];
        Array.Copy(file, baseOffset, data, 0, data.Length);

        int stride = DetectNameStride(data);
        var names = ObjectNames.Parse(data, NamesOffset, stride);
        var catalog = new ObjectCatalog(executablePath, data, stride, names);
        if (!catalog.Validate())
        {
            throw new InvalidDataException(
                $"layout de DGROUP inesperado (stride de nombres={stride})");
        }
        return catalog;
    }

    /// <summary>
    /// Ancho de la tabla de nombres: distancia entre el primer nombre y el
    /// segundo. Se localiza el primer NUL y se saltan los ceros de relleno hasta
    /// el siguiente byte no nulo (21 en EN, 34 en ES).
    /// </summary>
    private static int DetectNameStride(byte[] data)
    {
        int start = NamesOffset;
        if (start >= data.Length)
        {
            throw new InvalidDataException("DGROUP truncado: falta la tabla de nombres");
        }
        int nul = Array.IndexOf(data, (byte)0, start);
        if (nul < 0)
        {
            throw new InvalidDataException("tabla de nombres sin terminador");
        }
        int next = nul + 1;
        while (next < data.Length && data[next] == 0)
        {
            next++;
        }
        int stride = next - start;
        if (stride is < 8 or > 64)
        {
            throw new InvalidDataException($"ancho de nombres invalido: {stride}");
        }
        return stride;
    }

    /// <summary>
    /// Comprobacion independiente del idioma: primer nombre no vacio, las 19
    /// tablas dentro del fichero, valores 0..999 y escala plausible.
    /// </summary>
    private bool Validate()
    {
        string first = Names.Name(0);
        if (first.Length == 0 || first.Any(c => c < ' '))
        {
            return false;
        }
        foreach ((string _, int offset) in ItemTables)
        {
            int mapped = MapOffset(offset);
            if (mapped < 0 || mapped + 2 * TableEntries > _data.Length)
            {
                return false;
            }
            for (int id = 0; id < TableEntries; id++)
            {
                if (Read16(mapped + 2 * id) > NoText)
                {
                    return false;
                }
            }
        }
        if (_roomScaleOffset + 4 > _data.Length)
        {
            return false;
        }
        int scale = Read16(_roomScaleOffset);
        return scale is > 0 and <= 2000;
    }

    private static int IndexOf(byte[] haystack, byte[] needle)
    {
        for (int i = 0; i <= haystack.Length - needle.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < needle.Length; j++)
            {
                if (haystack[i + j] != needle[j])
                {
                    match = false;
                    break;
                }
            }
            if (match)
            {
                return i;
            }
        }
        return -1;
    }

    private ushort Read16(int offset) =>
        (ushort)(_data[offset] | (_data[offset + 1] << 8));

    /// <summary>Offset real: las tablas posteriores a los nombres se desplazan.</summary>
    private int MapOffset(int baseOffset) => baseOffset switch
    {
        HandText or LookText or JournalText or DelbertsCardText or WatchText or StickText
            => baseOffset + _layoutShift,
        _ => baseOffset,
    };

    /// <summary>Nombre del objeto (tabla de 21 B en EN, 34 B en ES) o vacio.</summary>
    public string GetName(int id) => Names.Name(id);

    /// <summary>
    /// Indice de TOSTEXT.BIN de una tabla de 199 palabras del DGROUP. El
    /// despachador original indexa con <c>id*2</c> sin comprobar el limite.
    /// </summary>
    public int GetTextIndex(int tableOffset, int id)
    {
        if (id < 0 || id >= TableEntries)
        {
            return NoText;
        }
        int offset = MapOffset(tableOffset) + 2 * id;
        return offset + 2 > _data.Length ? NoText : Read16(offset);
    }

    /// <summary>Respuesta del objeto para la accion mirar (eyeDescriptionsTbl).</summary>
    public int GetLookText(int id) => GetTextIndex(LookText, id);

    /// <summary>Respuesta del objeto para la accion mano (handDescriptionsTbl).</summary>
    public int GetHandText(int id) => GetTextIndex(HandText, id);

    /// <summary>Respuesta al usar la cuerda sobre el objeto (ropeTextTbl).</summary>
    public int GetRopeText(int id) => GetTextIndex(RopeText, id);

    /// <summary>Respuesta al usar el martillo sobre el objeto.</summary>
    public int GetHammerText(int id) => GetTextIndex(SpecialHammerText, id);

    /// <summary>Lista de tablas de objeto con su nombre y offset en DGROUP.</summary>
    public static IReadOnlyList<(string Name, int Offset)> ItemTables { get; } =
        new (string, int)[]
        {
            ("moneyTextTbl", MoneyText),
            ("crowBarTextTbl", CrowbarText),
            ("keysTextTbl", KeysText),
            ("libraryCardTextTbl", LibraryCardText),
            ("axeHandleTextTbl", AxeHandleText),
            ("bobbyPinTextTbl", BobbyPinText),
            ("glovesTextTbl", GlovesText),
            ("binocularsTextTbl", BinocularsText),
            ("gunTextTbl", GunText),
            ("shovelTextTbl", ShovelText),
            ("microFilmTextTbl", MicroFilmText),
            ("ropeTextTbl", RopeText),
            ("specialHammerTextTbl", SpecialHammerText),
            ("handDescriptionsTbl", HandText),
            ("eyeDescriptionsTbl", LookText),
            ("journalTextTbl", JournalText),
            ("delbertsCardTextTbl", DelbertsCardText),
            ("watchTextTbl", WatchText),
            ("stickTextTbl", StickText),
        };

    /// <summary>True si el objeto tiene cadena de textos en la tabla indicada.</summary>
    public bool HasText(int id, int tableOffset)
    {
        int value = GetTextIndex(tableOffset, id);
        return value is > 0 and < NoText;
    }

    /// <summary>Todos los ids con nombre conocido.</summary>
    public IEnumerable<int> KnownIds
    {
        get
        {
            for (int id = 0; id < NameCount; id++)
            {
                if (GetName(id).Length > 0)
                {
                    yield return id;
                }
            }
        }
    }

    /// <summary>
    /// Escala de perspectiva por sala (tabla 0x3145 del DGROUP, leida por
    /// FUN_1e10_51cc): el desplazamiento de los objetos se multiplica por
    /// scaleX/1000. En ES la tabla esta desplazada 2587 bytes.
    /// </summary>
    public (int X, int Y) GetRoomScale(int room)
    {
        int offset = _roomScaleOffset + room * 4;
        if (room < 0 || offset + 4 > _data.Length)
        {
            return (1000, 0);
        }
        return (Read16(offset), Read16(offset + 2));
    }
}
