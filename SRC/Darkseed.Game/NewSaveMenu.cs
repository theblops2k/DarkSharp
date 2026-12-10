using System.Globalization;
using System.Numerics;
using Darkseed.Core;
using Raylib_cs;

namespace Darkseed.Game;

/// <summary>
/// Menú guardar/cargar alternativo (`NewSaveGameStyle=T`). Sustituye el menú
/// clásico por un diálogo por ranuras dentro de los 640x350 originales: usa
/// TOSFONT.NSP, la paleta del menú (CLADY.PAL/GLADY.PAL) y el arte CLADY.PIC.
/// No se escribe ningún nombre: las ranuras nuevas se guardan como SLOT1..SLOT8.
/// </summary>
internal sealed partial class Game
{
    private enum NewSavePane
    {
        Load,
        Save,
    }

    private readonly record struct NewMenuRect(int X, int Y, int W, int H)
    {
        public bool Contains(int x, int y) =>
            x >= X && x < X + W && y >= Y && y < Y + H;
    }

    private sealed record NewSaveEntry(
        string Name, int Day, int Time, int Room, DateTime Modified);

    private readonly record struct NewMenuColors(
        byte Shadow, byte Fill, byte Card, byte CardHover, byte Line,
        byte Accent, byte Text, byte Dim, byte Warm, byte WarmShadow);

    // Panel y rejilla. 8 ranuras en 2 columnas x 4 filas, como las 8 filas del
    // menú clásico. Cada tarjeta tiene cuatro líneas: nombre, día/hora del
    // juego, fecha/hora real del guardado y sala.
    private const int NewPanelX = 44;
    private const int NewPanelY = 16;
    private const int NewPanelW = 552;
    private const int NewPanelH = 318;
    private const int NewSideX = 60;
    private const int NewSideY = 84;
    private const int NewSideW = 118;
    private const int NewSideH = 34;
    private const int NewSideGap = 8;
    private const int NewSideDividerX = 187;
    private const int NewGridX = 196;
    private const int NewGridY = 80;
    private const int NewCardW = 188;
    private const int NewCardH = 54;
    private const int NewCardGapX = 10;
    private const int NewCardStepY = 58;
    private const int NewCardPadX = 8;
    private const int NewSlotsPerPage = 8;

    private NewSavePane _newPane = NewSavePane.Load;
    private int _newPage;
    private int _newConfirmSlot = -1;
    private string _newStatus = "";
    private double _newStatusUntil;
    private readonly List<NewSaveEntry> _newSaves = [];

    private static NewMenuRect NewSideRect(int index) =>
        new(NewSideX, NewSideY + index * (NewSideH + NewSideGap),
            NewSideW, NewSideH);

    private static NewMenuRect NewCardRect(int index) =>
        new(NewGridX + (index % 2) * (NewCardW + NewCardGapX),
            NewGridY + (index / 2) * NewCardStepY, NewCardW, NewCardH);

    private static NewMenuRect NewPrevRect => new(524, 46, 26, 16);
    private static NewMenuRect NewNextRect => new(554, 46, 26, 16);
    private static NewMenuRect NewDialogCard => new(150, 112, 340, 136);
    private static NewMenuRect NewDialogYes => new(176, 198, 110, 30);
    private static NewMenuRect NewDialogNo => new(354, 198, 110, 30);

    private static int NewPageCount(int count) =>
        Math.Max(1, (count + NewSlotsPerPage - 1) / NewSlotsPerPage);

    private void ResetNewSaveMenu(bool refresh)
    {
        _newPane = NewSavePane.Load;
        _newPage = 0;
        _newStatus = "";
        _newStatusUntil = 0;
        _pendingSaveName = "";
        _newConfirmSlot = -1;
        if (refresh)
        {
            RefreshNewSaves();
        }
    }

    /// <summary>
    /// Enumera `*.SAV` y lee solo la cabecera necesaria (día, hora, sala) para
    /// las tarjetas. Se hace al abrir el menú y tras guardar, nunca por frame.
    /// </summary>
    private void RefreshNewSaves()
    {
        _newSaves.Clear();
        try
        {
            Directory.CreateDirectory(SaveDirectory);
            var files = Directory.EnumerateFiles(SaveDirectory, "*.SAV")
                .Select(path => new FileInfo(path))
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .Take(60)
                .ToList();
            foreach (FileInfo file in files)
            {
                string name = Path.GetFileNameWithoutExtension(file.Name);
                if (name.Length == 0)
                {
                    continue;
                }
                int day = 1;
                int time = 0;
                int room = 0;
                try
                {
                    GameState state = GameState.LoadSav(file.FullName);
                    day = state.Day;
                    time = state.TimeInSeconds;
                    room = state.Room;
                }
                catch (Exception error) when (
                    error is IOException or InvalidDataException or
                    UnauthorizedAccessException)
                {
                    // Un SAV corrupto se lista igualmente; solo pierde metadatos.
                }
                _newSaves.Add(new NewSaveEntry(
                    name, day, time, room, file.LastWriteTime));
            }
            _newPage = Math.Clamp(_newPage, 0, NewPageCount(_newSaves.Count) - 1);
        }
        catch (Exception error) when (
            error is IOException or UnauthorizedAccessException)
        {
            Log($"menu nuevo: no se pudo listar {SaveDirectory}: {error.Message}");
        }
    }

    private NewSaveEntry? FindNewSave(string name) =>
        _newSaves.FirstOrDefault(entry =>
            entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private NewSaveEntry? GetNewSlot(string name)
    {
        NewSaveEntry? cached = FindNewSave(name);
        if (cached is not null)
        {
            return cached;
        }
        string path = SavePath(name);
        if (!File.Exists(path))
        {
            return null;
        }
        try
        {
            GameState state = GameState.LoadSav(path);
            return new NewSaveEntry(name, state.Day, state.TimeInSeconds,
                                    state.Room, File.GetLastWriteTime(path));
        }
        catch (Exception error) when (
            error is IOException or InvalidDataException or
            UnauthorizedAccessException)
        {
            return new NewSaveEntry(name, 1, 0, 0, File.GetLastWriteTime(path));
        }
    }

    private void UpdateNewSaveMenu()
    {
        if (_menuMusicFading && !_music.IsFading)
        {
            _menuMusicFading = false;
        }

        double now = _clock.Elapsed.TotalSeconds;
        if (_newStatusUntil > 0 && now >= _newStatusUntil)
        {
            _newStatus = "";
            _newStatusUntil = 0;
        }

        if (_debugClicks.Count > 0 && now >= _nextDebugClick)
        {
            (int cx, int cy) = _debugClicks[0];
            _debugClicks.RemoveAt(0);
            _nextDebugClick = now + 1.0;
            Log($"debug clic menu nuevo ({cx},{cy}) modo={_menuMode}");
            HandleNewSaveMenuClick(cx, cy);
            if (_menuMode == MenuMode.None)
            {
                return;
            }
        }

        Vector2 mouse = MouseGame();
        int x = (int)mouse.X;
        int y = (int)mouse.Y;
        if (Raylib.IsMouseButtonPressed(MouseButton.Left))
        {
            HandleNewSaveMenuClick(x, y);
            if (_menuMode == MenuMode.None)
            {
                return;
            }
        }

        UpdateNewSaveMenuKeys();
        if (_menuMode == MenuMode.None)
        {
            return;
        }
        ComposeNewSaveMenu(x, y);
    }

    private void UpdateNewSaveMenuKeys()
    {
        double now = _clock.Elapsed.TotalSeconds;

        if (_menuMode is MenuMode.Overwrite or MenuMode.Quit)
        {
            bool debugConfirm = _debugConfirm && _debugConfirmAt >= 0 &&
                                now >= _debugConfirmAt;
            bool yes = debugConfirm ||
                       Raylib.IsKeyPressed(KeyboardKey.Y) ||
                       Raylib.IsKeyPressed(KeyboardKey.S) ||
                       Raylib.IsKeyPressed(KeyboardKey.Enter);
            bool no = Raylib.IsKeyPressed(KeyboardKey.N) ||
                      Raylib.IsKeyPressed(KeyboardKey.Escape);
            if (yes)
            {
                _debugConfirmAt = -1;
                if (_menuMode == MenuMode.Overwrite)
                {
                    ConfirmNewSave();
                }
                else
                {
                    _quitGame = true;
                    CloseMenu(false);
                }
            }
            else if (no)
            {
                _debugConfirmAt = -1;
                _menuMode = MenuMode.Main;
                _pendingSaveName = "";
            }
            return;
        }

        if (!Raylib.IsKeyPressed(KeyboardKey.Escape))
        {
            return;
        }
        if (_newPane == NewSavePane.Save)
        {
            _newPane = NewSavePane.Load;
            _newPage = 0;
            _newStatus = "";
        }
        else
        {
            CloseMenu();
        }
    }

    private void HandleNewSaveMenuClick(int x, int y)
    {
        if (_menuMode == MenuMode.Overwrite)
        {
            if (NewDialogYes.Contains(x, y))
            {
                ConfirmNewSave();
            }
            else if (NewDialogNo.Contains(x, y))
            {
                _menuMode = MenuMode.Main;
                _pendingSaveName = "";
            }
            return;
        }

        if (_menuMode == MenuMode.Quit)
        {
            if (NewDialogYes.Contains(x, y))
            {
                _quitGame = true;
                CloseMenu(false);
            }
            else if (NewDialogNo.Contains(x, y))
            {
                _menuMode = MenuMode.Main;
            }
            return;
        }

        if (_menuMode != MenuMode.Main)
        {
            return;
        }

        for (int i = 0; i < 5; i++)
        {
            if (!NewSideRect(i).Contains(x, y))
            {
                continue;
            }
            switch (i)
            {
                case 0:
                    _newPane = NewSavePane.Load;
                    _newPage = 0;
                    _newStatus = "";
                    break;
                case 1:
                    _newPane = NewSavePane.Save;
                    _newPage = 0;
                    _newStatus = "";
                    break;
                case 2:
                    ToggleSound();
                    _newStatus = _soundsOn
                        ? _newTexts.SoundOn
                        : _newTexts.SoundOff;
                    _newStatusUntil = _clock.Elapsed.TotalSeconds + 2.5;
                    break;
                case 3:
                    CloseMenu();
                    break;
                case 4:
                    _menuMode = MenuMode.Quit;
                    _pendingSaveName = "";
                    break;
            }
            return;
        }

        if (_newPane == NewSavePane.Load)
        {
            if (_newSaves.Count <= NewSlotsPerPage)
            {
                // Sin paginación no hay flechas activas.
            }
            else if (NewPrevRect.Contains(x, y))
            {
                if (_newPage > 0)
                {
                    _newPage--;
                }
                return;
            }
            else if (NewNextRect.Contains(x, y))
            {
                if (_newPage + 1 < NewPageCount(_newSaves.Count))
                {
                    _newPage++;
                }
                return;
            }

            int card = NewCardIndexAt(x, y);
            if (card < 0)
            {
                return;
            }
            int index = _newPage * NewSlotsPerPage + card;
            if (index >= _newSaves.Count)
            {
                return;
            }
            LoadNewSave(_newSaves[index]);
            return;
        }

        int slot = NewCardIndexAt(x, y);
        if (slot >= 0)
        {
            ClickNewSaveSlot(slot);
        }
    }

    private static int NewCardIndexAt(int x, int y)
    {
        for (int i = 0; i < NewSlotsPerPage; i++)
        {
            if (NewCardRect(i).Contains(x, y))
            {
                return i;
            }
        }
        return -1;
    }

    private void LoadNewSave(NewSaveEntry entry)
    {
        if (!LoadGameFile(entry.Name))
        {
            _newPane = NewSavePane.Load;
            _newStatus = _newTexts.LoadFailed;
            _newStatusUntil = _clock.Elapsed.TotalSeconds + 3.5;
            _menuMode = MenuMode.Main;
        }
    }

    private void ClickNewSaveSlot(int slot)
    {
        string name = "SLOT" + (slot + 1);
        if (GetNewSlot(name) is not null)
        {
            _menuMode = MenuMode.Overwrite;
            _pendingSaveName = name;
            _newConfirmSlot = slot;
            _debugConfirmAt = _clock.Elapsed.TotalSeconds + 0.5;
            return;
        }
        DoNewSave(name);
    }

    private void ConfirmNewSave()
    {
        string name = _pendingSaveName;
        _pendingSaveName = "";
        _newConfirmSlot = -1;
        _debugConfirmAt = -1;
        DoNewSave(name);
    }

    private void DoNewSave(string name)
    {
        bool saved = SaveGameFile(name, menuFeedback: false);
        _menuMode = MenuMode.Main;
        _newPane = NewSavePane.Save;
        _newPage = 0;
        _menuStatus = "";
        _newStatus = saved ? _newTexts.Saved : _newTexts.SaveFailed;
        _newStatusUntil = _clock.Elapsed.TotalSeconds + 3.5;
        if (saved)
        {
            RefreshNewSaves();
        }
        Log($"menu nuevo: {(saved ? "guardado" : "error")} {name}");
    }

    private void ComposeNewSaveMenu(int mouseX, int mouseY)
    {
        var screen = new Screen();
        screen.Clear(0);
        if (_menuBack is not null)
        {
            // Transición natural: el frame de la sala se atenúa al 50 % con un
            // tablero y el panel se dibuja encima, como una capa nativa.
            screen.BlitFrom(_menuBack);
            screen.DitherRect(0, 0, Screen.Width, Screen.Height, 0);
        }
        else if (_menuPicture is not null)
        {
            // CLADY.PIC/GLADY.PIC en su posición original (0x45,0x28), como el
            // menú clásico.
            screen.DrawPicture(_menuPicture, 0x45, 0x28);
        }

        NewMenuColors colors = BuildNewMenuColors(_menuPalette ?? _palette);
        DrawNewPanel(screen, colors);
        DrawNewHeader(screen, colors, mouseX, mouseY);
        DrawNewSidebar(screen, colors, mouseX, mouseY);
        if (_newPane == NewSavePane.Load)
        {
            DrawNewLoadPane(screen, colors, mouseX, mouseY);
        }
        else
        {
            DrawNewSavePane(screen, colors, mouseX, mouseY);
        }
        DrawNewFooter(screen, colors);

        if (_menuMode == MenuMode.Overwrite)
        {
            string slot = _newConfirmSlot >= 0
                ? $"{_newTexts.Slot} {_newConfirmSlot + 1}"
                : _pendingSaveName;
            DrawNewDialog(screen, colors, mouseX, mouseY,
                          _newTexts.OverwriteTitle, slot,
                          _newTexts.OverwriteBody);
        }
        else if (_menuMode == MenuMode.Quit)
        {
            DrawNewDialog(screen, colors, mouseX, mouseY,
                          _newTexts.QuitTitle, "",
                          _newTexts.QuitBody);
        }

        _screen = screen;
        DrawCursor(mouseX, mouseY);
    }

    private static void DrawNewPanel(Screen screen, NewMenuColors colors)
    {
        // Sombra proyectada, borde de acento, relleno y un segundo marco
        // interior de 1 px que da profundidad al panel.
        FillNewOctagon(screen, NewPanelX + 4, NewPanelY + 4,
                       NewPanelW, NewPanelH, 8, colors.Shadow);
        FillNewOctagon(screen, NewPanelX, NewPanelY,
                       NewPanelW, NewPanelH, 8, colors.Accent);
        FillNewOctagon(screen, NewPanelX + 1, NewPanelY + 1,
                       NewPanelW - 2, NewPanelH - 2, 7, colors.Fill);
        screen.DrawRect(NewPanelX + 4, NewPanelY + 4,
                        NewPanelW - 8, NewPanelH - 8, colors.Line);
    }

    private void DrawNewHeader(Screen screen, NewMenuColors colors,
                               int mouseX, int mouseY)
    {
        screen.DrawText(_dialogFont, 60, 26, _newTexts.Brand);
        string title = _newPane == NewSavePane.Load
            ? _newTexts.LoadTitle
            : _newTexts.SaveTitle;
        screen.DrawTextScaled(_dialogFont, 60, 38, title, 2);
        screen.FillRect(60, 62, 270, 2, colors.Accent);
        screen.FillRect(60, 65, 524, 1, colors.Line);
        DrawNewHeaderInfo(screen, colors, mouseX, mouseY);
    }

    /// <summary>
    /// Información contextual de la cabecera: número de partidas (o ranuras)
    /// y, si hay más de una página, el indicador y las flechas de paginación.
    /// </summary>
    private void DrawNewHeaderInfo(Screen screen, NewMenuColors colors,
                                   int mouseX, int mouseY)
    {
        string info;
        if (_newPane == NewSavePane.Load)
        {
            if (_newSaves.Count == 0)
            {
                return;
            }
            info = $"{_newSaves.Count} {_newTexts.Saves}";
        }
        else
        {
            info = $"{NewSlotsPerPage} {_newTexts.Slots}";
        }

        int pages = NewPageCount(_newSaves.Count);
        bool paged = _newPane == NewSavePane.Load &&
                     _newSaves.Count > NewSlotsPerPage;
        if (paged)
        {
            info += $"   {_newTexts.Page} {_newPage + 1} " +
                    $"{_newTexts.Of} {pages}";
        }
        int x = NewPanelX + NewPanelW - 12 -
                screen.MeasureText(_dialogFont, info);
        screen.DrawTextTinted(_dialogFont, x, 28, info, colors.Dim, colors.Line);

        if (!paged)
        {
            return;
        }
        NewMenuRect prev = NewPrevRect;
        NewMenuRect next = NewNextRect;
        DrawNewArrowButton(screen, prev, left: true, colors,
                           enabled: _newPage > 0,
                           hover: prev.Contains(mouseX, mouseY));
        DrawNewArrowButton(screen, next, left: false, colors,
                           enabled: _newPage + 1 < pages,
                           hover: next.Contains(mouseX, mouseY));
    }

    private void DrawNewSidebar(Screen screen, NewMenuColors colors,
                                int mouseX, int mouseY)
    {
        screen.FillRect(NewSideDividerX, 76, 1, 232, colors.Line);
        string[] labels =
        [
            _newTexts.Load,
            _newTexts.Save,
            _soundsOn ? _newTexts.SoundOn : _newTexts.SoundOff,
            _newTexts.Resume,
            _newTexts.Quit,
        ];
        for (int i = 0; i < labels.Length; i++)
        {
            NewMenuRect rect = NewSideRect(i);
            bool active = (_newPane == NewSavePane.Load && i == 0) ||
                          (_newPane == NewSavePane.Save && i == 1);
            bool hover = rect.Contains(mouseX, mouseY);
            DrawNewButton(screen, rect, labels[i], colors, active, hover);
        }
    }

    private void DrawNewLoadPane(Screen screen, NewMenuColors colors,
                                 int mouseX, int mouseY)
    {
        if (_newSaves.Count == 0)
        {
            string text = _newTexts.NoSaves;
            int x = NewGridX + (386 - screen.MeasureText(_dialogFont, text)) / 2;
            screen.DrawTextTinted(_dialogFont, x, 160, text,
                                  colors.Dim, colors.Line);
            return;
        }

        for (int i = 0; i < NewSlotsPerPage; i++)
        {
            int index = _newPage * NewSlotsPerPage + i;
            if (index >= _newSaves.Count)
            {
                break;
            }
            NewSaveEntry entry = _newSaves[index];
            NewMenuRect rect = NewCardRect(i);
            DrawNewCard(screen, rect, entry, colors,
                        rect.Contains(mouseX, mouseY));
        }
    }

    private void DrawNewSavePane(Screen screen, NewMenuColors colors,
                                 int mouseX, int mouseY)
    {
        for (int i = 0; i < NewSlotsPerPage; i++)
        {
            string name = "SLOT" + (i + 1);
            NewSaveEntry? entry = GetNewSlot(name);
            NewMenuRect rect = NewCardRect(i);
            DrawNewSlotCard(screen, rect, i + 1, entry, colors,
                            rect.Contains(mouseX, mouseY));
        }
    }

    private void DrawNewFooter(Screen screen, NewMenuColors colors)
    {
        screen.FillRect(NewGridX, 314, 388, 1, colors.Line);
        string status = _newStatus.Length > 0 ? _newStatus : _menuStatus;
        if (status.Length > 0)
        {
            screen.FillRect(NewGridX, 322, 2, 2, colors.Accent);
            screen.DrawText(_dialogFont, NewGridX + 8, 318, status);
        }
        string hint = _newTexts.Hint;
        int hintX = 584 - screen.MeasureText(_dialogFont, hint);
        screen.DrawTextTinted(_dialogFont, hintX, 318, hint,
                              colors.Dim, colors.Line);
    }

    private void DrawNewCard(Screen screen, NewMenuRect rect,
                             NewSaveEntry entry, NewMenuColors colors, bool hover)
    {
        DrawNewCardFrame(screen, rect, colors, hover);
        DrawNewCardTitle(screen, rect, entry.Name, entry.Day, colors);
        DrawNewTimes(screen, rect, entry, colors);
        screen.DrawText(_dialogFont, rect.X + NewCardPadX, rect.Y + 38,
                        RoomNames.Short(entry.Room, _spanish));
    }

    private void DrawNewSlotCard(Screen screen, NewMenuRect rect, int slot,
                                 NewSaveEntry? entry, NewMenuColors colors,
                                 bool hover)
    {
        DrawNewCardFrame(screen, rect, colors, hover);
        DrawNewCardTitle(screen, rect, $"{_newTexts.Slot} {slot}",
                         entry?.Day ?? 0, colors);
        if (entry is null)
        {
            screen.DrawTextTinted(_dialogFont, rect.X + NewCardPadX,
                                  rect.Y + 16, _newTexts.Empty,
                                  colors.Dim, colors.Line);
            screen.DrawTextTinted(_dialogFont, rect.X + NewCardPadX,
                                  rect.Y + 27, _newTexts.EmptyHint,
                                  colors.Line, colors.Shadow);
            return;
        }
        DrawNewTimes(screen, rect, entry, colors);
        screen.DrawText(_dialogFont, rect.X + NewCardPadX, rect.Y + 38,
                        RoomNames.Short(entry.Room, _spanish));
    }

    /// <summary>
    /// Primera línea de la tarjeta: nombre a la izquierda y día del juego a la
    /// derecha. Si el nombre no cabe, se recorta con dos puntos para no invadir
    /// la insignia del día ni salirse de la tarjeta.
    /// </summary>
    private void DrawNewCardTitle(Screen screen, NewMenuRect rect, string title,
                                  int day, NewMenuColors colors)
    {
        string badge = day > 0 ? $"{_newTexts.Day} {day}" : "";
        int badgeWidth = badge.Length > 0
            ? screen.MeasureText(_dialogFont, badge)
            : 0;
        int maxTitle = rect.W - 2 * NewCardPadX -
                       (badgeWidth > 0 ? badgeWidth + 10 : 0);
        string fitted = FitNewText(screen, title, maxTitle);
        screen.DrawText(_dialogFont, rect.X + NewCardPadX, rect.Y + 5, fitted);
        if (badge.Length > 0)
        {
            int x = rect.X + rect.W - NewCardPadX - badgeWidth;
            screen.DrawTextTinted(_dialogFont, x, rect.Y + 5, badge,
                                  colors.Dim, colors.Line);
        }
    }

    /// <summary>
    /// Hora interna del juego (gris, secundaria) y hora real del guardado
    /// (cálida, destacada). El formato real es dd.MM.yyyy HH:mm y no depende
    /// de la cultura del sistema.
    /// </summary>
    private void DrawNewTimes(Screen screen, NewMenuRect rect,
                              NewSaveEntry entry, NewMenuColors colors)
    {
        int minutes = Math.Max(0, entry.Time) / 60;
        int hour = (minutes / 60) % 24;
        int minute = minutes % 60;
        string game = $"{_newTexts.Game} {hour:00}:{minute:00}";
        screen.DrawTextTinted(_dialogFont, rect.X + NewCardPadX, rect.Y + 16,
                              game, colors.Dim, colors.Line);

        string real = $"{_newTexts.Real} {NewSaveRealTime(entry)}";
        screen.DrawTextTinted(_dialogFont, rect.X + NewCardPadX, rect.Y + 27,
                              real, colors.Warm, colors.WarmShadow);
    }

    private static string NewSaveRealTime(NewSaveEntry entry) =>
        entry.Modified.ToString("dd.MM.yyyy HH:mm",
                                CultureInfo.InvariantCulture);

    private string FitNewText(Screen screen, string text, int maxWidth)
    {
        if (maxWidth <= 0)
        {
            return "";
        }
        if (screen.MeasureText(_dialogFont, text) <= maxWidth)
        {
            return text;
        }
        string cut = text;
        while (cut.Length > 0 &&
               screen.MeasureText(_dialogFont, cut + "..") > maxWidth)
        {
            cut = cut[..^1];
        }
        return cut.Length > 0 ? cut + ".." : "";
    }

    private static void DrawNewCardFrame(Screen screen, NewMenuRect rect,
                                         NewMenuColors colors, bool hover)
    {
        screen.FillRect(rect.X, rect.Y, rect.W, rect.H,
                        hover ? colors.CardHover : colors.Card);
        screen.DrawRect(rect.X, rect.Y, rect.W, rect.H,
                        hover ? colors.Accent : colors.Line);
        if (hover)
        {
            screen.FillRect(rect.X, rect.Y, 3, rect.H, colors.Accent);
        }
    }

    private void DrawNewButton(Screen screen, NewMenuRect rect, string label,
                               NewMenuColors colors, bool active, bool hover)
    {
        screen.FillRect(rect.X, rect.Y, rect.W, rect.H,
                        active || hover ? colors.CardHover : colors.Card);
        screen.DrawRect(rect.X, rect.Y, rect.W, rect.H,
                        active || hover ? colors.Accent : colors.Line);
        if (active)
        {
            screen.FillRect(rect.X, rect.Y, 3, rect.H, colors.Accent);
        }
        int x = rect.X + (rect.W - screen.MeasureText(_dialogFont, label)) / 2;
        int y = rect.Y + (rect.H - 8) / 2;
        screen.DrawText(_dialogFont, x, y, label);
    }

    /// <summary>Flecha de paginación dibujada con píxeles (TOSFONT no tiene &lt; ni &gt;).</summary>
    private static void DrawNewArrowButton(Screen screen, NewMenuRect rect,
                                           bool left, NewMenuColors colors,
                                           bool enabled, bool hover)
    {
        screen.FillRect(rect.X, rect.Y, rect.W, rect.H,
                        enabled && hover ? colors.CardHover : colors.Fill);
        screen.DrawRect(rect.X, rect.Y, rect.W, rect.H,
                        enabled && hover ? colors.Accent : colors.Line);
        byte arrow = enabled ? (hover ? colors.Accent : colors.Text)
                             : colors.Line;
        int cx = rect.X + rect.W / 2;
        int cy = rect.Y + rect.H / 2;
        for (int row = -3; row <= 3; row++)
        {
            int width = 4 - Math.Abs(row);
            int x = left ? cx - 2 : cx + 2 - width;
            screen.FillRect(x, cy + row, width, 1, arrow);
        }
    }

    private void DrawNewDialog(Screen screen, NewMenuColors colors,
                               int mouseX, int mouseY, string title,
                               string line1, string line2)
    {
        screen.DitherRect(NewPanelX, NewPanelY, NewPanelW, NewPanelH, 0);
        FillNewOctagon(screen, NewDialogCard.X + 4, NewDialogCard.Y + 4,
                       NewDialogCard.W, NewDialogCard.H, 6, colors.Shadow);
        FillNewOctagon(screen, NewDialogCard.X, NewDialogCard.Y,
                       NewDialogCard.W, NewDialogCard.H, 6, colors.Accent);
        FillNewOctagon(screen, NewDialogCard.X + 1, NewDialogCard.Y + 1,
                       NewDialogCard.W - 2, NewDialogCard.H - 2, 5,
                       colors.Fill);

        screen.DrawTextTinted(_dialogFont, NewDialogCard.X + 16,
                              NewDialogCard.Y + 12, title,
                              colors.Warm, colors.WarmShadow);
        screen.FillRect(NewDialogCard.X + 16, NewDialogCard.Y + 27,
                        NewDialogCard.W - 32, 1, colors.Line);
        if (line1.Length > 0)
        {
            screen.DrawText(_dialogFont, NewDialogCard.X + 16,
                            NewDialogCard.Y + 34, line1);
        }
        if (line2.Length > 0)
        {
            screen.DrawText(_dialogFont, NewDialogCard.X + 16,
                            NewDialogCard.Y + 48, line2);
        }

        DrawNewButton(screen, NewDialogYes, _newTexts.Yes, colors, false,
                      NewDialogYes.Contains(mouseX, mouseY));
        DrawNewButton(screen, NewDialogNo, _newTexts.No, colors, false,
                      NewDialogNo.Contains(mouseX, mouseY));
    }

    /// <summary>
    /// Octágono de esquinas recortadas, el lenguaje visual del original
    /// (marcos de 1 px y esquinas achaflanadas), relleno por franjas.
    /// </summary>
    private static void FillNewOctagon(Screen screen, int x, int y,
                                       int width, int height, int cut,
                                       byte color)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }
        cut = Math.Clamp(cut, 0, Math.Min(width, height) / 2);
        screen.FillRect(x + cut, y, width - 2 * cut, cut, color);
        screen.FillRect(x, y + cut, cut, height - 2 * cut, color);
        screen.FillRect(x + width - cut, y + cut, cut,
                        height - 2 * cut, color);
        screen.FillRect(x + cut, y + height - cut, width - 2 * cut, cut, color);
        screen.FillRect(x + cut, y + cut, width - 2 * cut,
                        height - 2 * cut, color);
    }

    /// <summary>
    /// Elige índices de CLADY.PAL/GLADY.PAL cercanos a los colores del panel.
    /// Si el menú no tiene paleta propia se usan los mismos índices sobre la
    /// paleta de la sala; los valores por defecto son los de CLADY.PAL.
    /// </summary>
    private static NewMenuColors BuildNewMenuColors(Palette palette)
    {
        byte shadow = ClosestNewColor(palette, 0, 0, 0);
        byte fill = ClosestNewColor(palette, 16, 12, 10);
        byte card = ClosestNewColor(palette, 48, 40, 40);
        byte cardHover = ClosestNewColor(palette, 72, 54, 46);
        byte line = ClosestNewColor(palette, 124, 126, 136);
        byte accent = ClosestNewColor(palette, 190, 145, 80);
        byte text = ClosestNewColor(palette, 240, 240, 245);
        byte dim = ClosestNewColor(palette, 150, 152, 165);
        byte warm = ClosestNewColor(palette, 200, 150, 70);
        byte warmShadow = ClosestNewColor(palette, 84, 48, 44);
        return new NewMenuColors(shadow, fill, card, cardHover, line,
                                 accent, text, dim, warm, warmShadow);
    }

    private static byte ClosestNewColor(Palette palette, int r, int g, int b)
    {
        int best = 0;
        int bestDistance = int.MaxValue;
        for (int i = 0; i < Palette.ColorCount; i++)
        {
            Rgb color = palette[i];
            int dr = color.R - r;
            int dg = color.G - g;
            int db = color.B - b;
            int distance = dr * dr + dg * dg + db * db;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }
        return (byte)best;
    }
}
