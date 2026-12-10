namespace Darkseed.Core;

/// <summary>
/// Consola de texto del juego: puerto de `Console` (console.cpp).
///
/// Mantiene un anillo de 10 lineas ya repartidas con `wordWrapText` y dibuja
/// las 4 ultimas de abajo arriba. El area es fija (0x70,277 416x51) y se
/// rellena de negro antes de escribir. Cuando entra texto nuevo, las lineas
/// viejas salen por arriba, que es el desplazamiento de 11 px de
/// `FUN_1295_11a5`. La paginacion de una misma llamada que necesite una
/// quinta linea la gobierna `Game` con `TextLayout.Paginate` (espera teclado o
/// clic izquierdo nuevo, como `FUN_14f2_566f`).
/// </summary>
public sealed class ConsoleLog
{
    /// <summary>`consoleArea = {{0x70, 277}, 416, 51}`.</summary>
    public const int AreaX = 0x70;
    public const int AreaY = 277;
    public const int Width = 416;
    public const int Height = 51;

    /// <summary>`_lineHeight` de GameFont (console.cpp:48).</summary>
    public const int LineHeight = 11;

    /// <summary>`_numLines` de GameFont (console.cpp:49).</summary>
    public const int VisibleLines = 4;

    /// <summary>`_text.resize(10)` (console.cpp:53).</summary>
    public const int RingSize = 10;

    /// <summary>`int y = 0x139` (console.cpp:119): linea mas nueva.</summary>
    public const int FirstLineY = 0x139;

    private readonly string[] _ring = new string[RingSize];
    private int _start;

    public ConsoleLog()
    {
        Clear();
    }

    /// <summary>`Console::clear`.</summary>
    public void Clear()
    {
        Array.Fill(_ring, "");
        _start = 0;
    }

    /// <summary>`Console::addTextLine`: reparte el texto a 416 px y anade cada linea.</summary>
    public void AddTextLine(Font font, string text)
    {
        foreach (string line in TextLayout.Wrap(font, text, Width))
        {
            AddLine(line);
        }
    }

    /// <summary>
    /// `Console::addToCurrentLineU32`: concatena con la ultima linea escrita y
    /// vuelve a repartir el resultado (p. ej. "The" + objeto + "was
    /// disintegrated.").
    /// </summary>
    public void AddToCurrentLine(Font font, string text)
    {
        int current = _start == 0 ? RingSize - 1 : _start - 1;
        _start = current;
        AddTextLine(font, _ring[current] + text);
    }

    /// <summary>`Console::addLine`.</summary>
    public void AddLine(string line)
    {
        _ring[_start] = line;
        _start = (_start + 1) % RingSize;
    }

    /// <summary>
    /// `Console::draw`: negro en el area y hasta 4 lineas no vacias desde
    /// y = 313 hacia arriba. El port recompone la pantalla en cada fotograma,
    /// asi que se dibuja siempre (equivale a `forceRedraw`).
    /// </summary>
    public void Draw(Screen screen, Font font)
    {
        screen.FillRect(AreaX, AreaY, Width, Height, 0);
        int index = _start == 0 ? RingSize - 1 : _start - 1;
        int y = FirstLineY;
        for (int i = 0; i < VisibleLines && index != _start; i++)
        {
            if (_ring[index].Length == 0)
            {
                break;
            }
            screen.DrawText(font, AreaX, y, _ring[index]);
            y -= LineHeight;
            index = index == 0 ? RingSize - 1 : index - 1;
        }
    }

    /// <summary>Lineas visibles ahora mismo (la primera es la mas nueva).</summary>
    public List<string> Visible()
    {
        var lines = new List<string>();
        int index = _start == 0 ? RingSize - 1 : _start - 1;
        for (int i = 0; i < VisibleLines && index != _start; i++)
        {
            if (_ring[index].Length == 0)
            {
                break;
            }
            lines.Add(_ring[index]);
            index = index == 0 ? RingSize - 1 : index - 1;
        }
        return lines;
    }

    /// <summary>Texto completo del anillo, de mas antiguo a mas nuevo.</summary>
    public string DebugText()
    {
        var lines = new List<string>();
        for (int i = 0; i < RingSize; i++)
        {
            int index = (_start + i) % RingSize;
            if (_ring[index].Length > 0)
            {
                lines.Add(_ring[index]);
            }
        }
        return string.Join(" | ", lines);
    }
}
