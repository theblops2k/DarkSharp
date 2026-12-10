namespace Darkseed.Core;

/// <summary>
/// Cutscene (cutscene.cpp de ScummVM). Portadas: las pesadillas 'B' (dia 2) y
/// 'C' (dia 3) del cambio de dia, la intro de creditos 'I' (que al terminar
/// lanza 'J') y 'J' (embrion insertado + primer dia), que acaba en
/// <c>newGame()</c>.
///
/// La cutscene dibuja en su propia pantalla indexada de 640x350 con paleta de
/// 16 colores y fundidos de 64 pasos de 4 unidades (DarkseedEngine::fadeStep).
/// </summary>
public sealed class CutscenePlayer
{
    private const int FadeSteps = 64;

    private readonly string _gameDir;
    private readonly Morph _morph = new();
    private readonly Rgb[] _palette;
    private readonly Rgb[] _visible;
    private readonly Rgb[] _fadeTarget;
    private int _step = 1;
    private int _fadeLevel = 0;
    private int _fadeDirection = 1;
    private bool _fading;
    private bool _cleared;
    private long _startMs;
    private long _lastUpdateMs = -1;

    // Estado de las animaciones .ANM (valves.anm).
    private AnimFile? _animation;
    private int _animCount;
    private int _animDelay;
    private int _animDirection = 1;
    private int _valvesIdx;
    private int _faceIdx;
    private int _animIdx;
    private long _clockMs;

    private TitleFont? _titleFont;
    private readonly bool _spanish;

    private string _artDirectory = "";

    public char Id { get; }
    public Screen Frame { get; } = new();
    public bool IsPlaying { get; private set; } = true;

    private long _updateCount;

    /// <summary>Estado interno para el log de diagnostico del port.</summary>
    public string DebugState
    {
        get
        {
            int nonZero = 0;
            foreach (byte pixel in Frame.Pixels)
            {
                if (pixel != 0)
                {
                    nonZero++;
                }
            }
            return $"paso={_step} fade={_fadeLevel} fading={_fading} " +
                   $"cleared={_cleared} pixeles={nonZero} updates={_updateCount} " +
                   $"col1={_visible[1]}";
        }
    }

    /// <summary>Se dispara al terminar; el motor restaura la sala.</summary>
    public bool Finished { get; private set; }

    public Action<string>? Log { get; set; }

    /// <summary>Sound::playMusic(StartMusicId) de la escena (CD: .MID).</summary>
    public Action<StartMusicId>? Music { get; set; }

    /// <summary>Sound::startFadeOut() si hay musica sonando.</summary>
    public Action? FadeOutMusic { get; set; }

    /// <summary>Sound::isFading().</summary>
    public Func<bool>? IsMusicFading { get; set; }

    /// <summary>`newGame()` al terminar la cutscene 'J'.</summary>
    public Action? NewGame { get; set; }

    /// <summary>Al terminar 'I': `play('J')` sobre la misma cutscene.</summary>
    public Action<char>? NextCutscene { get; set; }

    /// <summary>Sound::killAllSound() del paso 16 de 'G'.</summary>
    public Action? KillAllSound { get; set; }

    /// <summary>Clic de raton: en 'I' salta los creditos (movieStep = 55).</summary>
    public bool SkipRequested { get; set; }

    /// <summary>Paleta visible, para las capturas de diagnostico.</summary>
    public Palette VisiblePalette => Palette.FromColors(_visible);

    public CutscenePlayer(string gameDir, char id)
    {
        _gameDir = gameDir;
        Id = char.ToUpperInvariant(id);
        _palette = new Rgb[Palette.ColorCount];
        _visible = new Rgb[Palette.ColorCount];
        _fadeTarget = new Rgb[Palette.ColorCount];
        _artDirectory = Path.Combine(gameDir, "ART");
        _spanish = GameLanguage.IsSpanish(gameDir);
        _ = _gameDir;
    }

    /// <summary>Color de la paleta efectiva (con el fundido aplicado).</summary>
    public Rgb Color(int index) => _visible[index & 15];

    private string Art(string name) => Path.Combine(_artDirectory, name);

    private ImageFile LoadArt(string name, bool required = false)
    {
        string path = Art(name);
        if (!File.Exists(path))
        {
            if (required)
            {
                throw new FileNotFoundException($"falta {name} en ART/", path);
            }
            Log?.Invoke($"cutscene: falta {name}");
            return new ImageFile();
        }
        return ImageFile.Load(path);
    }

    /// <summary>Cutscene::update, llamado una vez por frame (16 ms).</summary>
    public void Update(long nowMs)
    {
        if (!IsPlaying)
        {
            return;
        }
        if (_lastUpdateMs < 0)
        {
            _lastUpdateMs = nowMs - FrameMs;
        }
        // El original avanza una vez por iteracion del bucle (16 ms).
        if (nowMs - _lastUpdateMs < 16)
        {
            return;
        }
        _lastUpdateMs = nowMs;
        _updateCount++;

        bool busy = Id switch
        {
            'B' => Nightmare2(nowMs),
            'C' => Nightmare3(nowMs),
            'D' => BabyDoll(nowMs),
            'E' => ShipLaunch(nowMs),
            'G' => Book(nowMs),
            'I' => Intro(nowMs),
            'J' => EmbryoInserted(nowMs),
            'Y' => AlienBorn(nowMs),
            _ => false,
        };

        if (!busy || _step == 9999)
        {
            IsPlaying = false;
            Finished = true;
            if (Id == 'I')
            {
                // cutscene.cpp: en movieStep 9999, 'I' hace play('J').
                NextCutscene?.Invoke('J');
            }
            else if (Id == 'J')
            {
                // cutscene.cpp: 'J' hace newGame() (sala 0, texto 8).
                NewGame?.Invoke();
            }
            else if (Id == 'Y')
            {
                // cutscene.cpp: 'Y' (dia 4) encadena la intro 'I'.
                NextCutscene?.Invoke('I');
            }
        }
    }

    /// <summary>
    /// Avanza un fotograma de 16 ms del reloj virtual de la cutscene. El motor
    /// original ejecutaba el bucle a 60 Hz; la ventana puede ir mas lenta, asi
    /// que Game acumula el tiempo real y llama a Tick las veces necesarias.
    /// </summary>
    public void Tick()
    {
        _clockMs += FrameMs;
        Update(_clockMs);
    }

    private const long FrameMs = 16;

    // ------------------------------------------------------------------
    // Pesadilla 2 (dia 2): morph de la cara de Mike entre nmf0/nmf1 y dmik.
    // ------------------------------------------------------------------
    private bool Nightmare2(long nowMs)
    {
        switch (_step)
        {
            case 1:
                _morph.SetArea(264, 85, 515, 267);
                LoadPalette("ship.pal");
                ImageFile nmf0 = LoadArt("nmf0.img", true);
                ImageFile nmf1 = LoadArt("nmf1.img", true);
                Frame.Clear(0);
                nmf0.Draw(Frame, 0);
                nmf1.Draw(Frame, 0);
                _morph.LoadSource(Frame);

                LoadArt("dmik.img", true).Draw(Frame, 1);
                _morph.LoadDest(Frame);

                Frame.Clear(0);
                nmf0.Draw(Frame, 0);
                nmf1.Draw(Frame, 0);
                ClearPalette();
                break;
            case 2:
                break;
            case 3:
                Log?.Invoke("playMusic(kNight2)");
                Music?.Invoke(StartMusicId.Night2);
                break;
            case 4:
                FadeIn();
                break;
            case 5:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 6:
                RegisterTime(nowMs);
                break;
            case 7:
                if (WaitTime(nowMs, 20))
                {
                    return true;
                }
                _morph.Start(1);
                break;
            case 8:
                if (_morph.Step(Frame))
                {
                    return true;
                }
                RegisterTime(nowMs);
                break;
            case 9:
                if (WaitTime(nowMs, 10))
                {
                    return true;
                }
                _morph.Start(-1);
                break;
            case 10:
                if (_morph.Step(Frame))
                {
                    return true;
                }
                RegisterTime(nowMs);
                break;
            case 11:
                if (WaitTime(nowMs, 40))
                {
                    return true;
                }
                _morph.Start(1);
                break;
            case 12:
                if (_morph.Step(Frame))
                {
                    return true;
                }
                RegisterTime(nowMs);
                break;
            case 13:
                if (WaitTime(nowMs, 10))
                {
                    return true;
                }
                _morph.Start(-1);
                break;
            case 14:
                if (_morph.Step(Frame))
                {
                    return true;
                }
                RegisterTime(nowMs);
                break;
            case 15:
                if (WaitTime(nowMs, 40))
                {
                    return true;
                }
                break;
            case 16:
                Log?.Invoke("fundido de salida");
                FadeOutMusic?.Invoke();
                FadeOut();
                break;
            case 17:
                if (FadeStep() || (IsMusicFading?.Invoke() ?? false))
                {
                    return true;
                }
                break;
            default:
                _step = 9999;
                return false;
        }
        _step++;
        return true;
    }

    // ------------------------------------------------------------------
    // Pesadilla 3 (dia 3): valvulas girando (valves.anm) y caras f02..f13.
    // ------------------------------------------------------------------
    private bool Nightmare3(long nowMs)
    {
        switch (_step)
        {
            case 1:
                LoadPalette("ship.pal");
                LoadArt("nmf0.img", true).Draw(Frame, 0);
                LoadArt("nmf1.img", true).Draw(Frame, 0);
                LoadArt("nm3a.img", true).Draw(Frame, 1);
                ClearPalette();
                break;
            case 2:
                _animation = AnimFile.Load(Art("valves.anm"), -9340);
                Log?.Invoke("playMusic(kNight3)");
                Music?.Invoke(StartMusicId.Night3);
                FadeIn();
                break;
            case 3:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 4:
                _animCount = 24;
                RunAnim();
                break;
            case 5:
                if (StepValveAnim(nowMs, false))
                {
                    return true;
                }
                RegisterTime(nowMs);
                break;
            case 6:
                _faceIdx = 0;
                _animCount = 34;
                break;
            case 7:
                if (StepValveAnim(nowMs, true))
                {
                    return true;
                }
                break;
            case 8:
                _animCount = 34;
                break;
            case 9:
                if (StepValveAnim(nowMs, false))
                {
                    return true;
                }
                RegisterTime(nowMs);
                break;
            case 10:
                if (WaitTime(nowMs, 10))
                {
                    return true;
                }
                break;
            case 11:
                Log?.Invoke("fundido de salida");
                FadeOutMusic?.Invoke();
                FadeOut();
                break;
            case 12:
                if (FadeStep() || (IsMusicFading?.Invoke() ?? false))
                {
                    return true;
                }
                break;
            default:
                _step = 9999;
                return false;
        }
        _step++;
        return true;
    }

    // ------------------------------------------------------------------
    // 'D' (babyDollScene): munecos de la casa con el embrion (morph) sobre
    // norm.pal, ida y vuelta del morph, y musica kDoll.
    // ------------------------------------------------------------------
    private bool BabyDoll(long nowMs)
    {
        switch (_step)
        {
            case 1:
                _morph.SetArea(73, 46, 472, 240);
                LoadPalette("norm.pal");
                ImageFile bdoll0 = LoadArt("bdoll0.img", true);
                ImageFile bdoll1 = LoadArt("bdoll1.img", true);
                bdoll0.Draw(Frame, 0);
                bdoll1.Draw(Frame, 0);
                _morph.LoadSource(Frame);

                LoadArt("embryo.img", true).Draw(Frame, 1);
                _morph.LoadDest(Frame);

                Frame.Clear(0);
                bdoll0.Draw(Frame, 0);
                bdoll1.Draw(Frame, 0);
                ClearPalette();
                break;
            case 2:
                break;
            case 3:
                Log?.Invoke("playMusic(kDoll)");
                Music?.Invoke(StartMusicId.Doll);
                FadeIn();
                break;
            case 4:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 5:
                _morph.Start(1);
                RegisterTime(nowMs);
                break;
            case 6:
                if (WaitTime(nowMs, 50))
                {
                    return true;
                }
                break;
            case 7:
                if (_morph.Step(Frame))
                {
                    return true;
                }
                RegisterTime(nowMs);
                break;
            case 8:
                if (WaitTime(nowMs, 40))
                {
                    return true;
                }
                _morph.Start(-1);
                break;
            case 9:
                if (_morph.Step(Frame))
                {
                    return true;
                }
                RegisterTime(nowMs);
                break;
            case 10:
                if (WaitTime(nowMs, 30))
                {
                    return true;
                }
                break;
            case 11:
                Log?.Invoke("fundido de salida");
                FadeOutMusic?.Invoke();
                FadeOut();
                break;
            case 12:
                if (FadeStep() || (IsMusicFading?.Invoke() ?? false))
                {
                    return true;
                }
                break;
            default:
                _step = 9999;
                return false;
        }
        _step++;
        return true;
    }

    // ------------------------------------------------------------------
    // 'E' (shipLaunchScene): despegue de la nave. LEFT.ANM, SHIPIN.ANM y
    // LEFT2.ANM sobre ship.pal; al acabar el motor cambia a la sala 7 con
    // _previousRoomNumber = 38 (lo hace Game.EndCutscene).
    // ------------------------------------------------------------------
    private bool ShipLaunch(long nowMs)
    {
        switch (_step)
        {
            case 1:
                LoadPalette("ship.pal");
                _animation = LoadAnm("left.anm");
                LoadArt("left00.img", true).Draw(Frame, 0);
                LoadArt("left01.img", true).Draw(Frame, 0);
                ClearPalette();
                break;
            case 2:
                FadeIn();
                break;
            case 3:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 4:
                Log?.Invoke("playMusic(kLaunch)");
                Music?.Invoke(StartMusicId.Launch);
                _animIdx = 2;
                _animCount = 49;
                RunAnim();
                break;
            case 5:
                if (StepAnim(1))
                {
                    return true;
                }
                break;
            case 6:
                _animation = LoadAnm("shipin.anm");
                _animIdx = 75;
                _animCount = 29;
                RunAnim(-1);
                break;
            case 7:
                if (StepAnim())
                {
                    return true;
                }
                RegisterTime(nowMs);
                break;
            case 8:
                if (WaitTime(nowMs, 20))
                {
                    return true;
                }
                break;
            case 9:
                _animIdx = 46;
                _animCount = 47;
                RunAnim(-1);
                break;
            case 10:
                if (StepAnim())
                {
                    return true;
                }
                break;
            case 11:
                _animation = LoadAnm("left2.anm");
                _animIdx = 0;
                _animCount = 23;
                RunAnim();
                break;
            case 12:
                if (StepAnim())
                {
                    return true;
                }
                break;
            case 13:
                if (IsMusicPlaying?.Invoke() ?? false)
                {
                    FadeOutMusic?.Invoke();
                }
                FadeOut();
                break;
            case 14:
                if (FadeStep() || (IsMusicFading?.Invoke() ?? false))
                {
                    return true;
                }
                break;
            default:
                _step = 9999;
                return false;
        }
        _step++;
        return true;
    }

    // ------------------------------------------------------------------
    // 'G' (bookScene): el libro reservado se abre (morph BOOK1 -> BOOK2)
    // sobre los munecos de la casa. Musica kBook.
    // ------------------------------------------------------------------
    private bool Book(long nowMs)
    {
        switch (_step)
        {
            case 1:
                FadeOut();
                break;
            case 2:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 3:
                _morph.SetArea(136, 41, 423, 239);
                LoadPalette("norm.pal");
                ImageFile bdoll0 = LoadArt("bdoll0.img", true);
                ImageFile bdoll1 = LoadArt("bdoll1.img", true);
                bdoll0.Draw(Frame, 0);
                bdoll1.Draw(Frame, 0);
                ImageFile book1 = LoadArt("book1.img", true);
                book1.Draw(Frame, 1);
                _morph.LoadSource(Frame);

                LoadArt("book2.img", true).Draw(Frame, 1);
                _morph.LoadDest(Frame);

                Frame.Clear(0);
                bdoll0.Draw(Frame, 0);
                bdoll1.Draw(Frame, 0);
                book1.Draw(Frame, 1);
                ClearPalette();
                break;
            case 4:
                break;
            case 5:
                FadeIn();
                break;
            case 6:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 7:
                Log?.Invoke("playMusic(kBook)");
                Music?.Invoke(StartMusicId.Book);
                RegisterTime(nowMs);
                break;
            case 8:
                if (WaitTime(nowMs, 70))
                {
                    return true;
                }
                _morph.Start(1);
                break;
            case 9:
                if (_morph.Step(Frame))
                {
                    return true;
                }
                RegisterTime(nowMs);
                break;
            case 10:
                if (WaitTime(nowMs, 70))
                {
                    return true;
                }
                break;
            case 11:
                RegisterTime(nowMs);
                _morph.Start(-1);
                break;
            case 12:
                if (_morph.Step(Frame))
                {
                    return true;
                }
                RegisterTime(nowMs);
                break;
            case 13:
                if (WaitTime(nowMs, 40))
                {
                    return true;
                }
                break;
            case 14:
                Log?.Invoke("fundido de salida");
                if (IsMusicPlaying?.Invoke() ?? false)
                {
                    FadeOutMusic?.Invoke();
                }
                FadeOut();
                break;
            case 15:
                if (FadeStep() || (IsMusicFading?.Invoke() ?? false))
                {
                    return true;
                }
                break;
            case 16:
                // cutscene.cpp: killAllSound() apaga musica, efectos y voces.
                Log?.Invoke("killAllSound");
                KillAllSound?.Invoke();
                break;
            default:
                _step = 9999;
                return false;
        }
        _step++;
        return true;
    }

    // ------------------------------------------------------------------
    // 'Y' (alienBornScene): nacimiento del alien (BORN.ANM) sobre NMF0/NMF1
    // y BORN01, con musica kAlien. Encadena la intro 'I' (dia 4).
    // ------------------------------------------------------------------
    private bool AlienBorn(long nowMs)
    {
        switch (_step)
        {
            case 1:
                LoadPalette("ship.pal");
                LoadArt("nmf0.img", true).Draw(Frame, 0);
                LoadArt("nmf1.img", true).Draw(Frame, 0);
                LoadArt("born01.img", true).Draw(Frame, 1);
                ClearPalette();
                break;
            case 2:
                _animation = LoadAnm("born.anm");
                Log?.Invoke("playMusic(kAlien)");
                Music?.Invoke(StartMusicId.Alien);
                FadeIn();
                break;
            case 3:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 4:
                _animIdx = 0;
                _animCount = 31;
                RunAnim();
                break;
            case 5:
                if (StepAnim())
                {
                    return true;
                }
                RegisterTime(nowMs);
                break;
            case 6:
                if (WaitTime(nowMs, 30))
                {
                    return true;
                }
                break;
            case 7:
                if (IsMusicPlaying?.Invoke() ?? false)
                {
                    FadeOutMusic?.Invoke();
                }
                FadeOut();
                break;
            case 8:
                if (FadeStep() || (IsMusicFading?.Invoke() ?? false))
                {
                    return true;
                }
                break;
            case 9:
                // cutscene.cpp: paso vacio antes del 9999.
                break;
            default:
                _step = 9999;
                return false;
        }
        _step++;
        return true;
    }

    // ------------------------------------------------------------------
    // Intro de creditos (cutscene 'I', introScene de cutscene.cpp).
    // Se reproduce al arrancar sin partida guardada y al reiniciar ('Z').
    // Termina lanzando 'J' (embryoInsertedScene).
    // ------------------------------------------------------------------
    private bool Intro(long nowMs)
    {
        switch (_step)
        {
            case 1:
                FadeOut();
                break;
            case 2:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 3:
                Frame.Clear(0);
                LoadPalette("house.pal");
                _titleFont ??= new TitleFont(_gameDir);
                TitleText(70, 160, "DEVELOPING NEW WAYS TO AMAZE",
                          "CREANDO NUEVAS FORMAS DE DIVERTIRSE", 0);
                FadeIn();
                break;
            case 4:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 5:
                FadeOut();
                break;
            case 6:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 7:
                Frame.Clear(0);
                TitleText(222, 160, "CYBERDREAMS");
                FadeIn();
                break;
            case 8:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 9:
                FadeOut();
                break;
            case 10:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 11:
                Frame.Clear(0);
                TitleText(250, 160, "PRESENTS", "PRESENTA");
                FadeIn();
                break;
            case 12:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 13:
                FadeOut();
                break;
            case 14:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 15:
            case 16:
            case 17:
            case 18:
                // Solo tienen contenido en la version china (ZhMenuFont).
                break;
            case 19:
                Log?.Invoke("playMusic(kCredits)");
                Music?.Invoke(StartMusicId.Credits);
                Frame.Clear(0);
                ClearPalette();
                // Pal::load("art/ship.pal", false): no instala la paleta; el
                // fundido de entrada (paso 20) va de negro a ship.pal.
                LoadPalette("ship.pal", install: false);
                LoadArt("left00.img").Draw(Frame, 0);
                LoadArt("left01.img").Draw(Frame, 0);
                LoadArt("i001.img").Draw(Frame, 1);
                break;
            case 20:
                FadeIn();
                break;
            case 21:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 22:
                _animation = LoadAnm("shipin.anm");
                _animIdx = 0;
                _animCount = 47;
                RunAnim();
                break;
            case 23:
                if (StepAnim())
                {
                    return true;
                }
                break;
            case 24:
                _animIdx = 47;
                _animCount = 29;
                RunAnim();
                break;
            case 25:
                if (StepAnim())
                {
                    return true;
                }
                break;
            case 26:
                _animation = LoadAnm("t2.anm");
                _animIdx = 0;
                _animCount = 50;
                RunAnim();
                break;
            case 27:
                if (StepAnim())
                {
                    return true;
                }
                break;
            case 28:
                Frame.Clear(0);
                LoadPalette("house.pal");
                LoadArt("tm.img").Draw(Frame, 0);
                LoadArt("version.img").Draw(Frame, 0);
                PutHouse();
                LoadArt("title.img").Draw(Frame, 1);
                LoadArt("version.img").Draw(Frame, 0);
                RegisterTime(nowMs);
                break;
            case 29:
                if (WaitTime(nowMs, CreditsDelay))
                {
                    return true;
                }
                break;
            case 30:
                PutHouse();
                RegisterTime(nowMs);
                break;
            case 31:
                if (WaitTime(nowMs, CreditsDelay))
                {
                    return true;
                }
                break;
            case 32:
                PutHouse();
                RegisterTime(nowMs);
                TitleText(155, 90, "EXECUTIVE PRODUCERS",
                          "PRODUCTORES EJECUTIVOS", 137);
                TitleText(200, 130, "PATRICK KETCHUM");
                TitleText(236, 160, "ROLF KLUG");
                TitleText(236, 190, "JEAN KLUG");
                break;
            case 33:
                if (WaitTime(nowMs, CreditsDelay))
                {
                    return true;
                }
                break;
            case 34:
                PutHouse();
                RegisterTime(nowMs);
                TitleText(236, 95, "PRODUCERS", "PRODUCTORES", 218);
                TitleText(200, 135, "HARALD SEELEY");
                TitleText(218, 165, "MIKE DAWSON");
                break;
            case 35:
                if (WaitTime(nowMs, CreditsDelay))
                {
                    return true;
                }
                break;
            case 36:
                PutHouse();
                RegisterTime(nowMs);
                TitleText(245, 95, "DESIGNERS", "DISENADORES", 227);
                TitleText(209, 135, "MIKE CRANFORD");
                TitleText(227, 165, "MIKE DAWSON");
                break;
            case 37:
                if (WaitTime(nowMs, CreditsDelay))
                {
                    return true;
                }
                break;
            case 38:
                PutHouse();
                RegisterTime(nowMs);
                TitleText(227, 95, "PROGRAMMERS", "PROGRAMADORES", 203);
                TitleText(164, 135, "LENNARD FEDDERSEN");
                TitleText(227, 165, "JOHN KRAUSE");
                TitleText(245, 195, "GARY VICK");
                break;
            case 39:
                if (WaitTime(nowMs, CreditsDelay))
                {
                    return true;
                }
                break;
            case 40:
                PutHouse();
                RegisterTime(nowMs);
                TitleText(200, 100, "MUSICAL SCORE", "BANDA SONORA", 206);
                TitleText(200, 140, "GREGORY ALPER");
                break;
            case 41:
                if (WaitTime(nowMs, CreditsDelay))
                {
                    return true;
                }
                break;
            case 42:
                PutHouse();
                RegisterTime(nowMs);
                TitleText(119, 100, "MUSIC AND SOUND EFFECTS",
                          "MUSICA Y EFECTOS DE SONIDO", 89);
                TitleText(200, 140, "DAVID A. BEAN");
                break;
            case 43:
                if (WaitTime(nowMs, CreditsDelay))
                {
                    return true;
                }
                break;
            case 44:
                PutHouse();
                RegisterTime(nowMs);
                TitleText(218, 100, "ART DIRECTOR", "DIRECTOR ARTISTICO", 176);
                TitleText(236, 140, "BRUMMBAER");
                break;
            case 45:
                if (WaitTime(nowMs, CreditsDelay))
                {
                    return true;
                }
                break;
            case 46:
                PutHouse();
                RegisterTime(nowMs);
                if (_spanish)
                {
                    TitleText(206, 100, "AYUDANTE DEL");
                    TitleText(176, 130, "DIRECTOR ARTISTICO");
                    TitleText(191, 170, "PAUL DRZEWIECKI");
                }
                else
                {
                    TitleText(164, 100, "ASST. ART DIRECTOR");
                    TitleText(191, 140, "PAUL DRZEWIECKI");
                }
                break;
            case 47:
                if (WaitTime(nowMs, CreditsDelay))
                {
                    return true;
                }
                break;
            case 48:
                PutHouse();
                RegisterTime(nowMs);
                TitleText(200, 100, "DARK WORLD ART",
                          "GRAFICOS DEL MUNDO OSCURO", 104);
                TitleText(245, 140, "H.R. GIGER");
                break;
            case 49:
                if (WaitTime(nowMs, CreditsDelay))
                {
                    return true;
                }
                break;
            case 50:
                PutHouse();
                RegisterTime(nowMs);
                TitleText(182, 90, "COMPUTER ARTISTS", "GRAFISTAS", 242);
                TitleText(227, 130, "JULIA ULANO");
                TitleText(191, 160, "JOBY ROME-OTERO");
                TitleText(236, 190, "PAUL RYAN");
                break;
            case 51:
                if (WaitTime(nowMs, CreditsDelay))
                {
                    return true;
                }
                break;
            case 52:
                PutHouse();
                RegisterTime(nowMs);
                TitleText(236, 100, "GAME TEXT", "TEXTO DEL JUEGO", 194);
                TitleText(209, 140, "MICHEL HORVAT");
                break;
            case 53:
                if (WaitTime(nowMs, CreditsDelay))
                {
                    return true;
                }
                break;
            case 54:
                // Mientras suena openingt.mid se espera; un clic salta a 55.
                if (_musicPlaying?.Invoke() ?? false)
                {
                    if (SkipRequested)
                    {
                        SkipRequested = false;
                        _step = 55;
                    }
                    return true;
                }
                break;
            case 55:
                if (_musicPlaying?.Invoke() ?? false)
                {
                    FadeOutMusic?.Invoke();
                }
                FadeOut();
                break;
            case 56:
                if (FadeStep() || (IsMusicFading?.Invoke() ?? false))
                {
                    return true;
                }
                break;
            default:
                _step = 9999;
                return false;
        }
        _step++;
        if (SkipRequested)
        {
            SkipRequested = false;
            if (_step < 55)
            {
                _step = 55;
            }
        }
        return true;
    }

    /// <summary>Sound::isPlayingMusic() para los pasos 54 y 55 de 'I'.</summary>
    public Func<bool>? IsMusicPlaying
    {
        get => _musicPlaying;
        set => _musicPlaying = value;
    }

    private Func<bool>? _musicPlaying;

    private const int CreditsDelay = 25;   // waitTime(25) = 2500 ms

    // ------------------------------------------------------------------
    // 'J' (embryoInsertedScene): nm1.anm sobre la nave, texto del primer dia
    // y, al acabar, newGame() (que en el port reinicia estado y sala 0).
    // ------------------------------------------------------------------
    private bool EmbryoInserted(long nowMs)
    {
        switch (_step)
        {
            case 1:
            case 2:
                break;
            case 3:
                Frame.Clear(0);
                LoadPalette("ship.pal");
                _animation = LoadAnm("nm1.anm");
                ClearPalette();
                break;
            case 4:
                LoadArt("nmf0.img").Draw(Frame, 0);
                LoadArt("nmf1.img").Draw(Frame, 0);
                break;
            case 5:
                LoadArt("nm101.img").Draw(Frame, 1);
                break;
            case 6:
                Log?.Invoke("playMusic(kImplant)");
                Music?.Invoke(StartMusicId.Implant);
                RegisterTime(nowMs);
                FadeIn();
                break;
            case 7:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 8:
                _animIdx = 0;
                _animCount = 39;
                RunAnim();
                break;
            case 9:
                if (StepAnim())
                {
                    if (SkipRequested)
                    {
                        SkipRequested = false;
                        _step = 16;
                    }
                    return true;
                }
                RegisterTime(nowMs);
                break;
            case 10:
                if (WaitTime(nowMs, 30))
                {
                    return true;
                }
                break;
            case 11:
                FadeOut();
                break;
            case 12:
                if (FadeStep())
                {
                    return true;
                }
                break;
            case 13:
                Frame.Clear(0);
                LoadPalette("house.pal");
                _titleFont ??= new TitleFont(_gameDir);
                if (_spanish)
                {
                    TitleText(80, 130, "TRAS UNA HORRIBLE PESADILLA");
                    TitleText(80, 170, "MIKE DAWSON SE DESPIERTA EL");
                    TitleText(80, 210, "PRIMER DIA EN SU NUEVA CASA...");
                }
                else
                {
                    TitleText(80, 130, "AFTER A HORRIFYING NIGHTMARE");
                    TitleText(80, 170, "MIKE DAWSON AWAKENS TO THE");
                    TitleText(80, 210, "FIRST DAY IN HIS NEW HOUSE...");
                }
                FadeIn();
                break;
            case 14:
                if (FadeStep())
                {
                    return true;
                }
                RegisterTime(nowMs);
                break;
            case 15:
                if (WaitTime(nowMs, 30))
                {
                    return true;
                }
                break;
            case 16:
                if (_musicPlaying?.Invoke() ?? false)
                {
                    FadeOutMusic?.Invoke();
                }
                FadeOut();
                break;
            case 17:
                if (FadeStep() || (IsMusicFading?.Invoke() ?? false))
                {
                    return true;
                }
                break;
            default:
                _step = 9999;
                return false;
        }
        _step++;
        if (SkipRequested)
        {
            SkipRequested = false;
            if (_step < 16)
            {
                _step = 16;
            }
        }
        return true;
    }

    /// <summary>
    /// Cutscene::stepAnim (drawMode por defecto 1 = XOR: los pixeles 0 no
    /// tocan el fondo, por eso no sale el rectangulo negro del frame).
    /// </summary>
    private bool StepAnim(int drawMode = 1)
    {
        if (_animDelay == 0)
        {
            if (_animation is null)
            {
                _animCount = 0;
                return false;
            }
            _animation.GetImage(_animIdx).Draw(Frame, drawMode);
            _animIdx += _animDirection;
            _animCount--;
        }
        _animDelay++;
        if (_animDelay == 6)
        {
            _animDelay = 0;
        }
        return _animCount > 0;
    }

    /// <summary>Cutscene::putHouse: munecos y marco de la casa.</summary>
    private void PutHouse()
    {
        LoadArt("bdoll0.img").Draw(Frame, 0);
        LoadArt("bdoll1.img").Draw(Frame, 0);
        LoadArt("house.img").Draw(Frame, 1);
    }

    /// <summary>
    /// `TitleFont::displayString` con la columna del idioma: la version
    /// espanola usa otros textos y, a veces, otra X (`cutscene.cpp`).
    /// </summary>
    private void TitleText(int x, int y, string english, string? spanish = null,
                           int? spanishX = null) =>
        _titleFont?.DisplayString(Frame,
            _spanish && spanish is not null ? spanishX ?? x : x,
            y, _spanish && spanish is not null ? spanish : english);

    private AnimFile? LoadAnm(string name)
    {
        string path = Art(name);
        if (!File.Exists(path))
        {
            Log?.Invoke($"cutscene: falta {name}");
            return null;
        }
        return AnimFile.Load(path, 0);
    }

    private bool StepValveAnim(long nowMs, bool doFaceAnim)
    {
        _ = nowMs;
        if (_animDelay == 0)
        {
            if (_animation is null)
            {
                _animCount = 0;
                return false;
            }
            ImageFile left = _animation.GetImage(_valvesIdx);
            left.Draw(Frame, 1);
            _animation.GetImage(_valvesIdx + 6).Draw(Frame, 1);

            if (doFaceAnim && (_animCount % 2) == 0)
            {
                ImageFile face = LoadArt($"f{_faceIdx + 2:00}.img");
                face.DrawAt(Frame, face.X, face.Y, 0, face.Width - 6);
                _faceIdx++;
            }

            _valvesIdx++;
            if (_valvesIdx > 5)
            {
                _valvesIdx = 0;
            }
            _animCount--;
        }

        _animDelay++;
        if (_animDelay == 12)
        {
            _animDelay = 0;
        }
        return _animCount > 0;
    }

    private void RunAnim(int direction = 1)
    {
        _animDelay = 0;
        _animDirection = direction;
    }

    private void LoadPalette(string name, bool install = true)
    {
        string path = Art(name);
        Rgb[] colors = File.Exists(path)
            ? Palette.LoadFile(path).ToArray()
            : new Rgb[Palette.ColorCount];
        colors.CopyTo(_palette, 0);
        if (install)
        {
            colors.CopyTo(_visible, 0);
        }
    }

    /// <summary>
    /// screen.clearPalette(): instala una paleta negra sin perder la paleta
    /// de la cutscene, que es el objetivo del fundido de entrada.
    /// </summary>
    private void ClearPalette()
    {
        _cleared = true;
        Array.Fill(_visible, default(Rgb));
    }

    /// <summary>
    /// DarkseedEngine::fadeIn: paleta visible a negro y objetivo = paleta de la
    /// cutscene. Cada paso suma 4 con recorte al objetivo.
    /// </summary>
    private void FadeIn()
    {
        _cleared = false;
        _palette.CopyTo(_fadeTarget, 0);
        Array.Fill(_visible, default(Rgb));
        _fadeLevel = 0;
        _fadeDirection = 1;
        _fading = true;
    }

    /// <summary>DarkseedEngine::fadeOut: resta 4 por paso desde la visible.</summary>
    private void FadeOut()
    {
        _fadeLevel = 0;
        _fadeDirection = -1;
        _fading = true;
    }

    /// <summary>
    /// DarkseedEngine::fadeStep: 64 pasos de +-4 sobre cada canal de la paleta
    /// visible (Pal::updatePalette), no una interpolacion lineal.
    /// </summary>
    private bool FadeStep()
    {
        if (!_fading)
        {
            return false;
        }
        if (_fadeLevel < FadeSteps)
        {
            for (int i = 0; i < Palette.ColorCount; i++)
            {
                _visible[i] = StepColor(_visible[i], _fadeTarget[i], _fadeDirection);
            }
            _fadeLevel++;
        }
        if (_fadeLevel >= FadeSteps)
        {
            _fading = false;
            return false;
        }
        return true;
    }

    private static Rgb StepColor(Rgb current, Rgb target, int direction) =>
        new(StepChannel(current.R, target.R, direction),
            StepChannel(current.G, target.G, direction),
            StepChannel(current.B, target.B, direction));

    private static byte StepChannel(byte current, byte target, int direction)
    {
        int value = current + direction * 4;
        if (value < 0)
        {
            value = 0;
        }
        else if (direction > 0 && value > target)
        {
            value = target;
        }
        return (byte)value;
    }

    private void RegisterTime(long nowMs) => _startMs = nowMs;

    /// <summary>waitTime: la duracion va en centenares de milisegundos.</summary>
    private bool WaitTime(long nowMs, int duration) =>
        nowMs < _startMs + duration * 100;
}
