namespace Darkseed.Core;

/// <summary>
/// Puente entre las secuencias a pantalla completa y el bucle del juego.
/// Todos los metodos corresponden a llamadas del motor original
/// (`_console->printTosText`, `_sound->isPlayingSpeech`, `advanceAnimationFrame`,
/// `_sound->playMusic`, ...).
/// </summary>
public interface IFullscreenSequenceHost
{
    /// <summary>Sound::isPlayingSpeech().</summary>
    bool IsPlayingSpeech { get; }

    /// <summary>Sound::isPlayingMusic().</summary>
    bool IsPlayingMusic { get; }

    /// <summary>DarkseedEngine::shouldQuit().</summary>
    bool ShouldQuit { get; }

    /// <summary>Console::printTosText: muestra el texto y lanza su voz.</summary>
    void PlaySpeech(int textIndex);

    /// <summary>Sound::resetIndividualSpeech(tosIdx).</summary>
    void ResetSpeech(int textIndex);

    /// <summary>_player->loadAnimations(nsp).</summary>
    void LoadAnimation(string nsp);

    /// <summary>_animIndexTbl[hueco] = 0; contador = frameDuration[0].</summary>
    void ResetAnimationSlot(int slot);

    /// <summary>Animation::advanceAnimationFrame(hueco).</summary>
    void AdvanceAnimationFrame(int slot);

    /// <summary>_animation->_objRestarted.</summary>
    bool ObjRestarted { get; }

    /// <summary>getAnimAt(hueco)._frameNo[_animIndexTbl[hueco]].</summary>
    int AnimationFrameNo(int slot);

    /// <summary>getSpriteAt(indice) del NSP de animacion cargado.</summary>
    Sprite? AnimationSprite(int index);

    /// <summary>Sound::playMusic(MusicId, loop).</summary>
    void PlayMusic(MusicId id, bool loop);

    /// <summary>DarkseedEngine::playSound(sfxId, ...).</summary>
    void PlaySound(int sfxId);

    /// <summary>Sound::stopMusic().</summary>
    void StopMusic();

    /// <summary>_cursor.showCursor(visible).</summary>
    void ShowCursor(bool visible);

    /// <summary>_cutscene.play(id).</summary>
    void PlayCutscene(char id);

    /// <summary>libAnim: _objectVar[49] = 1, _objectVar[62] = 0 y cutscene 'G'.</summary>
    void LibAnimFinished(bool pickingUpReservedBook);

    void Log(string message);
}

/// <summary>
/// Secuencias a pantalla completa de animation.cpp: dCopAnim, sargoAnim,
/// gancAnim, keeperAdmin, stuffPlayer, libAnim y wonGame.
///
/// Todas siguen el mismo patron: muestran un PIC de 245x200 en (0x45,0x28)
/// sobre el ultimo frame de la sala, animan un .NSP encima y van imprimiendo
/// textos de TOSTEXT.BIN (cada uno con su voz) mientras dura la secuencia.
///
/// El motor original ejecuta estos bucles con `wait()` de 16 ms (60 Hz). Aqui
/// se replican con <see cref="Tick"/> cada 16 ms; `waitxticks(n)` equivale a
/// esperar n*16 ms y `delayMillis(n)` a n ms.
/// </summary>
public sealed class FullscreenSequence
{
    public enum Kind
    {
        DCop,
        Sargo,
        Ganc,
        Keeper,
        StuffPlayer,
        LibAnim,
        WonGame,
    }

    private const int PicX = 0x45;   // 69
    private const int PicY = 0x28;   // 40

    // Console::consoleArea = {{0x70, 277}, 416, 51}; las lineas se dibujan de
    // abajo arriba desde y = 0x139 (313) con 11 px de separacion (ConsoleLog).
    private readonly ConsoleLog _console = new();

    private readonly Kind _kind;
    private readonly string _gameDir;
    private readonly IFullscreenSequenceHost _host;
    private readonly TextTable _texts;
    private readonly Font _font;
    private readonly bool _reservedBook;
    private readonly Screen _background = new();

    private Picture? _picture;
    private Palette _palette;
    private ObjectAnimation? _locationAnimation;
    private int _locationIndex;
    private int _locationCountdown;
    private bool _locationRestarted;

    private int _clockMs;
    private long _waitUntil;
    private Action? _endAction;

    private int _lipsIdx;
    private int _dialogIdx;
    private int _counter;
    private bool _toggle;
    private bool _musicStarted;
    private int _state;

    public FullscreenSequence(Kind kind, string gameDir,
                              IFullscreenSequenceHost host, Screen background,
                              bool pickingUpReservedBook = false)
    {
        _kind = kind;
        _gameDir = gameDir;
        _host = host;
        _reservedBook = pickingUpReservedBook;
        Name = kind.ToString();
        _texts = TextTable.LoadFile(Path.Combine(gameDir, "TOSTEXT.BIN"));
        _font = Font.LoadFile(Path.Combine(gameDir, "ROOM", "TOSFONT.NSP"));
        _palette = Palette.FromColors(new Rgb[Palette.ColorCount]);
        _background.BlitFrom(background);

        LoadArt(gameDir);
        Initialize();
    }

    public string Name { get; }

    /// <summary>Pantalla indexada que dibuja la secuencia (PIC + sprites + texto).</summary>
    public Screen Frame { get; } = new();

    /// <summary>Pal::installPalette de showFullscreenPic: paleta del PIC.</summary>
    public Palette Palette => _palette;

    public bool Finished { get; private set; }

    /// <summary>
    /// wonGame termina con wonpic.pic en pantalla y sin removeFullscreenPic:
    /// el original se queda ahi hasta que se cierra el juego.
    /// </summary>
    public bool HoldFrame { get; private set; }

    /// <summary>Secuencia que continua al terminar (gancAnim -> stuffPlayer).</summary>
    public Kind? Next { get; private set; }

    /// <summary>Color de la paleta efectiva (sin fundidos: el PIC manda).</summary>
    public Rgb Color(int index) => _palette[index];

    // ------------------------------------------------------------------
    // Listas de bocas/ojos de animation.cpp (indices de sprite del .NSP).
    // ------------------------------------------------------------------

    private static readonly byte[] DcopList =
    [
        0, 1, 2, 3, 2, 1, 2, 3, 2, 1, 0, 1, 2, 3, 2, 3,
        2, 3, 2, 1, 0, 1, 2, 1, 2, 1, 2, 3, 2, 1, 0, 1,
        2, 3, 2, 1, 2, 3, 2, 1, 0, 1, 2, 3, 2, 3, 2, 3,
        2, 1, 0, 1, 2, 1, 2, 1, 2, 3, 2, 1, 0, 1, 2, 1,
        2, 1, 2, 3, 2, 1, 0, 1, 2, 3, 2, 3, 2, 3, 2, 1,
        0, 1, 2, 1, 2, 1, 2, 3, 2, 1, 0, 1, 2, 1, 2, 1,
        2, 3, 2, 1,
    ];

    private static readonly byte[] SargoList =
    [
        0, 1, 2, 3, 4, 3, 2, 1, 0, 1, 0, 1, 2, 3, 2, 3,
        2, 3, 2, 1, 0, 1, 2, 3, 4, 3, 4, 3, 2, 1, 0, 1,
        2, 3, 4, 3, 2, 1, 0, 1, 0, 1, 2, 3, 2, 3, 2, 3,
        2, 1, 0, 1, 2, 3, 2, 1, 0, 4, 3, 2, 1, 1, 2, 3,
        4, 3, 2, 1, 0, 1, 0, 1, 2, 3, 2, 3, 2, 3, 2, 1,
        2, 1, 0, 0, 1, 2, 3, 2, 1, 0, 1, 2, 3, 4, 3, 2,
        3, 2, 1, 1,
    ];

    private static readonly byte[] KeeperList =
    [
        10, 11, 12, 13, 12, 12, 13, 10, 11, 10, 10, 11, 12, 13, 12, 12,
        13, 10, 11, 10, 10, 10, 11, 11, 12, 12, 11, 12, 12, 13, 12, 12,
        12, 13, 13, 12, 13, 12, 11, 12, 13, 12, 11, 10, 11, 12, 13, 10,
        11, 10, 10, 11, 12, 13, 12, 12, 13, 10, 11, 10, 0, 0, 1, 1,
        2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9,
        10, 10, 11, 11, 12, 12, 11, 12, 12, 13, 12, 12, 12, 13, 13, 12,
        13, 12, 11, 10, 10, 11, 12, 13, 12, 12, 13, 10, 11, 10, 10, 11,
        12, 13, 12, 12, 13, 10, 11, 10, 10, 11, 12, 13, 12, 12, 13, 10,
        11, 10, 10, 11, 12, 13, 12, 12, 13, 10, 11, 10, 10, 11, 12, 13,
        12, 12, 13, 10, 11, 10, 10, 10, 11, 11, 12, 12, 11, 12, 12, 13,
        12, 12, 12, 13, 13, 12, 13, 12, 11, 10, 10, 11, 12, 13, 12, 12,
        13, 10, 11, 10, 10, 11, 12, 13, 12, 12, 13, 10, 11, 10, 10, 11,
        12, 13, 12, 12, 13, 10, 11, 10, 10, 10, 11, 11, 12, 12, 11, 12,
        12, 13, 12, 12, 12, 13, 13, 12, 13, 12, 11, 10, 0, 1, 2, 3,
        4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 12, 12, 13, 10, 11, 10,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
    ];

    private static readonly byte[] LibList =
    [
        5, 6, 7, 8, 9, 10, 9, 8, 7, 6, 5, 6, 7, 6, 7, 8,
        7, 6, 5, 6, 5, 6, 7, 8, 9, 10, 9, 8, 7, 6, 5, 6,
        7, 6, 7, 8, 7, 6, 5, 6, 5, 6, 7, 8, 9, 10, 9, 8,
        7, 6, 5, 6, 5, 6, 7, 6, 7, 8, 7, 6, 5, 6, 7, 6,
        7, 8, 7, 6, 5, 6, 5, 6, 5, 6, 7, 6, 7, 8, 7, 6,
        5, 6, 7, 8, 9, 10, 9, 8, 7, 6, 5, 6, 7, 8, 9, 10,
        9, 8, 7, 6,
    ];

    // ------------------------------------------------------------------
    // Carga de recursos
    // ------------------------------------------------------------------

    private void LoadArt(string gameDir)
    {
        (string pic, string nsp) = _kind switch
        {
            Kind.DCop => ("dcopb.pic", "dcopb.nsp"),
            Kind.Sargo => ("sargo.pic", "sargo.nsp"),
            Kind.Ganc => ("ganc.pic", "ganc.nsp"),
            Kind.Keeper => ("keeper.pic", "keeper.nsp"),
            Kind.StuffPlayer => ("lab.pic", "labparts.nsp"),
            Kind.LibAnim => ("libinlib.pic", "libparts.nsp"),
            Kind.WonGame => ("lib_babe.pic", "libparts.nsp"),
            _ => ("", ""),
        };
        LoadPicture(gameDir, pic);
        _host.LoadAnimation(nsp);

        if (_kind == Kind.WonGame)
        {
            try
            {
                _locationAnimation = ObjectAnimation.Load(
                    Path.Combine(gameDir, "ROOM"), "libmorph.nsp");
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException)
            {
                _host.Log($"wonGame: no se pudo cargar libmorph.nsp: {ex.Message}");
            }
        }
    }

    private void LoadPicture(string gameDir, string name)
    {
        if (name.Length == 0)
        {
            return;
        }
        string directory = Path.Combine(gameDir, "PICTURE");
        try
        {
            _picture = Picture.Load(Path.Combine(directory, name));
            _palette = Palette.LoadFile(
                Path.Combine(directory, Path.ChangeExtension(name, ".pal")));
            _host.Log($"secuencia {Name}: {name} " +
                      $"{_picture.Width}x{_picture.Height}");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            _picture = null;
            _host.Log($"secuencia {Name}: no se pudo cargar {name}: {ex.Message}");
        }
    }

    // ------------------------------------------------------------------
    // Arranque (cabecera de cada funcion de animation.cpp)
    // ------------------------------------------------------------------

    private void Initialize()
    {
        switch (_kind)
        {
            case Kind.Sargo:
                _host.ShowCursor(false);
                _host.ResetAnimationSlot(0);
                // Sargo siempre habla: se permiten repetir sus dos voces.
                _host.ResetSpeech(916);
                _host.ResetSpeech(917);
                PrintText(916);
                _dialogIdx = 79;
                break;

            case Kind.Ganc:
                _host.ShowCursor(false);
                _host.ResetAnimationSlot(0);
                _host.PlayMusic(MusicId.Dth, true);
                _host.PlaySound(6);
                PrintText(0);
                break;

            case Kind.Keeper:
                _host.ShowCursor(false);
                _host.ResetAnimationSlot(0);
                PrintText(913);
                _dialogIdx = 73;
                break;

            case Kind.StuffPlayer:
                _host.ShowCursor(false);
                _counter = 0;
                _toggle = false;
                break;

            case Kind.DCop:
                _host.ResetAnimationSlot(0);
                PrintText(923);
                break;

            case Kind.LibAnim:
                _host.ResetAnimationSlot(0);
                _host.ResetAnimationSlot(1);
                PrintText(_reservedBook ? 928 : 924);
                break;

            case Kind.WonGame:
                _host.ShowCursor(false);
                _host.ResetAnimationSlot(0);
                _host.ResetAnimationSlot(1);
                PrintText(925);
                _counter = 68;
                _locationIndex = 0;
                _locationCountdown = 0;
                break;
        }
    }

    // ------------------------------------------------------------------
    // Reloj: un Tick = un wait() de 16 ms
    // ------------------------------------------------------------------

    /// <summary>
    /// Avanza el reloj virtual de la secuencia. `elapsedMs` son milisegundos
    /// reales del bucle: `waitxticks(n)` espera n*16 ms y `delayMillis(n)` n ms.
    /// </summary>
    public void Tick(int elapsedMs = 16)
    {
        if (Finished)
        {
            return;
        }
        _clockMs += Math.Max(1, elapsedMs);

        for (int steps = 0; steps < 16 && !Finished; steps++)
        {
            if (_endAction is not null)
            {
                if (_clockMs >= _waitUntil)
                {
                    Action action = _endAction;
                    _endAction = null;
                    action();
                    Finished = true;
                }
                return;
            }
            if (_clockMs < _waitUntil)
            {
                return;
            }

            switch (_kind)
            {
                case Kind.DCop:
                    StepDCop();
                    break;
                case Kind.Sargo:
                    StepSargo();
                    break;
                case Kind.Ganc:
                    StepGanc();
                    break;
                case Kind.Keeper:
                    StepKeeper();
                    break;
                case Kind.StuffPlayer:
                    StepStuffPlayer();
                    break;
                case Kind.LibAnim:
                    StepLibAnim();
                    break;
                case Kind.WonGame:
                    StepWonGame();
                    break;
            }
        }
    }

    /// <summary>
    /// `wait()`/`waitxticks()`/`delayMillis()`: la espera se suma al ultimo
    /// vencimiento (no al reloj actual) para que el ritmo no dependa de los fps
    /// del port; si el bucle se retrasa, los pasos se recuperan en el siguiente.
    /// </summary>
    private void Wait(int milliseconds) => _waitUntil += milliseconds;

    private void FinishAfter(int milliseconds, Action end)
    {
        _waitUntil += milliseconds;
        _endAction = end;
    }

    // ------------------------------------------------------------------
    // dCopAnim (animation.cpp:894)
    // ------------------------------------------------------------------

    private void StepDCop()
    {
        if (!_host.IsPlayingSpeech)
        {
            Finish();
            return;
        }
        Render(() =>
        {
            _host.AdvanceAnimationFrame(0);
            Sprite? sprite = _host.AnimationSprite(DcopList[_lipsIdx]);
            if (sprite is not null)
            {
                Frame.DrawSprite(sprite, 310, 180);
            }
        });
        _lipsIdx = (_lipsIdx + 1) % DcopList.Length;
        Wait(6 * 16);
    }

    // ------------------------------------------------------------------
    // sargoAnim (animation.cpp:958)
    // ------------------------------------------------------------------

    private void StepSargo()
    {
        if (!_host.IsPlayingSpeech && _dialogIdx >= 81)
        {
            Finish();
            return;
        }
        Render(() =>
        {
            _host.AdvanceAnimationFrame(0);
            Sprite? sprite = _host.AnimationSprite(SargoList[_lipsIdx]);
            if (sprite is not null)
            {
                Frame.DrawSprite(sprite, 334, 160);
            }
        });
        _lipsIdx = (_lipsIdx + 1) % SargoList.Length;

        if (!_host.IsPlayingSpeech)
        {
            _dialogIdx++;
            if (_dialogIdx == 80)
            {
                PrintText(917);
            }
        }
        Wait(16);
    }

    // ------------------------------------------------------------------
    // gancAnim (animation.cpp:1004)
    // ------------------------------------------------------------------

    private void StepGanc()
    {
        if (_host.ObjRestarted)
        {
            _host.ShowCursor(true);
            Next = Kind.StuffPlayer;
            Finish();
            return;
        }
        Render(() =>
        {
            _host.AdvanceAnimationFrame(0);
            Sprite? sprite = _host.AnimationSprite(_host.AnimationFrameNo(0));
            if (sprite is not null)
            {
                Frame.DrawSprite(sprite, 303, 122);
            }
        });
        Wait(20);
    }

    // ------------------------------------------------------------------
    // keeperAdmin (animation.cpp:1103)
    // ------------------------------------------------------------------

    private void StepKeeper()
    {
        if (!_host.IsPlayingSpeech && _dialogIdx >= 76)
        {
            Finish();
            return;
        }
        Render(() =>
        {
            _host.AdvanceAnimationFrame(0);
            Sprite? sprite = _host.AnimationSprite(KeeperList[_lipsIdx]);
            if (sprite is not null)
            {
                Frame.DrawSprite(sprite, 254, 117);
            }
        });
        _lipsIdx = (_lipsIdx + 1) % KeeperList.Length;

        if (!_host.IsPlayingSpeech)
        {
            _dialogIdx++;
            if (_dialogIdx == 74)
            {
                PrintText(914);
            }
            else if (_dialogIdx == 75)
            {
                PrintText(915);
            }
        }
        Wait(16);
    }

    // ------------------------------------------------------------------
    // stuffPlayer (animation.cpp:1147)
    // ------------------------------------------------------------------

    private void StepStuffPlayer()
    {
        if (_counter >= 8)
        {
            // waitxticks(3), removeFullscreenPic, cursor, cutscene 'Z' y stop.
            FinishAfter(3 * 16, () =>
            {
                _host.ShowCursor(true);
                _host.PlayCutscene('Z');
                _host.StopMusic();
            });
            return;
        }
        Render(() =>
        {
            Sprite? mike = _host.AnimationSprite(_counter);
            if (mike is not null)
            {
                Frame.DrawSprite(mike, 103, 93);
            }
            Sprite? alien = _host.AnimationSprite(8);
            if (alien is not null)
            {
                Frame.DrawSprite(alien, 226, 100);
            }
        });
        _toggle = !_toggle;
        if (_toggle)
        {
            _counter++;
        }
        Wait(16);
    }

    // ------------------------------------------------------------------
    // libAnim (animation.cpp:1293)
    // ------------------------------------------------------------------

    private void StepLibAnim()
    {
        if (!_host.IsPlayingSpeech)
        {
            Finish();
            return;
        }
        Render(DrawLibFaces);
        _lipsIdx = (_lipsIdx + 1) % LibList.Length;
        Wait(6 * 16);
    }

    /// <summary>Ojos (hueco 0) y boca (libList) de libAnim/wonGame.</summary>
    private void DrawLibFaces()
    {
        _host.AdvanceAnimationFrame(0);
        Sprite? eyes = _host.AnimationSprite(_host.AnimationFrameNo(0));
        if (eyes is not null)
        {
            Frame.DrawSprite(eyes, 255, 114);
        }
        _host.AdvanceAnimationFrame(1);
        Sprite? mouth = _host.AnimationSprite(LibList[_lipsIdx]);
        if (mouth is not null)
        {
            Frame.DrawSprite(mouth, 255, 154);
        }
    }

    // ------------------------------------------------------------------
    // wonGame (animation.cpp:1339)
    // ------------------------------------------------------------------

    private void StepWonGame()
    {
        switch (_state)
        {
            case 0: // dialogo (textos 925 y 926)
                if (_counter >= 70)
                {
                    _state = 1;
                    return;
                }
                if (!_host.IsPlayingSpeech)
                {
                    _counter++;
                    if (_counter == 69)
                    {
                        PrintText(926);
                    }
                }
                Render(DrawLibFaces);
                _lipsIdx = (_lipsIdx + 1) % LibList.Length;
                Wait(50);
                break;

            case 1: // morph de la cabeza (libmorph.nsp)
                if (_locationRestarted)
                {
                    PrintText(918);
                    _host.PlayMusic(MusicId.Victory, false);
                    LoadPicture(_gameDir, "wonpic.pic");
                    _state = 2;
                    _musicStarted = false;
                    // showFullscreenPic + updateScreen: el PIC nuevo se ve ya.
                    Render(() => { });
                    return;
                }
                Render(() =>
                {
                    AdvanceLocationFrame();
                    Sprite? head = LocationSprite();
                    if (head is not null)
                    {
                        Frame.DrawSprite(head, 227, 50);
                    }
                });
                Wait(30);
                break;

            default: // victoria: wonpic.pic hasta que acabe la musica
                if (_host.IsPlayingMusic)
                {
                    _musicStarted = true;
                }
                if (_host.ShouldQuit || (_musicStarted && !_host.IsPlayingMusic))
                {
                    // El original no quita el PIC: se queda en pantalla.
                    HoldFrame = true;
                    Finish();
                    return;
                }
                Wait(16);
                break;
        }
    }

    private void AdvanceLocationFrame()
    {
        _locationRestarted = false;
        if (_locationAnimation is null)
        {
            return;
        }
        _locationCountdown--;
        if (_locationCountdown >= 1)
        {
            return;
        }
        _locationIndex++;
        if (_locationIndex == _locationAnimation.NumFrames(0))
        {
            _locationIndex = 0;
            _locationRestarted = true;
        }
        _locationCountdown = _locationAnimation.FrameDuration(0, _locationIndex);
    }

    private Sprite? LocationSprite()
    {
        if (_locationAnimation is null)
        {
            return null;
        }
        int frame = _locationAnimation.FrameNo(0, _locationIndex);
        SpriteSet set = _locationAnimation.Set;
        return frame >= 0 && frame < set.Sprites.Length ? set.Sprites[frame] : null;
    }

    // ------------------------------------------------------------------
    // Dibujo y consola
    // ------------------------------------------------------------------

    /// <summary>
    /// Un frame del bucle: ultimo frame de la sala, PIC a pantalla completa en
    /// (0x45,0x28), sprites de la secuencia y consola (console->draw).
    /// </summary>
    private void Render(Action drawSprites)
    {
        Frame.BlitFrom(_background);
        if (_picture is not null)
        {
            Frame.DrawPicture(_picture, PicX, PicY);
        }
        drawSprites();
        DrawConsole();
    }

    /// <summary>Console::draw: fondo negro en el area y ultimas 4 lineas.</summary>
    private void DrawConsole()
    {
        _console.Draw(Frame, _font);
    }

    /// <summary>Console::printTosText: anade el texto y lanza su voz.</summary>
    private void PrintText(int index)
    {
        string text = _texts.GetString(index);
        List<string> lines = TextLayout.Wrap(_font, text, ConsoleLog.Width);
        _host.Log($"secuencia {Name}: texto {index} lineas={lines.Count}");
        _console.AddTextLine(_font, text);
        _host.PlaySpeech(index);
    }

    private void Finish()
    {
        switch (_kind)
        {
            case Kind.Sargo:
            case Kind.Keeper:
                _host.ShowCursor(true);
                break;
            case Kind.LibAnim:
                _host.LibAnimFinished(_reservedBook);
                break;
        }
        Finished = true;
    }
}
