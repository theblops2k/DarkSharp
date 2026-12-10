using System.Text;

namespace Darkseed.Core;

/// <summary>
/// Ventana de recorte de sprites (FUN_1295_1289). El blitter original recorta
/// todo sprite a x in [70, 571) e y in [40, 240) (0x46/0x23B y 0x28/0x5936 en
/// el binario); la imagen de la sala se dibuja en (0x45,0x28) = (69,40), asi
/// que el recorte va 1 px desplazado a la derecha, tal como en el original.
/// </summary>
public readonly record struct ClipRect(int X, int Y, int Width, int Height);

/// <summary>Pantalla indexada 640x350 con el pipeline verificado del motor.</summary>
public sealed class Screen
{
    public const int Width = 640;
    public const int Height = 350;

    // TOSFONT.NSP: 11 es el relleno claro del glifo y 2/4 su sombra.
    private const byte FontFillIndex = 11;

    public byte[] Pixels { get; } = new byte[Width * Height];

    public void Clear(byte color = 0) => Array.Fill(Pixels, color);

    /// <summary>Copia el contenido de otra pantalla (fondo + objetos).</summary>
    public void BlitFrom(Screen source) => source.Pixels.CopyTo(Pixels, 0);

    /// <summary>
    /// Pic::draw(x, y): copia el rectangulo del PIC sin tocar el resto de la
    /// pantalla (el motor original lo usa para las imagenes a pantalla
    /// completa sobre el ultimo frame de la sala).
    /// </summary>
    public void DrawPicture(Picture picture, int x, int y)
    {
        for (int sy = 0; sy < picture.Height; sy++)
        {
            int dy = y + sy;
            if (dy < 0 || dy >= Height) continue;
            for (int sx = 0; sx < picture.Width; sx++)
            {
                int dx = x + sx;
                if (dx < 0 || dx >= Width) continue;
                Pixels[dy * Width + dx] = picture.Pixels[sy * picture.Width + sx];
            }
        }
    }

    /// <summary>
    /// Desplaza un rectangulo hacia arriba y deja el hueco en negro. Es el
    /// scroll de 11 px que hace `FUN_1295_11a5` sobre la consola antes de
    /// imprimir el nombre de la partida o la confirmacion de salida.
    /// </summary>
    public void ScrollUp(int x, int y, int width, int height, int pixels)
    {
        if (pixels <= 0 || width <= 0 || height <= 0)
        {
            return;
        }
        int x0 = Math.Clamp(x, 0, Width);
        int x1 = Math.Clamp(x + width, 0, Width);
        int y0 = Math.Clamp(y, 0, Height);
        int y1 = Math.Clamp(y + height, 0, Height);
        int copy = Math.Min(pixels, y1 - y0);
        for (int sy = y0; sy < y1 - copy; sy++)
        {
            Array.Copy(Pixels, (sy + copy) * Width + x0,
                       Pixels, sy * Width + x0, x1 - x0);
        }
        FillRect(x0, y1 - copy, x1 - x0, copy, 0);
    }

    /// <summary>screen.fillRect: rellena un rectangulo con un color.</summary>
    public void FillRect(int x, int y, int width, int height, byte color)
    {
        for (int sy = y; sy < y + height; sy++)
        {
            if (sy < 0 || sy >= Height) continue;
            int row = sy * Width;
            for (int sx = x; sx < x + width; sx++)
            {
                if (sx < 0 || sx >= Width) continue;
                Pixels[row + sx] = color;
            }
        }
    }

    /// <summary>CFRAME/GFRAME a pantalla completa y luego el PIC de sala en (69,40).</summary>
    public void ComposeRoom(Picture frame, Picture room, int x = RoomDefinition.RoomX,
                            int y = RoomDefinition.RoomY)
    {
        if (frame.Width == Width && frame.Height == Height)
        {
            frame.Pixels.CopyTo(Pixels, 0);
        }
        DrawPicture(room, x, y);
    }

    public void DrawSprite(Sprite sprite, int x, int y,
                           byte transparent = SpriteSet.TransparentIndex,
                           bool flipX = false, ClipRect? clip = null)
    {
        int clipX0 = clip?.X ?? 0;
        int clipY0 = clip?.Y ?? 0;
        int clipX1 = clip is ClipRect c ? c.X + c.Width : Width;
        int clipY1 = clip is ClipRect d ? d.Y + d.Height : Height;
        for (int sy = 0; sy < sprite.Height; sy++)
        {
            int dy = y + sy;
            if (dy < clipY0 || dy >= clipY1) continue;
            for (int sx = 0; sx < sprite.Width; sx++)
            {
                int dx = x + sx;
                if (dx < clipX0 || dx >= clipX1) continue;
                int srcX = flipX ? sprite.Width - 1 - sx : sx;
                byte color = sprite.GetPixel(srcX, sy);
                if (color != transparent)
                {
                    Pixels[dy * Width + dx] = color;
                }
            }
        }
    }

    /// <summary>
    /// Dibujo con escalado por muestreo del vecino mas cercano (FUN_1e10_51cc
    /// escala el sprite a ancho*velocidad/1000, alto*velocidad/1000).
    /// </summary>
    public void DrawSpriteScaled(Sprite sprite, int x, int y, int width, int height,
                                 byte transparent = SpriteSet.TransparentIndex,
                                 bool flipX = false, ClipRect? clip = null)
    {
        if (width <= 0 || height <= 0 || sprite.Width <= 0 || sprite.Height <= 0)
        {
            return;
        }
        int clipX0 = clip?.X ?? 0;
        int clipY0 = clip?.Y ?? 0;
        int clipX1 = clip is ClipRect c ? c.X + c.Width : Width;
        int clipY1 = clip is ClipRect d ? d.Y + d.Height : Height;
        for (int dy = 0; dy < height; dy++)
        {
            int py = y + dy;
            if (py < clipY0 || py >= clipY1) continue;
            int sy = dy * sprite.Height / height;
            for (int dx = 0; dx < width; dx++)
            {
                int px = x + dx;
                if (px < clipX0 || px >= clipX1) continue;
                int sx = dx * sprite.Width / width;
                if (flipX) sx = sprite.Width - 1 - sx;
                byte color = sprite.GetPixel(sx, sy);
                if (color != transparent)
                {
                    Pixels[py * Width + px] = color;
                }
            }
        }
    }

    public int DrawText(Font font, int x, int y, string text)
    {
        foreach (char ch in text)
        {
            if (ch is '\r' or '\n') break;
            int glyph = Font.GlyphIndex(ch);
            if (glyph < 0)
            {
                x += Font.SpaceAdvance;
                continue;
            }
            DrawSprite(font.Set.Sprites[glyph], x, y);
            x += font.Set.Sprites[glyph].Width + 1;
        }
        return x;
    }

    /// <summary>
    /// Texto con la fuente original recoloreada sin tocar la forma de los
    /// glifos: el relleno claro (índice 11 de TOSFONT.NSP) usa
    /// <paramref name="light"/> y la sombra (índices 2/4) usa
    /// <paramref name="shadow"/>. El índice 15 sigue siendo transparente.
    /// Sirve para separar visualmente dos datos con la misma tipografía
    /// (por ejemplo, la hora interna del juego y la hora real del guardado).
    /// </summary>
    public int DrawTextTinted(Font font, int x, int y, string text,
                              byte light, byte shadow)
    {
        foreach (char ch in text)
        {
            if (ch is '\r' or '\n') break;
            int glyph = Font.GlyphIndex(ch);
            if (glyph < 0)
            {
                x += Font.SpaceAdvance;
                continue;
            }
            Sprite sprite = font.Set.Sprites[glyph];
            DrawSpriteTinted(sprite, x, y, light, shadow);
            x += sprite.Width + 1;
        }
        return x;
    }

    private void DrawSpriteTinted(Sprite sprite, int x, int y,
                                  byte light, byte shadow)
    {
        for (int sy = 0; sy < sprite.Height; sy++)
        {
            int dy = y + sy;
            if (dy < 0 || dy >= Height) continue;
            for (int sx = 0; sx < sprite.Width; sx++)
            {
                int dx = x + sx;
                if (dx < 0 || dx >= Width) continue;
                byte color = sprite.GetPixel(sx, sy);
                if (color == SpriteSet.TransparentIndex) continue;
                Pixels[dy * Width + dx] =
                    color == FontFillIndex ? light : shadow;
            }
        }
    }

    /// <summary>
    /// Trama de tablero de ajedrez: pinta uno de cada dos píxeles con
    /// <paramref name="color"/>. Sirve para atenuar el fondo del menú sin
    /// salir de la paleta indexada de 16 colores.
    /// </summary>
    public void DitherRect(int x, int y, int width, int height, byte color,
                           int phase = 0)
    {
        for (int sy = y; sy < y + height; sy++)
        {
            if (sy < 0 || sy >= Height) continue;
            int row = sy * Width;
            for (int sx = x; sx < x + width; sx++)
            {
                if (sx < 0 || sx >= Width) continue;
                if (((sx + sy + phase) & 1) == 0)
                {
                    Pixels[row + sx] = color;
                }
            }
        }
    }

    /// <summary>Ancho en píxeles de un texto con la fuente original.</summary>
    public int MeasureText(Font font, string text)
    {
        int width = 0;
        foreach (char ch in text)
        {
            if (ch is '\r' or '\n') break;
            width += font.Advance(ch);
        }
        return width;
    }

    /// <summary>
    /// Texto con la fuente original escalado por un entero (2 = títulos).
    /// Mantiene el avance proporcional de cada glifo.
    /// </summary>
    public int DrawTextScaled(Font font, int x, int y, string text, int scale)
    {
        if (scale < 1) scale = 1;
        foreach (char ch in text)
        {
            if (ch is '\r' or '\n') break;
            int glyph = Font.GlyphIndex(ch);
            if (glyph < 0)
            {
                x += Font.SpaceAdvance * scale;
                continue;
            }
            Sprite sprite = font.Set.Sprites[glyph];
            DrawSpriteScaled(sprite, x, y, sprite.Width * scale,
                             sprite.Height * scale);
            x += (sprite.Width + 1) * scale;
        }
        return x;
    }

    /// <summary>Rectangulo de depuracion (1 pixel).</summary>
    public void DrawRect(int x, int y, int width, int height, byte color)
    {
        for (int i = 0; i < width; i++)
        {
            SetPixel(x + i, y, color);
            SetPixel(x + i, y + height - 1, color);
        }
        for (int i = 0; i < height; i++)
        {
            SetPixel(x, y + i, color);
            SetPixel(x + width - 1, y + i, color);
        }
    }

    private void SetPixel(int x, int y, byte color)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
        {
            return;
        }
        Pixels[y * Width + x] = color;
    }

    /// <summary>Layout de FUN_1e10_0cfa: corta solo en espacio o '+'.</summary>
    public int DrawTextWrapped(Font font, int x, int y, int right, string text)
    {
        int startX = x;
        int i = 0;
        while (i < text.Length)
        {
            char ch = text[i];
            if (ch is '\r' or '\n' or '*') break;

            while (i < text.Length && text[i] is ' ' or '+')
            {
                if (x < right - Font.SpaceAdvance)
                {
                    x += Font.SpaceAdvance;
                }
                i++;
            }
            if (i >= text.Length || text[i] is '\r' or '\n' or '*') break;

            int wordStart = i;
            int width = 0;
            while (i < text.Length && text[i] is not (' ' or '+' or '\r' or '\n' or '*'))
            {
                width += font.Advance(text[i]);
                i++;
            }

            if (x + width > right)
            {
                x = startX;
                y += Font.LineHeight;
            }

            for (int j = wordStart; j < i; j++)
            {
                int glyph = Font.GlyphIndex(text[j]);
                if (glyph < 0)
                {
                    x += Font.SpaceAdvance;
                    continue;
                }
                DrawSprite(font.Set.Sprites[glyph], x, y);
                x += font.Set.Sprites[glyph].Width + 1;
            }
        }
        return y + Font.LineHeight;
    }

    /// <summary>
    /// Dibuja una pagina de 4 lineas; devuelve el total de lineas y paginas.
    /// </summary>
    public int DrawTextPage(Font font, int x, int y, int right, string text,
                            int page, out int pages)
    {
        List<string> lines = TextLayout.Wrap(font, text, right - x);
        pages = Math.Max(1, (lines.Count + TextLayout.LinesPerPage - 1) /
                            TextLayout.LinesPerPage);
        int start = Math.Clamp(page, 0, pages - 1) * TextLayout.LinesPerPage;
        for (int i = 0; i < TextLayout.LinesPerPage && start + i < lines.Count; i++)
        {
            DrawText(font, x, y + i * Font.LineHeight, lines[start + i]);
        }
        return lines.Count;
    }

    /// <summary>Elige PNG o PPM segun la extension del destino.</summary>
    public void SaveImage(string path, Palette palette)
    {
        if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            PngWriter.Save(path, this, palette);
            return;
        }
        SavePpm(path, palette);
    }

    public void SavePpm(string path, Palette palette)
    {
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        writer.Write(Encoding.ASCII.GetBytes($"P6\n{Width} {Height}\n255\n"));
        foreach (byte index in Pixels)
        {
            Rgb rgb = palette[index];
            writer.Write(rgb.R);
            writer.Write(rgb.G);
            writer.Write(rgb.B);
        }
    }

    /// <summary>FNV-1a 64 de los indices: permite comparar con el decoder C.</summary>
    public ulong Checksum()
    {
        ulong hash = 14695981039346656037UL;
        foreach (byte value in Pixels)
        {
            hash ^= value;
            hash *= 1099511628211UL;
        }
        return hash;
    }
}
