namespace Darkseed.Core;

/// <summary>
/// Fuente de los creditos (titlefont.cpp de ScummVM): carga
/// <c>art/letters.anm</c> y dibuja cada letra como pareja sombra + letra.
/// La tabla de indices se consulta con <c>caracter - 45</c> ('-' es 45) y la
/// de anchos con <c>letterId / 2</c>. El espacio avanza 0x12 pixeles.
/// </summary>
public sealed class TitleFont
{
    /// <summary>letterIndexLookupTbl (titlefont.cpp).</summary>
    private static readonly byte[] LetterIndex =
    [
        50, 52, 0, 0,
        0, 0, 0, 0,
        0, 0, 0, 0,
        0, 0, 0, 0,
        0, 0, 0, 0,
        0, 2, 4, 6,
        8, 10, 12, 14,
        16, 18, 20, 22,
        24, 26, 28, 30,
        0, 32, 34, 36,
        38, 40, 42, 44,
        46, 48,
    ];

    /// <summary>letterWidthLookupTbl (titlefont.cpp).</summary>
    private static readonly int[] LetterWidth =
    [
        18, 18, 18, 18,
        18, 18, 18, 18,
        10, 12, 16, 18,
        20, 20, 18, 18,
        18, 18, 18, 18,
        18, 20, 20, 18,
        20, 18, 10,
    ];

    private readonly AnimFile? _letters;

    public TitleFont(string gameDir)
    {
        string path = Path.Combine(gameDir, "ART", "LETTERS.ANM");
        if (!File.Exists(path))
        {
            path = Path.Combine(gameDir, "ART", "letters.anm");
        }
        if (File.Exists(path))
        {
            // TitleFont::TitleFont: _letters.load("art/letters.anm") sin delta.
            _letters = AnimFile.Load(path, 0);
        }
    }

    public bool IsAvailable => _letters is not null;

    /// <summary>TitleFont::displayString: sombra en modo 2 y letra en modo 3.</summary>
    public void DisplayString(Screen screen, int x, int y, string text)
    {
        if (_letters is null)
        {
            return;
        }
        foreach (char ch in text)
        {
            if (ch == ' ')
            {
                x += 0x12;
                continue;
            }
            int index = ch - 45;
            if (index < 0 || index >= LetterIndex.Length)
            {
                continue;
            }
            int letterId = LetterIndex[index];
            ImageFile shadow = _letters.GetImage(letterId, false);
            ImageFile letter = _letters.GetImage(letterId + 1, false);
            int width = LetterWidth[letterId / 2];
            shadow.DrawAt(screen, x, y, 2, width - 1);
            letter.DrawAt(screen, x, y + 1, 3);
            x += width;
        }
    }
}
