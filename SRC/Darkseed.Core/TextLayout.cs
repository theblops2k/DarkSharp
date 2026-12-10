using System.Text;

namespace Darkseed.Core;

/// <summary>
/// Reparte el texto en lineas con las mismas reglas de FUN_1e10_0cfa: solo se
/// corta en espacio o '+', midiendo la palabra completa; '\r', '\n' y '*'
/// terminan el parrafo. Cada pagina de dialogo son 4 lineas.
/// </summary>
public static class TextLayout
{
    public const int LinesPerPage = 4;

    /// <summary>
    /// Pagina las lineas como `FUN_1e10_0cfa`: la primera pagina son 4 lineas;
    /// si hay una quinta, el original espera input antes de escribirla. Los
    /// textos actuales de TOSTEXT.BIN no pasan de 4 lineas, pero la rama se
    /// conserva para concatenaciones y textos futuros.
    /// </summary>
    public static List<List<string>> Paginate(Font font, string text, int width)
    {
        List<string> lines = Wrap(font, text, width);
        var pages = new List<List<string>>();
        for (int i = 0; i < lines.Count; i += LinesPerPage)
        {
            pages.Add(lines.GetRange(
                i, Math.Min(LinesPerPage, lines.Count - i)));
        }
        return pages;
    }

    public static List<string> Wrap(Font font, string text, int width)
    {
        var lines = new List<string>();
        var current = new StringBuilder();
        int x = 0;
        int i = 0;

        void Flush()
        {
            string line = current.ToString().TrimEnd();
            if (line.Length > 0)
            {
                lines.Add(line);
            }
            current.Clear();
            x = 0;
        }

        while (i < text.Length)
        {
            char ch = text[i];
            if (ch is '\r' or '\n' or '*')
            {
                Flush();
                i++;
                continue;
            }

            while (i < text.Length && text[i] is ' ' or '+')
            {
                if (x < width - Font.SpaceAdvance)
                {
                    x += Font.SpaceAdvance;
                    if (current.Length > 0)
                    {
                        current.Append(' ');
                    }
                }
                i++;
            }
            if (i >= text.Length || text[i] is '\r' or '\n' or '*')
            {
                continue;
            }

            int wordStart = i;
            int wordWidth = 0;
            while (i < text.Length &&
                   text[i] is not (' ' or '+' or '\r' or '\n' or '*'))
            {
                wordWidth += font.Advance(text[i]);
                i++;
            }

            if (x + wordWidth > width)
            {
                Flush();
            }

            for (int j = wordStart; j < i; j++)
            {
                int glyph = Font.GlyphIndex(text[j]);
                current.Append(text[j]);
                x += glyph >= 0
                    ? font.Set.Sprites[glyph].Width + 1
                    : Font.SpaceAdvance;
            }
        }

        Flush();
        return lines;
    }
}
