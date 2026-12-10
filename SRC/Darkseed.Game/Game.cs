using System.Numerics;
using System.Text;
using Darkseed.Core;
using Raylib_cs;
using DSFont = Darkseed.Core.Font;

namespace Darkseed.Game;

/// <summary>
/// Ventana jugable con raylib a 640x350 (1 pixel de juego = 1 pixel de
/// pantalla). Recorre ROOM0 y las salas conectadas: caminar, interactuar con
/// los hotspots y cambiar de sala por las puertas.
/// </summary>
internal sealed partial class Game : IPlayerAnimationHost, IFullscreenSequenceHost
{
    private readonly string _gameDir;
    private readonly int _startRoom;
    private readonly int _debugSfx;
    private readonly double _debugFade;
    private readonly int _debugMusic;
    private readonly int _debugText;
    private readonly string _debugSequence;
    private readonly bool _debugIntro;
    private double _nextIntroShot = 300.0;
    private int _introShotIndex;
    private readonly System.Diagnostics.Stopwatch _clock =
        System.Diagnostics.Stopwatch.StartNew();
    private bool _debugFaded;

    private SpriteSet _playerSet = null!;
    private bool _worldAssetsLoaded;
    private readonly DSFont _dialogFont;
    private readonly TextTable _texts;
    private readonly InteractionTable _interactions;
    private readonly WalkTargets _walkTargets;
    private readonly DoorRules _doors;
    private readonly ObjectResponses _responses;
    private readonly Usecode _usecode;
    private readonly LangText _lang = LangText.LoadDefault();

    // PIC a pantalla completa (showFullscreenPic): se dibuja en (0x45,0x28)
    // con su propia paleta y se cierra con clic o espacio.
    private Picture? _fullscreen;
    private CutscenePlayer? _cutscene;
    private double _cutsceneClock;
    // Secuencias a pantalla completa de animation.cpp (dCop, sargo, ganc...).
    private FullscreenSequence? _sequence;

    // darkseed.cpp:205-224: captura en ROOM57 tras la secuencia DCop.
    private bool _pendingJailAfterDcop;
    private double _sequenceClock;
    private double _nextSequenceShot = 500.0;
    private int _sequenceShotIndex;
    private bool _cursorVisible = true;
    // F11: ventana 640x350 <-> pantalla completa con la relacion de aspecto
    // del monitor original (640x350 en un 4:3). En pantalla completa la
    // textura se dibuja centrada con bandas negras y el raton se convierte de
    // coordenadas de pantalla a coordenadas de juego.
    private bool _fullscreenMode;
    // config.cfg: arranque a pantalla completa y rótulo ROOMXX de diagnóstico.
    private readonly bool _startFullscreen;
    private readonly bool _debugRoom;
    // Aspect=4:3 (original, pixel no cuadrado) o 640:350 (pixel cuadrado).
    private readonly bool _crtAspect;

    // NewSaveGameStyle=T: menú guardar/cargar alternativo (NewSaveMenu.cs).
    private readonly bool _newSaveStyle;
    private float _screenScaleX = 1f;
    private float _screenScaleY = 1f;
    private float _screenOffsetX;
    private float _screenOffsetY;
    // Fundido a negro de la cutscene 'Z' (fadeOut + 64 fadeStep) antes de
    // reiniciar la partida.
    private bool _fadingToBlack;
    private int _fadeSteps;
    private Rgb[]? _fadeColors;
    private readonly Dictionary<int, Sound> _sfxCache = [];
    private Sound _currentSfx;
    private bool _hasCurrentSfx;
    private int _lastSfx = -1;
    private readonly MidiMusic _music;
    private readonly SpeechPlayer _speech;
    private int _musicRoomId = -1;
    private Palette? _fullscreenPalette;
    private string? _fullscreenName;
    private readonly GameState _state;
    private readonly ObjectCatalog _catalog;

    // Menu del icono 4 (save/load). El original lo implementa en 14f2:5a68
    // (loadMenu), 59c5 (textos), 6c7a (bucle) y 6175/6b79 (cargar/guardar).
    private enum MenuMode
    {
        None,
        Main,
        Load,
        Save,
        Overwrite,
        Quit,
    }

    private MenuMode _menuMode;
    private bool _menuRequested;
    private bool _quitGame;
    private Screen? _menuBack;
    private Picture? _menuPicture;
    private Palette? _menuPalette;
    private readonly List<string> _saveFiles = [];
    private int _savePage;
    private string _saveInput = "";
    private string _pendingSaveName = "";
    private string _menuStatus = "";
    private bool _menuNoFiles;
    // FUN_1295_11a5: el original desplaza la consola 11 px antes de escribir
    // el nombre de la partida, la confirmacion de sobrescritura, el aviso de
    // carga o la confirmacion de salida. En el port se aplica al fondo del menu
    // para que el texto viejo no se mezcle con la linea nueva.
    private int _menuConsoleShift;
    private readonly bool _spanish;
    private readonly MenuTexts _menuTexts;
    private readonly NewSaveMenuTexts _newTexts;
    private bool _soundsOn = true;
    private bool _menuMusicFading;

    private int _roomId;
    private int _currentArea;
    private int? _pendingFace;
    // darkseed.cpp:851-856: si la llegada pide girar (secuencia de accion), el
    // original hace changeDirection y sale; la accion se ejecuta un tick
    // despues de terminar el giro, no en el mismo tick de la llegada.
    private bool _arrivalPending;
    // 0x73DC: el original solo prueba la tabla de areas de salida cuando el
    // clic fue sobre una puerta (FUN_1e10_6777). Se consume en la llegada.
    private bool _doorEnabled;
    // 0x5CF6: tras girar a la direccion del area de salida se comprueba una
    // sola vez la tabla de areas (74b9:300-311).
    private bool _doorCheckPending;
    // 0x7DBC: direccion del area de salida a la que se gira al llegar.
    private int _pendingDoorFace;
    private RoomDefinition _room = null!;
    private Screen _background = null!;
    private Screen _screen = null!;
    private Palette _palette = null!;
    // room.cpp:1463-1479: darkenSky parte SIEMPRE de la paleta original de la
    // sala; en el original `_workPal.load(_pal)` y aqui la base sin oscurecer.
    private Palette? _basePalette;
    // darkseed.cpp:238-249 / 226-232 / 2512-2540: reloj, paquete y timbre.
    private readonly GameClock _gameClock = new();
    private Player _player = new(223, 190);
    private List<(int X, int Y)> _path = [];
    // El original ejecuta la logica cada 6 esperas de 16 ms (~10.4 Hz):
    // darkseed.cpp wait() + if (_systemTimerCounter == 5). El render va aparte.
    private const double LogicStep = 6 * 0.016;
    private double _logicAccum;
    private (int X, int Y) _lastPosition = (0, 0);
    private int _stuckTicks;
    // darkseed.cpp:2030-2042: _headAcheMessageCounter / _headacheMessageIdx.
    private int _headacheCounter;
    private int _headacheMessageIdx;
    private int _carEngineTimer;
    private int _soundTimer;
    // Secuencia de Delbert (o141) y Fido (o45): contador de discurso de la
    // etapa 2, velocidad vertical del palo y sprites a encolar este frame.
    private int _delbertSpeech;
    private int _delbertStickYVec = 100;
    private bool _delbertHeroWaiting;
    private readonly List<(Sprite Sprite, int X, int Y, int Depth, bool Flip)>
        _delbertDraws = [];

    // runDrekethSequence (sala 55): animacion bloqueante de 60 Hz sobre el
    // ultimo frame de la sala, con los sprites 0..16 de ROOM55.NSP.
    private bool _drekethActive;
    private Screen? _drekethScreen;
    private int _drekethCounter;
    private bool _drekethToggle;

    private readonly ConsoleLog _console = new();
    // Ultimos eventos de `ray.log` (con hora) para el `LogError.txt`: asi el
    // error dice en que sala y que estaba haciendo el juego justo antes.
    private const int HistoryLimit = 40;
    private readonly Queue<string> _history = new();
    private readonly object _historyLock = new();
    // Paginas pendientes de un mismo printTosText (>4 lineas). Mientras haya
    // alguna, el original queda bloqueado en FUN_14f2_566f hasta teclado o
    // clic izquierdo nuevo; aqui se congela la logica de sala igual.
    private readonly Queue<List<string>> _textPages = new();
    private bool _textPageWaiting;
    private readonly int[] _debugTexts = [];
    // Texto sintetico (--say): permite probar la paginacion con >4 lineas,
    // imposible con TOSTEXT.BIN (maximo 4).
    private readonly string _debugSay;
    private double _nextTextShot;
    private readonly int _debugChangeRoom = -1;
    // Hora/dia inyectados (--time/--day): arrancan el reloj en un punto dado
    // para probar timbre, paquete y campanadas sin esperar minutos reales.
    private readonly int _debugTime = -1;
    private readonly int _debugDay = -1;
    // Capturas automaticas del frame indexado en los ms indicados (--shots).
    private readonly int[] _debugShots = [];
    private int _debugShotIndex;
    // Clics inyectados desde la linea de comandos (--click x,y): el raton
    // sintetico de Windows no siempre llega a la ventana de raylib, asi que
    // las pruebas de puertas/objetos usan este gancho.
    private readonly List<(int X, int Y)> _debugClicks;
    private double _nextDebugClick = 2.5;
    // Nombre tecleado en el dialogo de guardar (--type). El teclado sintetico
    // de Windows no llega siempre a la ventana de raylib, asi que se inyecta
    // caracter a caracter en el mismo punto que GetCharPressed.
    private readonly string _debugType;
    private readonly bool _debugTypeSet;
    private int _debugTypeIndex;
    private bool _debugTypeEntered;
    // --confirm: pulsa S/Y en la confirmacion de sobrescritura (pruebas ES/EN).
    private readonly bool _debugConfirm;
    private double _debugConfirmAt = -1;
    // Acciones inyectadas (--actions "modo:x,y;..."): como --click pero
    // fijando el modo de accion antes de cada clic, para probar secuencias
    // mirar/mano (p. ej. el papel del abrigo de ROOM01).
    private readonly List<(int Mode, int X, int Y)> _debugActions;
    private double _nextDebugAction = 2.5;
    // Posicion inicial inyectada (--pos x,y) para probar animaciones desde
    // una celda transitable sin recorrer toda la sala.
    private readonly (int X, int Y)? _debugPos;
    // Guardado/carga automaticos para verificar el menu y el formato .SAV.
    private readonly string _debugSavSave;
    private readonly string _debugSavLoad;
    private readonly double _debugExitMs;
    // Guarda `state.dat` al cerrar la ventana (pruebas por tandas: el estado
    // solo se volcaba en cambios de sala/dia y se perdia el resto).
    private readonly bool _debugSaveExit;
    // Guion de partida completa (--play): pasos `modo x y` ejecutados cuando
    // la sala esta en reposo (sin paseo, animacion, texto ni cutscene).
    private readonly List<(int Mode, int X, int Y)> _playSteps = [];
    private bool _playScript;
    private int _playIndex;
    private double _playWaitUntil = -1;
    private double _playDoneSince = -1;

    // Cursor: el original dibuja su propio cursor (CBASE.NSP) y oculta el del
    // sistema (INT 33h solo usa las funciones 0/2/3/4/7/8/F).
    private CursorSprites? _cursorSet;
    // Mundo actual del juego de sprites (FUN_1e10_2798 / FUN_1e10_28bf).
    private bool _gigerWorld;
    private readonly InventoryBar _inventoryBar = new();
    private ActionMode _actionMode = ActionMode.Pointer;
    private CursorShape _cursorShape = CursorShape.Pointer;
    // Ultima sonda del modo puntero (destino/objeto/area/forma) para no repetir
    // la traza `puntero ...` en cada frame; se limpia al cargar sala.
    private (int Dest, int Obj, int Area, CursorShape Shape)? _lastPointerProbe;
    // 0x79A4: indice del conector tipo 0 elegido por 66c1 (1e10:6753). Solo lo
    // escribe esa funcion; 6777 lo usa para la caja donde busca el area. Es
    // persistente (BSS = 0), no se limpia al cargar sala.
    private int _selectedObjIndex;
    // 0x774C: sala destino del area de la puerta (6777). Solo se escribe al
    // encontrar area (1e10:68c7); si no, conserva el valor anterior, igual que
    // el original (BSS = 0 al arrancar).
    private int _doorTargetRoom;
    private int _pendingActionObject = -1;
    private ActionMode _pendingActionMode = ActionMode.Pointer;
    private (int X, int Y) _pendingActionPoint;
    // 5C1E/5C20: posicion del cursor en el clic; al llegar se repite 735F con
    // ella (74b9:8411-841E).
    private (int X, int Y) _pendingActionCursor;

    // Subsistema de animacion del jugador (Animation de animation.cpp).
    private PlayerAnimation _animation = null!;
    private int _phoneStatus;
    private int _previousRoomId;

    private bool _intro;
    private bool _introRing;
    private int _introRadius;
    private int _introRingText;
    private bool _introNewGame;
    private bool _playIntroAtStart;
    private char _debugCutscene;
    private double _nextCutsceneShot;
    private int _cutsceneShotIndex;

    private readonly Dictionary<string, ObjectAnimation> _objectCache =
        new(StringComparer.OrdinalIgnoreCase);

    // _room->_locationSprites (ROOM<n>.NSP) y sus contadores _locObjFrame[30]
    // / _locObjFrameTimer[30] (room.cpp:1481 y room.h:66-68).
    private ObjectAnimation? _locationAnim;
    private readonly int[] _locObjFrame = new int[30];
    private readonly int[] _locObjFrameTimer = new int[30];
    // _counter_2c85_888b (darkseed.cpp:191/548-549): incrementa cada vuelta del
    // bucle y se pone a 0 mientras el jugador camina. Lo usa el goteo del
    // grifo de ROOM8 (room.cpp:1301) para alternar los sprites 6/7.
    private int _locationFrameTick;
    private List<RoomObject> _roomObjects = [];
    private ObjectPlacement? _placement;
    // `_printedcomeheredawson` (darkseed.cpp:2461): el aviso "Come here,
    // Dawson" (texto 934) solo se muestra una vez por partida.
    private bool _printedComeHereDawson;
    private bool _loggedMovedDbg;

    private Texture2D _texture;
    private readonly byte[] _rgba = new byte[Screen.Width * Screen.Height * 4];

    public Game(string gameDir, int startRoom = 0, int debugSfx = -1,
                double debugFade = -1, int debugMusic = -1, int debugText = -1,
                string debugSequence = "", char debugCutscene = '\0',
                bool debugIntro = false, int[]? debugTexts = null,
                int debugChangeRoom = -1,
                List<(int X, int Y)>? debugClicks = null,
                (int X, int Y)? debugPos = null, int[]? debugShots = null,
                string debugSavSave = "", string debugSavLoad = "",
                double debugExitMs = 0, string debugSay = "",
                int debugMode = -1,
                List<(int Mode, int X, int Y)>? debugActions = null,
                bool debugSaveExit = false, string debugPlay = "",
                bool debugFresh = false, bool startFullscreen = true,
                bool debugRoom = false, bool crtAspect = true,
                string debugType = "", bool debugTypeSet = false,
                bool debugConfirm = false, bool newSaveStyle = false,
                int debugTime = -1, int debugDay = -1)
    {
        _gameDir = gameDir;
        _startFullscreen = startFullscreen;
        _debugRoom = debugRoom;
        _crtAspect = crtAspect;
        _newSaveStyle = newSaveStyle;
        // A partir de aqui cualquier excepcion lleva la foto del juego:
        // sala, jugador, modo/cursor, dia y los ultimos eventos.
        ErrorLog.Context = DescribeContext;
        _startRoom = startRoom;
        _debugSfx = debugSfx;
        _debugFade = debugFade;
        _debugMusic = debugMusic;
        _debugText = debugText;
        _debugTexts = debugTexts ?? [];
        _debugSay = debugSay;
        _debugChangeRoom = debugChangeRoom;
        _debugTime = debugTime;
        _debugDay = debugDay;
        _debugClicks = debugClicks ?? [];
        _debugActions = debugActions ?? [];
        _debugType = debugType;
        _debugTypeSet = debugTypeSet;
        _debugConfirm = debugConfirm;
        _debugShots = debugShots ?? [];
        _debugPos = debugPos;
        _debugSavSave = debugSavSave;
        _debugSavLoad = debugSavLoad;
        _debugExitMs = debugExitMs;
        _debugSaveExit = debugSaveExit;
        if (debugPlay.Length > 0)
        {
            LoadPlayScript(debugPlay);
        }
        _debugSequence = debugSequence;
        _debugCutscene = debugCutscene;
        _debugIntro = debugIntro;
        _dialogFont = DSFont.LoadFile(Path.Combine(gameDir, "ROOM", "TOSFONT.NSP"));
        _texts = TextTable.LoadFile(Path.Combine(gameDir, "TOSTEXT.BIN"));
        _interactions = InteractionTable.LoadDefault();
        _walkTargets = WalkTargets.LoadDefault();
        _doors = DoorRules.LoadDefault();
        _responses = ObjectResponses.LoadDefault();

        // Arranque normal (doble clic): como el original, partida nueva y la
        // intro 'I' -> 'J' -> newGame(). `TMP/state.dat` es el estado de
        // trabajo de las pruebas; solo se carga con flags de diagnostico.
        bool debugRun = debugSfx >= 0 || debugMusic >= 0 || debugFade >= 0 ||
                        debugText >= 0 || debugSequence.Length > 0 ||
                        debugCutscene != '\0' || debugIntro ||
                        debugTexts is { Length: > 0 } || debugSay.Length > 0 ||
                        debugChangeRoom >= 0 || debugTime >= 0 || debugDay > 0 ||
                        debugPos is not null || debugClicks is { Count: > 0 } ||
                        debugShots is { Length: > 0 } || debugSavSave.Length > 0 ||
                        debugSavLoad.Length > 0 || debugMode >= 0 ||
                        debugSaveExit || debugPlay.Length > 0 || debugFresh;

        _catalog = ObjectCatalog.Load(ProjectPaths.Executable(gameDir));
        // El menu del icono 4 toma sus etiquetas del EXE (no de TOSTEXT.BIN):
        // el ancho de la tabla de nombres distingue EN (21 B) de ES (34 B).
        _spanish = _catalog.NameStride > ObjectCatalog.BaseNameStride;
        _menuTexts = MenuTexts.For(_spanish);
        _newTexts = NewSaveMenuTexts.For(_spanish);
        string statePath = Path.Combine(ProjectPaths.Temp(gameDir), "state.dat");
        bool hasState = debugRun && !debugFresh && File.Exists(statePath);
        _state = hasState
            ? GameState.Load(statePath)
            : GameState.FromCatalog(_catalog);
        if (debugFresh)
        {
            // --fresh: partida nueva limpia (sin el estado de trabajo de TMP y
            // sin la intro, para que el guion empiece en la sala 0).
            _state.IntroPending = false;
            _state.IntroStage = 3;
            Log("partida nueva (--fresh)");
        }
        if (_debugDay > 0)
        {
            _state.Day = _debugDay;
        }
        if (_debugTime >= 0)
        {
            _state.TimeInSeconds = _debugTime;
            Log($"hora inyectada: dia={_state.Day} t={_state.TimeInSeconds}");
        }
        _soundsOn = !_state.SoundMuted;
        _usecode = new Usecode(_catalog, _texts, _responses);
        _animation = new PlayerAnimation(this, LoadAnimation);
        _music = new MidiMusic(Log);
        _speech = new SpeechPlayer(gameDir, Log);
        // `state.dat` guarda `H` (didSpeech) como el `*.SAV` nativo; hay que
        // devolverlo a SpeechPlayer al arrancar o el primer SaveState lo pisa
        // con una lista vacia. El original hace lo mismo al cargar la partida.
        _speech.SetDidSpeech(_state.DidSpeech);
        if (debugMode >= 0)
        {
            // Gancho de pruebas: arranca con un modo de accion concreto en vez
            // del puntero (0), igual que tras el ciclo del boton derecho.
            _actionMode = (ActionMode)debugMode;
            _cursorShape = CursorModes.BaseShape(_actionMode);
            Log($"modo inicial={CursorModes.Name(_actionMode)} ({debugMode})");
        }

        if (_state.Inventory.Count > 0)
        {
            _inventoryBar.SetItems(_state.Inventory);
        }
        Log($"estado cargado: inventario=[{string.Join(",", _state.Inventory)}] " +
            $"intro={_state.IntroPending} movidos={_state.MovedObjects.Count}");

        LoadRoom(startRoom);

        // darkseed.cpp:114: sin partida guardada se reproduce la intro 'I'
        // (creditos -> 'J' -> newGame()). Con savegame o en las pruebas de
        // diagnostico se entra directo a la sala.
        if (debugIntro && startRoom == 0)
        {
            StartIntro();
        }
        else if (!hasState && startRoom == 0 && !debugRun)
        {
            _playIntroAtStart = true;
        }
        else if (startRoom == 0 && (_state.IntroPending || _state.IntroStage < 3))
        {
            StartIntro();
        }
        else
        {
            // DarkseedEngine::changeToRoom acaba con loadRoomMusic().
            LoadRoomMusic();
        }
    }

    /// <summary>
    /// Icono de la ventana: PNG embebido (el .ico va en el .exe con
    /// ApplicationIcon). Raylib no lee .ico, así que se carga el PNG en
    /// memoria y se suelta la imagen después de fijarla.
    /// </summary>
    private void ApplyWindowIcon()
    {
        try
        {
            using Stream? stream = typeof(Game).Assembly.GetManifestResourceStream(
                "Darkseed.Game.darkseed.png");
            if (stream == null)
            {
                Log("icono: recurso Darkseed.Game.darkseed.png no encontrado");
                return;
            }
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            Image icon = Raylib.LoadImageFromMemory(".png", memory.ToArray());
            if (icon.Width == 0 || icon.Height == 0)
            {
                Log("icono: PNG no cargado");
                return;
            }
            Log($"icono ventana: {icon.Width}x{icon.Height}");
            Raylib.SetWindowIcon(icon);
            Raylib.UnloadImage(icon);
        }
        catch (Exception ex)
        {
            Log($"icono: {ex.Message}");
        }
    }

    public void Run()
    {
        // La ventana se crea ya oculta: raylib 5.5 respeta FLAG_WINDOW_HIDDEN
        // al crear la ventana (GLFW_VISIBLE=false), asi que Windows no llega a
        // pintar el hueco de la ventana mientras se inicializa OpenGL. Se
        // muestra al terminar el primer frame real (ClearWindowState mas abajo).
        Raylib.SetConfigFlags(ConfigFlags.HiddenWindow);
        Raylib.InitWindow(Screen.Width, Screen.Height, "Dark Seed (port C#)");
        ApplyWindowIcon();
        Log($"config.cfg: fullscreen={_startFullscreen} debugRoom={_debugRoom}");
        IntPtr windowHandle;
        unsafe
        {
            // Raylib.GetWindowHandle() devuelve void* (GLFWwindow*).
            windowHandle = (IntPtr)Raylib.GetWindowHandle();
        }
        // raylib 5.5 crea la ventana con GLFW_VISIBLE=false (HiddenWindow); el
        // Hide Win32 es solo una red de seguridad por si el driver o un cambio
        // de modo la mostrara antes de tiempo. Se muestra al terminar el primer
        // frame real (bucle principal), para que lo primero que se vea sea el
        // juego.
        WindowFocus.Hide(windowHandle);
        Log($"ventana oculta al crear visible={WindowFocus.IsVisible(windowHandle)}");
        // config.cfg: Fullscreen=T arranca a pantalla completa; F11 la alterna
        // igual que en el original. --windowed/--fullscreen mandan sobre el
        // archivo (pruebas y capturas).
        if (_startFullscreen && !Raylib.IsWindowFullscreen())
        {
            ToggleFullscreen();
            // glfwSetWindowMonitor puede volver a mostrar la ventana.
            WindowFocus.Hide(windowHandle);
        }
        else
        {
            _fullscreenMode = Raylib.IsWindowFullscreen();
            UpdateScreenTransform();
        }
        Raylib.InitAudioDevice();
        Raylib.SetTargetFPS(60);
        Raylib.HideCursor();
        // La flecha de Windows reaparece al cambiar de foco o de modo de
        // pantalla; se instala un cursor transparente del sistema para que
        // solo se vea el cursor original del juego (CBASE/GBASE).
        SystemCursor.Hide();
        Log($"cursor sistema: blank={SystemCursor.BlankHandle} " +
            $"contador={SystemCursor.ShowCount}");
        // El foco se pide al mostrar la ventana (primer frame), no antes: con
        // la ventana oculta, ShowWindow la haría visible en blanco.
        Log($"ventana oculta antes del bucle visible={WindowFocus.IsVisible(windowHandle)}");

        Image image = Raylib.GenImageColor(Screen.Width, Screen.Height,
                                           new Color(0, 0, 0, 255));
        _texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        Raylib.SetTextureFilter(_texture, TextureFilter.Point);
        Log($"textura={_texture.Width}x{_texture.Height} id={_texture.Id} " +
            $"sala={_roomId} fondo={_background.Pixels.Length}");

        if (_debugSfx > 0)
        {
            PlaySfx(_debugSfx);
        }
        if (_debugMusic > 0)
        {
            PlayMusic((MusicId)_debugMusic, _roomId);
        }
        if (_debugChangeRoom >= 0)
        {
            _previousRoomId = _roomId;
            ChangeToRoom(_debugChangeRoom, false);
        }
        if (_debugPos is (int debugX, int debugY))
        {
            _player.SetPosition(debugX, debugY);
            _player.SetWalkTargetHere();
            _player.UpdateSprite();
            Log($"debug pos=({debugX},{debugY}) sala={_roomId}");
        }
        if (_debugText >= 0)
        {
            ShowMessage(_texts.GetString(_debugText).TrimEnd());
            _nextTextShot = _clock.Elapsed.TotalMilliseconds + 700.0;
        }
        if (_debugTexts.Length > 0)
        {
            foreach (int index in _debugTexts)
            {
                ShowMessage(_texts.GetString(index).TrimEnd());
            }
            _nextTextShot = _clock.Elapsed.TotalMilliseconds + 700.0;
        }
        if (_debugSay.Length > 0)
        {
            ShowMessage(_debugSay);
            _nextTextShot = _clock.Elapsed.TotalMilliseconds + 700.0;
        }
        if (_debugSequence.Length > 0)
        {
            StartDebugSequence(_debugSequence);
        }
        if (_debugCutscene != '\0')
        {
            StartCutscene(char.ToUpperInvariant(_debugCutscene));
            _nextCutsceneShot = _clock.Elapsed.TotalMilliseconds + 500.0;
        }
        else if (_playIntroAtStart)
        {
            StartCutscene('I');
        }

        // Pruebas del guardado nativo: se ejecuta despues de --change/--pos
        // para que el estado guardado sea el de la sala/posicion pedidas.
        if (_debugSavSave.Length > 0)
        {
            SaveGameFile(_debugSavSave, menuFeedback: false, DebugSaveDirectory);
            Log($"debug guardado {SavePath(_debugSavSave, DebugSaveDirectory)} sala={_roomId} " +
                $"pos=({_player.X},{_player.Y})");
        }
        if (_debugSavLoad.Length > 0)
        {
            LoadGameFile(NormalizeSaveName(_debugSavLoad), DebugSaveDirectory);
        }

        bool windowShown = false;
        while (!Raylib.WindowShouldClose() && !_quitGame)
        {
            if (Raylib.IsKeyPressed(KeyboardKey.F11))
            {
                ToggleFullscreen();
            }
            try
            {
                Update();
                Draw();
            }
            catch (Exception error)
            {
                // El error se anota ya con sala/jugador/ultimos eventos; Main
                // no lo repite (ErrorLog.WasLogged).
                if (!ErrorLog.WasLogged(error))
                {
                    ErrorLog.Write("bucle principal (Update/Draw)", error);
                }
                throw;
            }
            if (!windowShown)
            {
                // El primer frame ya esta dibujado y presentado (EndDrawing):
                // ahora si se muestra la ventana (glfwShowWindow) y se pide el
                // foco. Nunca se ha visto antes: nace oculta.
                windowShown = true;
                Raylib.ClearWindowState(ConfigFlags.HiddenWindow);
                WindowFocus.BringToFront(windowHandle);
                Log($"ventana mostrada tras el primer frame " +
                    $"visible={WindowFocus.IsVisible(windowHandle)} " +
                    $"hwnd={windowHandle}");
            }
            // Re-aplicar el cursor transparente: Windows lo restaura al mover
            // el raton o al recuperar el foco.
            SystemCursor.Apply();
            if (_debugExitMs > 0 &&
                _clock.Elapsed.TotalMilliseconds >= _debugExitMs)
            {
                break;
            }
            // --play: al acabar el guion y quedar la sala en reposo, se cierra.
            if (_playScript && _playSteps.Count == 0 && PlayIdle())
            {
                if (_playDoneSince < 0)
                {
                    _playDoneSince = _clock.Elapsed.TotalSeconds;
                }
                else if (_clock.Elapsed.TotalSeconds - _playDoneSince >= 1.5)
                {
                    Log($"play fin pasos={_playIndex} sala={_roomId}");
                    break;
                }
            }
            else
            {
                _playDoneSince = -1;
            }
        }

        foreach (Sound sound in _sfxCache.Values)
        {
            Raylib.UnloadSound(sound);
        }
        if (_debugSaveExit)
        {
            // Pruebas por tandas: el estado de la partida se volcaba solo en
            // cambios de sala/dia, asi que un cierre a mitad de sala perdia la
            // accion (inventario, textos, objetos movidos).
            SaveState();
            Log("estado guardado al cerrar (--save-exit)");
        }
        _sfxCache.Clear();
        _speech.Dispose();
        _music.Dispose();
        Raylib.CloseAudioDevice();
        Raylib.UnloadTexture(_texture);
        Raylib.CloseWindow();
    }

    /// <summary>
    /// F11: alterna ventana 640x350 y pantalla completa. En pantalla completa
    /// se mantiene la relacion de aspecto del monitor original (640x350 en un
    /// 4:3): píxeles 1,371 más altos que anchos y bandas negras a los lados en
    /// un monitor 16:9.
    /// </summary>
    private void ToggleFullscreen()
    {
        Raylib.ToggleFullscreen();
        _fullscreenMode = Raylib.IsWindowFullscreen();
        UpdateScreenTransform();
        Log($"pantalla completa={_fullscreenMode} " +
            $"{Raylib.GetScreenWidth()}x{Raylib.GetScreenHeight()} " +
            $"escala={_screenScaleX:0.###}x{_screenScaleY:0.###} " +
            $"aspecto={(_crtAspect ? "4:3" : "640:350")}");
    }

    /// <summary>
    /// Estirado vertical del pixel del original: el búfer es 640x350 (1,829:1)
    /// y se presentaba en un monitor 4:3 (1,333:1), asi que cada pixel era
    /// 1,371 veces mas alto que ancho. Ver DOCUMENTS/01-GRAFICOS.md.
    /// </summary>
    private const float CrtPixelStretch = (640f / 350f) / (4f / 3f);

    /// <summary>Calcula escala y desplazamiento del marco 640x350 en pantalla.</summary>
    private void UpdateScreenTransform()
    {
        if (!_fullscreenMode)
        {
            // En ventana se mantiene 1 pixel de juego = 1 pixel de pantalla
            // (las capturas y las pruebas comparan el búfer a 640x350).
            _screenScaleX = 1f;
            _screenScaleY = 1f;
            _screenOffsetX = 0f;
            _screenOffsetY = 0f;
            return;
        }

        float width = Raylib.GetScreenWidth();
        float height = Raylib.GetScreenHeight();
        float stretch = _crtAspect ? CrtPixelStretch : 1f;
        _screenScaleX = MathF.Min(width / Screen.Width,
                                  height / (Screen.Height * stretch));
        _screenScaleY = _screenScaleX * stretch;
        _screenOffsetX = (width - Screen.Width * _screenScaleX) / 2f;
        _screenOffsetY = (height - Screen.Height * _screenScaleY) / 2f;
    }

    /// <summary>
    /// Raton en coordenadas del juego (640x350). En ventana coincide con
    /// `GetMousePosition`; en pantalla completa deshace la escala (X e Y
    /// pueden diferir) y el centrado.
    /// </summary>
    private Vector2 MouseGame()
    {
        Vector2 mouse = Raylib.GetMousePosition();
        if (_screenScaleX == 1f && _screenScaleY == 1f &&
            _screenOffsetX == 0f && _screenOffsetY == 0f)
        {
            return mouse;
        }
        return new Vector2((mouse.X - _screenOffsetX) / _screenScaleX,
                           (mouse.Y - _screenOffsetY) / _screenScaleY);
    }

    /// <summary>
    /// Equivalente a `FUN_1e10_28bf`: al cambiar de mundo recarga el trio de
    /// recursos (jugador, cursor/inventario y marco). El original solo recarga
    /// cuando el estado `0x5930` (1 = humano, 2 = Giger) difiere del mundo de
    /// la sala (`FUN_1e10_2798`).
    /// </summary>
    private void UpdateWorldAssets(int roomId)
    {
        bool giger = WorldAssets.IsGiger(roomId);
        if (_worldAssetsLoaded && giger == _gigerWorld)
        {
            return;
        }
        _worldAssetsLoaded = true;
        _gigerWorld = giger;
        string playerName = WorldAssets.PlayerNsp(roomId);
        string baseName = WorldAssets.BaseNsp(roomId);
        _playerSet = SpriteSet.LoadFile(
            Path.Combine(_gameDir, "ROOM", playerName));
        string basePath = Path.Combine(_gameDir, "ROOM", baseName);
        _cursorSet = File.Exists(basePath)
            ? CursorSprites.Load(Path.Combine(_gameDir, "ROOM"), baseName)
            : null;
        Log($"mundo={(giger ? "giger" : "humano")} jugador={playerName} " +
            $"cursor={baseName}");
    }

    private void LoadRoom(int roomId)
    {
        _roomId = roomId;
        _lastPointerProbe = null;
        UpdateWorldAssets(roomId);
        _room = RoomDefinition.LoadFile(
            Path.Combine(_gameDir, "ROOM",
                $"ROOM{RoomDefinition.FileRoomNumber(roomId)}.ROM"));
        _arrivalPending = false;
        // darkseed.cpp:1065-1073 (loadRoom): en cada carga se rearman los
        // avisos de la sala y los paquetes 31..33 que quedaron en la sala 99
        // (entregados mientras el jugador estaba en ROOM10) pasan a ROOM10.
        _printedComeHereDawson = false;
        _state.SetObjectRunningCode(53, 0);
        _state.SetObjectRunningCode(72, 0);
        _state.SetObjectVar(56, 0);
        // darkseed.cpp:1067-1068: el contador de la sala 33 no arrastra 101.
        if (roomId == 33 && _state.ObjectVar(62) == 101)
        {
            _state.SetObjectVar(62, 0);
        }
        // darkseed.cpp:1074-1079: los avisos de "manana" (28/29) pasan de 1
        // a 2 en cuanto se carga cualquier sala.
        if (_state.ObjectVar(28) == 1)
        {
            _state.SetObjectVar(28, 2);
        }
        if (_state.ObjectVar(29) == 1)
        {
            _state.SetObjectVar(29, 2);
        }
        for (int packageObj = 31; packageObj < 34; packageObj++)
        {
            if (_state.GetMoveObjectRoom(packageObj) == 99)
            {
                _state.SetMoveObjectRoom(packageObj, 10);
                Log($"paquete {packageObj}: sala 99 -> 10");
            }
        }
        // room.cpp:265-267: con objectVar[22] > 2 la sala 61 usa otro mapa de
        // transitabilidad (ROOM61A.ROM); el resto de la sala no cambia.
        if (roomId == 0x3D && _state.ObjectVar(22) > 2)
        {
            string alternate = Path.Combine(
                _gameDir, "ROOM", "ROOM61A.ROM");
            if (File.Exists(alternate))
            {
                _room.LoadWalkableMap(alternate);
                Log($"sala=61 mapa=ROOM61A.ROM o22={_state.ObjectVar(22)}");
            }
            else
            {
                Log($"sala=61 mapa=ROOM61A.ROM ausente " +
                    $"o22={_state.ObjectVar(22)}");
            }
        }
        int movedConnectors = _room.DisableConnectorsForMovedObjects(_state);
        if (movedConnectors > 0)
        {
            Log($"sala={roomId} conectores_desactivados={movedConnectors}");
        }
        // room.cpp:897-898: en la sala 61 los hotspots del baul (42 cerradura,
        // 22 asa) no son los del ROM; drawTrunk los recoloca cada frame con
        // updateRoomObj. Se aplican ya al cargar para que el primer clic use
        // las cajas buenas.
        RoomTrunk.UpdateHotspots(_room, roomId, _state.ObjectVar(22));
        RoomLocationSprites.UpdateJailHotspots(_room, roomId, _state);
        var frame = Picture.Load(
            Path.Combine(_gameDir, "PICTURE", WorldAssets.FramePic(roomId)));
        var picture = Picture.Load(
            Path.Combine(_gameDir, "PICTURE", _room.PictureName));
        // FUN_1e10_1eb3 + FUN_1e10_0b01: la paleta es la de la base de
        // fichero (room19 en 19/20/22) y, si el .PAL falta (ROOM21.PAL en
        // este CD), el EXE conserva la paleta anterior sin error.
        string palettePath = Path.Combine(_gameDir, "PICTURE",
            $"ROOM{RoomDefinition.FileRoomNumber(roomId)}.PAL");
        if (File.Exists(palettePath))
        {
            _palette = Palette.LoadFile(palettePath);
        }
        else
        {
            _palette ??= Palette.FromColors(new Rgb[Palette.ColorCount]);
            Log($"paleta ausente {Path.GetFileName(palettePath)}: " +
                "se conserva la anterior (FUN_1e10_0b01)");
        }
        _basePalette = _palette;
        _background = new Screen();
        _background.ComposeRoom(frame, picture);
        _screen = new Screen();
        _path = [];
        // room.cpp:119-121: al cargar la sala se cancela la caminata y el giro
        // pendientes del jugador.
        _player.StopWalking();
        _player.Room = roomId;

        _placement ??= ObjectPlacement.Load(Path.Combine(_gameDir, "ROOM"));
        string spriteBase = RoomSpriteBase(roomId);
        (int scaleX, int scaleY) = _catalog.GetRoomScale(roomId);
        _roomObjects = RoomObjects.Build(
            roomId, _room, Path.Combine(_gameDir, "ROOM"), _objectCache,
            spriteBase, scaleX, scaleY);

        LoadLocationSprites(roomId, spriteBase);

        // darkseed.cpp:1092-1094: al entrar en la comisaria con la pistola
        // aun colocada en la sala (moveObjectRoom(28) != 255) el sargento
        // detiene a Mike con la animacion tipo 39 de room15.nsp.
        if (roomId == 15 && _state.GetMoveObjectRoom(28) != 255)
        {
            _animation.Setup(1, 39);
            Log($"sala=15 detencion: moveObjectRoom(28)=" +
                $"{_state.GetMoveObjectRoom(28)} anim=39");
        }

        // room.cpp:270-273: al cargar ROOM10 de dia 3 pasadas las 11:00 o con
        // objectVar[88] != 0, el coche de policia queda activo (room15.nsp ya
        // se ha cargado como location sprites por RoomSpriteBase).
        if (roomId == 10 &&
            ((_state.Day == 3 && _state.TimeInSeconds > 39600) ||
             _state.ObjectVar(88) != 0))
        {
            _state.SetObjectRunningCode(72, 1);
            Log($"sala=10 policia: codigo 72=1 dia={_state.Day} " +
                $"hora={_state.TimeInSeconds} o88={_state.ObjectVar(88)}");
        }

        int nonzero = 0;
        Span<bool> seen = stackalloc bool[16];
        foreach (byte px in _background.Pixels)
        {
            if (px != 0)
            {
                nonzero++;
            }
            seen[px & 15] = true;
        }
        int colors = 0;
        for (int i = 0; i < 16; i++)
        {
            if (seen[i])
            {
                colors++;
            }
        }
        Rgb c1 = _palette[1];
        Rgb c2 = _palette[2];
        Log($"sala={roomId} pic={_room.PictureName} colores={colors} " +
            $"noNegros={nonzero} pal1={c1.R},{c1.G},{c1.B} pal2={c2.R},{c2.G},{c2.B} " +
            $"objetos={_roomObjects.Count} escala={scaleX},{scaleY}");
    }

    /// <summary>
    /// Nombre base de los sprites de objeto de la sala (room.cpp:559-564):
    /// 20 y 22 comparten room19; la sala 10 usa room15 de dia 3 pasadas las
    /// 11:00 o con objectVar[88] (room.cpp:269-272).
    /// </summary>
    private string RoomSpriteBase(int roomId)
    {
        string baseName = roomId is 20 or 22 ? "room19" : $"room{roomId}";
        if (roomId == 10 &&
            ((_state.Day == 3 && _state.TimeInSeconds > 39600) ||
             _state.ObjectVar(88) != 0))
        {
            baseName = "room15";
        }
        return baseName;
    }

    /// <summary>
    /// `Room::loadLocationSprites` (room.cpp:1481-1487) con el nombre de
    /// `getRoomFilenameBase` (room.cpp:559-564): `room<n>.nsp` (20 y 22 usan
    /// room19). Inicializa `_locObjFrameTimer[i]` con `_frameDuration[0]`.
    /// </summary>
    private void LoadLocationSprites(int roomId, string baseName)
    {
        for (int i = 0; i < _locObjFrame.Length; i++)
        {
            _locObjFrame[i] = 0;
            _locObjFrameTimer[i] = 0;
        }

        string path = Path.Combine(_gameDir, "ROOM", baseName + ".NSP");
        if (!File.Exists(path))
        {
            _locationAnim = null;
            Log($"locationSprites: falta {baseName}.NSP (sala {roomId})");
            return;
        }

        if (!_objectCache.TryGetValue(baseName, out ObjectAnimation? animation))
        {
            animation = ObjectAnimation.Load(
                Path.Combine(_gameDir, "ROOM"), baseName);
            _objectCache[baseName] = animation;
        }

        _locationAnim = animation;
        int count = Math.Min(animation.TotalAnims, _locObjFrameTimer.Length);
        for (int i = 0; i < count; i++)
        {
            _locObjFrameTimer[i] = animation.FrameDuration(i, 0);
        }
        Log($"locationSprites: {baseName}.NSP anims={animation.TotalAnims} " +
            $"sprites={animation.Set.Sprites.Length}");
    }

    /// <summary>
    /// `changeToRoom` (darkseed.cpp:1176-1206): decide donde aparece el
    /// jugador en la sala nueva. La tabla `_room1` (RoomDefinition.Areas) de la
    /// sala nueva guarda, por sala de origen, la caja de llegada y la
    /// direccion: el jugador aparece en (x + w/2, y) mirando direction ^ 2
    /// (el beamer 41&lt;-&gt;44 usa direction tal cual, darkseed.cpp:1183).
    /// Despues `Player::updatePlayerPositionAfterRoomChange` ajusta la Y.
    /// </summary>
    /// <summary>
    /// Las reglas `load` de 74b9 (puertas y hotspots) arrancan una animacion
    /// del jugador: `_player->loadAnimations(nsp)` + `setupOtherNspAnimation`
    /// (darkseed.cpp:743-808, 1137-1187). El `.OBT` del mismo nombre da los
    /// frames, deltas y duraciones.
    /// </summary>
    private void StartPlayerAnimation(string nsp, int type, int slot)
    {
        _animation.Load(nsp);
        _animation.Setup(slot, type);
        Log($"animacion jugador {nsp} tipo={type} hueco={slot} " +
            $"frames={_animation.Set?.NumFrames(slot)}");
    }

    /// <summary>
    /// Ramas de llegada de `changeToRoom` (darkseed.cpp:1137-1187). Colocan al
    /// jugador en las coordenadas del original y arrancan la animacion de
    /// llegada; si una coincide, la tabla de areas no se usa (en el original
    /// son el `else if` anterior a la rama general).
    /// </summary>
    private bool TryArrivalAnimation(int room, int previous)
    {
        RoomArrival? arrival = RoomEntry.Find(room, previous, _state);
        if (arrival is not RoomArrival entry)
        {
            return false;
        }

        // darkseed.cpp:1156-1160: texto 62 y cutscene 'E' antes de dibujar.
        if (entry.Text is int text)
        {
            Log($"animacion texto={text}");
            ShowMessage(_texts.GetString(text).TrimEnd());
        }
        if (entry.Cutscene != '\0')
        {
            Log($"cutscene '{entry.Cutscene}' (llegada a sala {room})");
            StartCutscene(entry.Cutscene);
            return true;
        }
        if (entry.RunCodeObject is int runObject && entry.RunCodeValue is int runValue)
        {
            _state.SetObjectRunningCode(runObject, runValue);
        }

        if (RoomEntry.UsesRawDirection(room, previous))
        {
            // El beamer usa la tabla de areas sin el XOR 2 de la direccion.
            StartPlayerAnimation(entry.SpriteSet, entry.Type, entry.Slot);
            if (_room.TryFindEntrance(previous, out RoomArea exit))
            {
                _player.SetPosition(exit.X + exit.W / 2,
                                    Math.Min((int)exit.Y, 233));
                _player.Face(Player.FromCode(exit.Flags));
                Sprite idle = _playerSet.Sprites[_player.SpriteIndex];
                _player.UpdatePositionAfterRoomChange(_room, room, previous,
                                                      idle.Width, idle.Height);
                _currentArea = exit.Room;
            }
            return true;
        }

        // darkseed.cpp:1138-1146: primero la posicion fija de la rama y despues
        // el setup de la animacion (que puede recolocarla otra vez).
        if (entry.X is int x && entry.Y is int y)
        {
            _player.SetPosition(x, y);
        }
        if (entry.SpriteSet.Length > 0)
        {
            StartPlayerAnimation(entry.SpriteSet, entry.Type, entry.Slot);
        }
        return true;
    }

    private void PlacePlayerAfterRoomChange(int destination, bool placeDirectly)
    {
        int previous = _previousRoomId;

        // darkseed.cpp:823-825: el original para la caminata y refresca el
        // sprite antes de cambiar de sala (el ancho/alto escalado sale de ese
        // sprite).
        _player.StopWalking();
        Sprite idle = _playerSet.Sprites[_player.SpriteIndex];

        // darkseed.cpp:1137-1187: ramas de llegada con animacion propia.
        if (TryArrivalAnimation(destination, previous))
        {
            _player.SetWalkTargetHere();
            Log($"entrada sala={destination} previa={previous} animacion " +
                $"nsp={_animation.Set?.Name} tipo={_animation.Type} " +
                $"pos=({_player.X},{_player.Y}) dir={(int)_player.Facing}");
            return;
        }

        bool hasEntrance = _room.TryFindEntrance(previous, out RoomArea entrance);
        bool beamer = (previous == 41 && destination == 44) ||
                      (previous == 44 && destination == 41);
        bool useTable = !placeDirectly && hasEntrance &&
                        destination != 0x22 &&
                        (destination < 0x13 || destination > 0x17);

        int sx = _player.X;
        int sy = _player.Y;
        Direction facing = _player.Facing;
        if (beamer || useTable)
        {
            sx = entrance.X + entrance.W / 2;
            sy = Math.Min((int)entrance.Y, 233);
            facing = Player.FromCode(
                beamer ? entrance.Flags : entrance.Flags ^ 2);
        }

        _player.SetPosition(sx, sy);
        _player.Face(facing);
        if (beamer || useTable)
        {
            _player.UpdatePositionAfterRoomChange(
                _room, destination, previous, idle.Width, idle.Height);
        }
        _player.SetWalkTargetHere();
        _player.UpdateSprite();
        if (hasEntrance)
        {
            _currentArea = entrance.Room;
        }
        Log($"entrada sala={destination} previa={previous} " +
            $"area={(hasEntrance ? entrance.Room : -1)} " +
            $"pos=({_player.X},{_player.Y}) dir={(int)_player.Facing}");
    }

    private void Update()
    {
        UpdateScreenTransform();
        // darkseed.cpp:191: _counter_2c85_888b incrementa en cada vuelta.
        _locationFrameTick = (_locationFrameTick + 1) & 0xff;
        // Menu del icono 4: loadMenu() es bloqueante en el original; aqui el
        // bucle principal sigue dibujando el menu hasta que se elige una accion.
        if (_menuMode != MenuMode.None)
        {
            UpdateMenu();
            return;
        }

        // runDrekethSequence: bloquea la sala y avanza a 60 Hz (waitxticks(1)).
        // El original dibuja sobre el frame ya compuesto (sin recomponer la
        // sala), asi que aqui solo se presenta la pantalla de Dreketh.
        if (_drekethActive)
        {
            _music.Update();
            _speech.Update();
            StepDreketh();
            if (_drekethScreen is not null)
            {
                _screen.BlitFrom(_drekethScreen);
            }
            // runDrekethSequence no oculta el cursor (stuffPlayer si lo hace).
            Vector2 drekethMouse = MouseGame();
            DrawCursor((int)drekethMouse.X, (int)drekethMouse.Y);
            return;
        }

        // Fundido a negro de la cutscene 'Z' (64 pasos de 16 ms).
        if (_fadingToBlack)
        {
            StepFadeToBlack();
            return;
        }

        // Secuenciador MIDI: fundidos y bucle de la musica de sala.
        _music.Update();
        _speech.Update();

        // darkseed.cpp:2159-2163: motor en marcha (o71 == 2) en el garaje
        // o en el coche: sfx 51 cada >11 frames del contador global.
        if ((_roomId == 33 || _roomId == 34) &&
            _state.ObjectVar(71) == 2 && ++_carEngineTimer > 11)
        {
            PlaySfx(51);
            _carEngineTimer = 0;
        }

        // darkseed.cpp:2151-2158: capullos (ROOM38, sfx 23 cada 32) y
        // sanguijuela (ROOM45, sfx 10 cada 64) segun _soundTimer.
        // darkseed.cpp:2134-2138: motor de la nave (ROOM46/60, sfx 9 cada
        // 16) con la palanca encendida (o57 == 1).
        _soundTimer++;
        if (_roomId == 38 && (_soundTimer & 31) == 0)
        {
            PlaySfx(23);
        }
        else if (_roomId == 45 && (_soundTimer & 63) == 0)
        {
            PlaySfx(10);
        }
        else if ((_roomId == 46 || _roomId == 60) &&
                 (_soundTimer & 15) == 0 && _state.ObjectVar(57) == 1)
        {
            PlaySfx(9);
        }

        // Iris de doCircles: un paso por fotograma (wait() = 16 ms).
        if (_introRing)
        {
            StepIntroRing();
        }
        if (!_debugFaded && _debugFade >= 0 &&
            _clock.Elapsed.TotalSeconds >= _debugFade)
        {
            _debugFaded = true;
            Log($"debug: startFadeOut a los {_debugFade:0.0}s");
            _music.StartFadeOut();
        }

        Vector2 mouse = MouseGame();
        int x = (int)mouse.X;
        int y = (int)mouse.Y;

        // Secuencia a pantalla completa (animation.cpp): sustituye la sala.
        FullscreenSequence? active = _sequence;
        if (active is not null)
        {
            if (active.HoldFrame)
            {
                return;
            }
            _sequenceClock += Raylib.GetFrameTime() * 1000.0;
            if (_sequenceClock > 250.0)
            {
                _sequenceClock = 250.0;
            }
            int elapsed = (int)_sequenceClock;
            if (elapsed > 0)
            {
                _sequenceClock -= elapsed;
                active.Tick(elapsed);
            }
            // Si la secuencia ha dejado paso a una cutscene, ya no esta activa.
            if (active.Finished && ReferenceEquals(_sequence, active))
            {
                EndSequence();
            }
            return;
        }

        // Cutscene de cambio de dia: sustituye la pantalla completa.
        CutscenePlayer? activeCutscene = _cutscene;
        if (activeCutscene is not null)
        {
            if (Raylib.IsMouseButtonPressed(MouseButton.Left) ||
                Raylib.IsMouseButtonPressed(MouseButton.Right) ||
                Raylib.IsKeyPressed(KeyboardKey.Space))
            {
                // 'I' salta los creditos y 'J' el embrion (cutscene.cpp).
                activeCutscene.SkipRequested = true;
            }
            // El reloj de la cutscene avanza en pasos fijos de 16 ms, como el
            // bucle original a 60 Hz, aunque el render vaya mas lento.
            _cutsceneClock += Raylib.GetFrameTime() * 1000.0;
            if (_cutsceneClock > 250.0)
            {
                _cutsceneClock = 250.0;
            }
            int steps = 0;
            while (_cutsceneClock >= 16.0 && steps < 8 &&
                   !activeCutscene.Finished)
            {
                _cutsceneClock -= 16.0;
                activeCutscene.Tick();
                steps++;
            }
            // 'I' deja paso a 'J' y 'J' llama a newGame(): en ambos casos la
            // cutscene activa ya no es la misma (o ya no hay).
            if (activeCutscene.Finished && ReferenceEquals(_cutscene, activeCutscene))
            {
                EndCutscene();
            }
            return;
        }

        if (_fullscreen is not null)
        {
            if (Raylib.IsKeyPressed(KeyboardKey.Space) ||
                Raylib.IsMouseButtonPressed(MouseButton.Left) ||
                Raylib.IsMouseButtonPressed(MouseButton.Right) ||
                PlayAutoAdvance(1.5))
            {
                Log($"cerrar {_fullscreenName}");
                _fullscreen = null;
                _fullscreenPalette = null;
                _fullscreenName = null;
            }
            ComposeFullscreen();
            return;
        }

        // FUN_1e10_0cfa: al necesitar la quinta linea de un mismo texto, el
        // original se queda dentro de FUN_14f2_566f. La sala y el cursor no
        // avanzan; solo se consume la tecla/clic que pasa de pagina.
        if (UpdateTextPageWait(x, y))
        {
            return;
        }

        CursorShape previousShape = _cursorShape;
        _cursorShape = ShapeAt(x, y);
        if (_cursorShape != previousShape)
        {
            Log($"cursor forma={CursorModes.ShapeName(_cursorShape)} " +
                $"({(int)_cursorShape}) modo={CursorModes.Name(_actionMode)} " +
                $"pos=({x},{y})");
        }

        // Gancho de pruebas: acciones con modo fijo (--actions). Se ejecutan
        // en el mismo punto que el clic sintetico, para poder encadenar
        // mirar/mano sobre el mismo objeto.
        if (_debugActions.Count > 0 &&
            _clock.Elapsed.TotalSeconds >= _nextDebugAction)
        {
            (int am, int ax, int ay) = _debugActions[0];
            _debugActions.RemoveAt(0);
            _nextDebugAction = _clock.Elapsed.TotalSeconds + 1.0;
            _actionMode = (ActionMode)am;
            _cursorShape = CursorModes.BaseShape(_actionMode);
            Log($"debug accion inyectada modo={CursorModes.Name(_actionMode)} ({ax},{ay})");
            ActionClick(ax, ay);
        }

        // Gancho de pruebas: clic sintetico a los 2.5 s y luego cada segundo.
        if (_debugClicks.Count > 0 && _clock.Elapsed.TotalSeconds >= _nextDebugClick)
        {
            (int cx, int cy) = _debugClicks[0];
            _debugClicks.RemoveAt(0);
            _nextDebugClick = _clock.Elapsed.TotalSeconds + 1.0;
            Log($"debug clic inyectado ({cx},{cy})");
            LeftClick(cx, cy);
        }

        // Guion de partida completa (--play): siguiente paso cuando la sala
        // esta en reposo.
        UpdatePlayScript();

        // Diagnostico de entrada: solo escribe cuando llega algo.
        bool rawLeft = Raylib.IsMouseButtonPressed(MouseButton.Left);
        bool rawRight = Raylib.IsMouseButtonPressed(MouseButton.Right);
        bool rawSpace = Raylib.IsKeyPressed(KeyboardKey.Space);
        if (rawLeft || rawRight || rawSpace)
        {
            Log($"entrada izq={rawLeft} der={rawRight} space={rawSpace} " +
                $"raw=({(int)Raylib.GetMousePosition().X}," +
                $"{(int)Raylib.GetMousePosition().Y}) pos=({x},{y}) " +
                $"escala={_screenScaleX:0.###}x{_screenScaleY:0.###} " +
                $"off=({_screenOffsetX:0.#}," +
                $"{_screenOffsetY:0.#}) foco={Raylib.IsWindowFocused()} " +
                $"consola=\"{_console.DebugText()}\"");
        }

        // Durante una animacion el original ignora raton y teclado.
        // darkseed.cpp:343-346: ademas, `zeroMouseButtons` anula los clics en
        // el paseo nocturno y en ROOM10 con el coche de policia activo al oeste
        // de x=369 (o88 != 0).
        bool mouseBlocked = _player.IsAutoWalkingToBed ||
            (_roomId == 10 && _player.X < 369 &&
             _state.ObjectVar(88) != 0);
        if (!_animation.IsPlaying)
        {
            if (Raylib.IsMouseButtonPressed(MouseButton.Right) && !mouseBlocked)
            {
                RightClick(x, y);
            }
            if (Raylib.IsMouseButtonPressed(MouseButton.Left) && !mouseBlocked)
            {
                LeftClick(x, y);
            }
        }

        _logicAccum += Raylib.GetFrameTime();
        if (_logicAccum > LogicStep * 4)
        {
            _logicAccum = LogicStep * 4;
        }
        bool tick = _logicAccum >= LogicStep;
        if (tick)
        {
            _logicAccum -= LogicStep;

            // darkseed.cpp:227-287: reloj, paquete/timbre y campanadas. Va al
            // principio del bloque de 10.4 Hz, como en el original.
            UpdateGameClock();
            UpdateDelbert();

            if (_introRing)
            {
                // doCircles solo dibuja y espera: no avanza la animacion.
            }
            else if (_animation.IsPlaying)
            {
                // Durante una animacion el jugador no camina: los deltas del
                // .OBT mueven la posicion (Animation::updateAnimation).
                _path = [];
                _animation.Update();
            }
            else if (_player.Turning)
            {
                // darkseed.cpp:529-535: el giro consume el tick y regresa; no
                // se camina ni se ejecuta la accion pendiente en ese frame.
                _player.Update(_room);
                _stuckTicks = 0;
            }
            else if (_path.Count > 0)
            {
                // darkseed.cpp:548-549: caminando, el contador vuelve a 0.
                _locationFrameTick = 0;
                bool moved = _player.Update(_room);
                if (moved || _player.Turning)
                {
                    _stuckTicks = 0;
                    _lastPosition = (_player.X, _player.Y);
                }
                else if ((_player.X, _player.Y) == _lastPosition)
                {
                    _stuckTicks++;
                }
                else
                {
                    _stuckTicks = 0;
                    _lastPosition = (_player.X, _player.Y);
                }
                if ((((_player.AtTarget && !_player.Turning) &&
                      !_player.HasPathRemaining) ||
                     _stuckTicks >= 6))
                {
                    _path = [];
                    _stuckTicks = 0;
                    if (_player.IsAutoWalkingToBed)
                    {
                        // El paseo nocturno no ejecuta la accion pendiente:
                        // encadena el siguiente tramo o se acuesta. Pero si la
                        // llegada era a una puerta armada, primero hay que
                        // girar y comprobar el area de salida (TryDoor); si no,
                        // el jugador se queda repitiendo el mismo camino.
                        _pendingFace = null;
                        _arrivalPending = false;
                        if (_doorEnabled || _doorCheckPending)
                        {
                            CompleteArrival();
                        }
                        else
                        {
                            ContinueAutoWalk();
                        }
                    }
                    else if (_pendingFace is int face)
                    {
                        _pendingFace = null;
                        _player.TurnTo(Player.FromCode(face));
                        // Aunque no haga falta girar, la accion espera al
                        // siguiente tick (changeDirection + return original).
                        _arrivalPending = true;
                    }
                    else
                    {
                        CompleteArrival();
                    }
                }
            }
            else if (_arrivalPending)
            {
                CompleteArrival();
            }
            else if (_doorCheckPending)
            {
                // 74b9:289-311: el giro a la direccion del area de salida
                // termina en un frame y la comprobacion de areas se hace en el
                // siguiente (0x5CF6).
                TryDoor();
            }

            // darkseed.cpp:288-295: al pasar de las 22:00 (79199) y antes del
            // dia 3, Mike vuelve solo a la cama (salas 0..9, 13, 61, 62).
            UpdateNightBedtime();
            // darkseed.cpp:2476-2483: Dreketh en la sala 55.
            UpdateDrekethTrigger();
            UpdateAutoWalkSecretDoors();
            // darkseed.cpp:2486-2511: contador del telefono que suena.
            UpdatePhoneRinging();
            // handleInput: llegada a la cama y siguiente tramo del paseo.
            UpdateAutoWalk();
            // darkseed.cpp:2411-2415 y 2432-2467: policia de ROOM10.
            UpdateRoom10Police();
            // darkseed.cpp:205-224 (gameLoop): captura en ROOM57 desde la 54.
            UpdateRoom57Capture();

            foreach (RoomObject roomObject in _roomObjects)
            {
                // room.cpp:943-945: en ROOM17, mientras dura la animacion 19
                // (libro reservado) y el bibliotecario esta en el frame 4, el
                // hueco 0 no avanza: el que avanza es el hueco 1 (la entrega
                // del libro). El avance va en el tick de logica, no en el
                // dibujo, para que el ritmo sea el mismo que el original.
                if (_roomId == 17 && roomObject.Slot == 0 &&
                    _animation.IsPlaying && _animation.Type == 19 &&
                    roomObject.Motion.Index == 4)
                {
                    _animation.AdvanceLocationFrame(roomObject.Slot + 1);
                    continue;
                }
                if (roomObject.Motion.Tick())
                {
                    PlayRoomObjectSound(roomObject);
                }
            }
            // darkseed.cpp:358: updateHeadache() va al final del bloque de
            // logica de 10.4 Hz, justo antes de handleInput().
            UpdateHeadache();
        }

        ComposeScene(x, y);
    }

    /// <summary>
    /// Compone el frame indexado de la sala y dibuja consola, inventario y
    /// cursor. Se extrae de Update para poder refrescar una pagina de texto
    /// mientras la logica de sala esta congelada.
    /// </summary>
    private void ComposeScene(int x, int y)
    {
        _screen = new Screen();
        _screen.BlitFrom(_background);

        var queue = new DrawQueue();
        // room.cpp:905-939 (caso 1/3): los conectores tipo 1/3 son sprites de
        // CBASE/GBASE (`_baseSprites`), no del NSP de la sala. Es la cuerda de
        // ROOM02 (conn[7] id=23), entre otros.
        //
        // En ROOM61 drawTrunk corre justo antes del bucle de conectores y deja
        // `_sprite_y_scaling_threshold_maybe` en 240 (room.cpp:1379-1381), asi
        // que el reloj (conn[0] id=35) siempre se coloca con 240, aunque la
        // animacion 18 (empujar) haya fijado 203/196/175 para el jugador.
        int connectorThreshold = _roomId == RoomTrunk.RoomId
            ? RoomScaling.SpriteYScalingThreshold
            : _animation.Threshold;
        if (_cursorSet is not null)
        {
            RoomConnectorSprites.Add(
                queue, _roomId, _room, _cursorSet, _state.ObjectVar(86),
                connectorThreshold);
            // room.cpp:1135-1142: objetos movidos (paquetes 31..33 de ROOM10)
            // con el sprite de CBASE/GBASE y profundidad 255.
            int movedDbg = RoomMovedObjects.Add(
                queue, _roomId, _state, _cursorSet, connectorThreshold);
            if (_roomId == 10 && !_loggedMovedDbg)
            {
                _loggedMovedDbg = true;
                Log($"dbg movidos={movedDbg} m31={_state.GetMoveObjectRoom(31)} " +
                    $"has31={_cursorSet.Has(31)} thr={connectorThreshold} " +
                    $"pos={_state.GetMoveObjectPosition(31)} q={queue.Count}");
            }
        }
        // room.cpp:897-898 / 1353-1393: el baul movible de ROOM61 no esta en la
        // tabla de objetos; drawTrunk lo dibuja con el sprite 0/1 de ROOM61.NSP
        // y recoloca sus hotspots (42/22) segun o22.
        RoomTrunk.UpdateHotspots(_room, _roomId, _state.ObjectVar(22));
        RoomTrunk.AddDraw(
            queue, _roomId, _locationAnim?.Set,
            _state.ObjectVar(22), _state.ObjectVar(42));
        // room.cpp:1161-1186: al abrir una puerta secreta, el sprite 0 del NSP
        // de la sala (`_locationSprites`) tapa la puerta cerrada del .PIC.
        RoomLocationSprites.AddSecretDoor(
            queue, _roomId, _locationAnim?.Set,
            _state.ObjectVar(59), _state.ObjectVar(78));
        // room.cpp:1165-1168: pie de la cama de ROOM0 mientras el jugador esta
        // en una animacion (despertar/dormir). Durante el iris no se dibuja
        // porque doCircles no llama a runRoomObjects.
        RoomLocationSprites.AddBedFootboard(
            queue, _roomId, _locationAnim?.Set, _animation.IsPlaying, _intro);
        // room.cpp:1152-1156: almohada de la celda (ROOM30, o29 == 2).
        RoomLocationSprites.AddJailPillow(
            queue, _roomId, _locationAnim?.Set, _state.ObjectVar(29));
        // room.cpp:1148-1151: pantalla de acceso (ROOM56, o187 == 1).
        RoomLocationSprites.AddArchivesScreen(
            queue, _roomId, _locationAnim?.Set, _state.ObjectVar(187));
        // room.cpp:1144-1147: barrotes abiertos de la celda (ROOM59, o190 > 1).
        RoomLocationSprites.AddCellOpenBars(
            queue, _roomId, _locationAnim?.Set, _state.ObjectVar(190));
        // room.cpp:1255-1258: hueco de la roca (ROOM62, o25 != 0).
        RoomLocationSprites.AddCellarRockHole(
            queue, _roomId, _locationAnim?.Set, _state.ObjectVar(25));
        // darkseed.cpp:2427-2430: sargento en la celda (ROOM30, rc53 1/2).
        RoomLocationSprites.AddJailSergeant(
            queue, _roomId, _animation.Set,
            _state.GetObjectRunningCode(53),
            _animation.Set is null ? -1 : _animation.CurrentFrameNo(0));
        // room.cpp:1234-1243: sprites del coche en el garaje (ROOM33).
        RoomLocationSprites.AddGarageCarSprites(
            queue, _roomId, _locationAnim?.Set, _state.ObjectVar(101),
            _animation.IsPlaying && _animation.Type == 25);
        // room.cpp:1224-1232: guantera/encendido en el interior (ROOM34).
        RoomLocationSprites.AddCarInteriorSprites(
            queue, _roomId, _locationAnim?.Set,
            _state.ObjectVar(86), _state.ObjectVar(71));
        // room.cpp:1271-1274: palanca del observatorio en el pasillo (ROOM39).
        RoomLocationSprites.AddHallLeverSprite(
            queue, _roomId, _locationAnim?.Set, _state.ObjectVar(117));
        // darkseed.cpp:2165-2410: sprites de la secuencia Delbert/Fido.
        foreach ((Sprite spr, int dx, int dyy, int dep, bool flip) in
                 _delbertDraws)
        {
            queue.Add(dep, spr, dx, dyy, flip);
        }
        // room.cpp:1244-1250: el plano cogido deja la mesa vacia en ROOM9
        // (sprite 2 de ROOM9.NSP sobre el plano del .PIC).
        RoomLocationSprites.AddStudyDeskPatch(
            queue, _roomId, _locationAnim?.Set, _state.GetMoveObjectRoom(34));
        // room.cpp:1251-1254 y 1305-1308: el espejo del salon (ROOM7) esta
        // roto (sprite 8) hasta usar el trozo, y con o137 == 2 se pinta el
        // reflejo (sprite 12 del set del jugador) en (428,78).
        RoomLocationSprites.AddLivingRoomMirrorPatch(
            queue, _roomId, _locationAnim?.Set, _state.ObjectVar(137));
        RoomLocationSprites.AddLivingRoomReflection(
            queue, _roomId, _playerSet, _state.ObjectVar(137));
        // room.cpp:1275-1304: estado de armarios/horno/estante y goteo del
        // grifo de la cocina (ROOM8).
        RoomLocationSprites.AddKitchenSprites(
            queue, _roomId, _locationAnim?.Set, _state, _locationFrameTick);
        // room.cpp:1259-1274: cartel de la tienda de ROOM11 y escaparate de
        // ROOM64 solo pasadas las 18:00.
        RoomLocationSprites.AddStreetNightSprites(
            queue, _roomId, _locationAnim?.Set, _state.TimeInSeconds);
        // room.cpp:1196-1199: cuerda atada al poste del balcon de ROOM13.
        RoomLocationSprites.AddRopeBalcony(
            queue, _roomId, _locationAnim?.Set, _state.ObjectVar(23));
        // room.cpp:1200-1226: sigilos del mausoleo y tomo de ROOM14.
        RoomLocationSprites.AddTuttleTome(
            queue, _roomId, _locationAnim?.Set,
            _state.ObjectVar(66), _state.ObjectVar(67), _state.ObjectVar(68),
            _state.ObjectVar(99),
            _animation.IsPlaying && _animation.Type == 23,
            () =>
            {
                _animation.AdvanceLocationFrame(0);
                return _animation.ObjRestarted ? 9 : _animation.LocationFrameNo(0);
            });
        // room.cpp:1187-1190: sprite fijo 21 de ROOM17 (27x125) en (69,91).
        RoomLocationSprites.AddLibraryForeground(
            queue, _roomId, _locationAnim?.Set);
        // darkseed.cpp:2439-2441: coche de policia de ROOM10 (sprite 4 de
        // room15.nsp, profundidad 224) mientras el jugador no esta detenido.
        AddRoom10Police(queue);
        int playerSpriteWidth = _playerSet.Sprites[_player.SpriteIndex].Width;
        int objectVar141 = _state.ObjectVar(141);
        int objectVar79 = _state.ObjectVar(79);
        foreach (RoomObject roomObject in _roomObjects)
        {
            // room.cpp:946-949 y 997-1006: en ROOM16, durante el pago
            // (animacion 35), el dependiente (tipo 2, slot 4) se dibuja con los
            // frames de la animacion 5 del jugador (givclerk.nsp) y se avanza
            // su contador con `nextFrame(5)`; sin esto se quedaba el sprite
            // estatico del NSP de la sala.
            if (_roomId == 16 && roomObject.Slot == 4 && _animation.IsPlaying &&
                _animation.Type == 35 && _animation.Set is ObjectAnimation clerkAnim)
            {
                int clerkFrame = _animation.NextFrame(5);
                SpriteSet clerkSet = clerkAnim.Set;
                if (clerkFrame >= 0 && clerkFrame < clerkSet.Sprites.Length)
                {
                    queue.Add(240 - 255, clerkSet.Sprites[clerkFrame],
                              roomObject.X, roomObject.Y);
                }
                continue;
            }
            SpriteSet set = roomObject.Motion.Animation.Set;
            int index = roomObject.Motion.Frame;
            // room.cpp:943-945: ROOM17, con la animacion 19 (libro reservado)
            // en curso y el bibliotecario en el frame 4, se avanza el contador
            // del hueco siguiente y se dibuja su frame (entrega del libro).
            if (_roomId == 17 && _animation.IsPlaying && _animation.Type == 19 &&
                roomObject.Motion.Index == 4)
            {
                // El avance del hueco 1 se hace en el tick de logica
                // (Game.Update), como room.cpp:944; aqui solo se elige su
                // frame para dibujar.
                index = _animation.LocationFrameNo(roomObject.Slot + 1);
            }
            if (index < 0 || index >= set.Sprites.Length)
            {
                continue;
            }
            Sprite sprite = set.Sprites[index];
            // room.cpp:1082-1102: los objetos de un solo frame solo se dibujan
            // cuando el jugador se solapa en X (oclusores delante de el).
            if (!RoomDepths.ShouldDraw(
                    _roomId, roomObject, sprite.Width, _player.X,
                    playerSpriteWidth, _animation.IsPlaying, objectVar141,
                    objectVar79, _state.TimeInSeconds,
                    _state.ObjectVar(28), _state.ObjectVar(48),
                    _previousRoomId))
            {
                continue;
            }
            // room.cpp:1119-1124: en ROOM57 viniendo de la 54, el sprite
            // dibujado (< 6) queda en o56 (y 6 si la animacion se reinicia).
            if (_roomId == 57 && _previousRoomId == 54 && index < 6)
            {
                _state.SetObjectVar(56, index);
                if (roomObject.Motion.Restarted)
                {
                    _state.SetObjectVar(56, 6);
                }
            }
            // Room::runRoomObjects (caso 2): la clave es 240 - profundidad y
            // la profundidad usa el borde inferior del sprite dibujado.
            int depth = RoomDepths.Type2(
                _roomId, roomObject.Y + sprite.Height, roomObject.Slot);
            // En la sala 5, con la animacion de escaleras (tipo 7), el objeto
            // pasa a profundidad 1 (delante de todo).
            if (_roomId == 5 && _animation.IsPlaying && _animation.Type == 7)
            {
                depth = 1;
            }
            queue.Add(240 - depth, sprite, roomObject.X, roomObject.Y);
        }

        // El original dibuja al jugador siempre por FUN_1e10_5292, tambien en
        // idle: BuildDrawList reproduce el parpadeo de la cinta y elige el
        // sprite con _player->_frameIdx (aqui Player.SpriteIndex).
        foreach (AnimationSprite entry in _animation.BuildDrawList())
        {
            if (entry.Frame < 0 || entry.Frame >= entry.Set.Sprites.Length)
            {
                continue;
            }
            // FUN_143e_03ae ordena por profundidad (0xF0 - y) y FUN_143e_060b
            // dibuja de mayor a menor; la cola ordena por Y ascendente, asi que
            // se invierte la clave para conservar el orden del original.
            queue.AddSized(240 - entry.Depth, entry.Set.Sprites[entry.Frame],
                           entry.X, entry.Y, entry.Width, entry.Height,
                           entry.Mirrored);
        }

        // FUN_1e10_5292:65-71: en la sala 5, con las escaleras (tipos 6/7), el
        // recorte inferior del blitter baja a 0xD0 = 208 (hueco de la escalera).
        ClipRect clip = DrawQueue.RoomClip;
        if (_animation.IsPlaying && _animation.Type is 6 or 7 && _roomId == 5)
        {
            clip = clip with { Height = 0xD0 - clip.Y };
        }
        queue.Flush(_screen, clip);

        // darkseed.cpp:2656-2666: la consola forma parte de la captura que el
        // iris va descubriendo, asi que se dibuja antes del recorte.
        _console.Draw(_screen, _dialogFont);

        // Dreketh: el primer frame normal (fondo + objetos + jugador + consola)
        // se congela y la secuencia dibuja encima; el original nunca limpia.
        if (_drekethActive)
        {
            if (_drekethScreen is null)
            {
                _drekethScreen = new Screen();
                _drekethScreen.BlitFrom(_screen);
            }
            _screen.BlitFrom(_drekethScreen);
            return;
        }

        // Iris de doCircles: solo se ve el circulo ya revelado.
        if (_introRing)
        {
            ApplyIntroRing(_screen, _introRadius);
        }

        DrawInventory(x, y);

        // El menu se compone despues de la barra y antes del cursor: loadMenu
        // copia la pantalla actual y dibuja su propio cursor.
        if (_menuRequested)
        {
            _menuRequested = false;
            OpenMenu();
        }
        DrawCursor(x, y);
    }

    /// <summary>
    /// Barra de inventario (inventory.cpp:100-130): se oculta mientras el
    /// cursor esta en el area de juego con un modo basico, durante las
    /// animaciones y en las secuencias de guion 141=1..3.
    /// </summary>
    private void DrawInventory(int x, int y)
    {
        bool hidden = ((int)_actionMode <= 4 && y > InventoryBar.BarHeight) ||
                      _animation.IsPlaying ||
                      (_state.ObjectVar(141) is >= 1 and <= 3);
        if (hidden)
        {
            _inventoryBar.Visible = false;
            return;
        }
        if (_cursorSet is null)
        {
            return;
        }
        _inventoryBar.Visible = true;
        for (int i = 0; i < _inventoryBar.NumIcons; i++)
        {
            int icon = _inventoryBar.Icon(i);
            int spriteIndex = icon is InventoryBar.LeftArrow or InventoryBar.RightArrow
                ? icon
                : icon + InventoryBar.IconSpriteOffset;
            if (_actionMode == (ActionMode)icon && (int)_actionMode > 4 &&
                _cursorSet.Has(InventoryBar.SelectionSprite))
            {
                Sprite selection = _cursorSet.Get(InventoryBar.SelectionSprite);
                (int sx, int sy) = _inventoryBar.SelectionPosition(i, selection.Height);
                BlitSprite(selection, sx, sy);
            }
            if (!_cursorSet.Has(spriteIndex))
            {
                continue;
            }
            Sprite sprite = _cursorSet.Get(spriteIndex);
            (int ix, int iy) = _inventoryBar.IconPosition(i, sprite.Height);
            BlitSprite(sprite, ix, iy);
        }
    }

    private void BlitSprite(Sprite sprite, int x, int y)
    {
        for (int sy = 0; sy < sprite.Height; sy++)
        {
            int dy = y + sy;
            if (dy < 0 || dy >= Screen.Height)
            {
                continue;
            }
            for (int sx = 0; sx < sprite.Width; sx++)
            {
                int dx = x + sx;
                if (dx < 0 || dx >= Screen.Width)
                {
                    continue;
                }
                byte pixel = sprite.GetPixel(sx, sy);
                if (pixel == SpriteSet.TransparentIndex)
                {
                    continue;
                }
                _screen.Pixels[dy * Screen.Width + dx] = pixel;
            }
        }
    }

    /// <summary>Copia el sprite del cursor sobre la pantalla indexada.</summary>
    private void DrawCursor(int x, int y)
    {
        if (!_cursorVisible)
        {
            return;
        }
        if (_cursorSet is null || !_cursorSet.Has(_cursorShape))
        {
            return;
        }
        Sprite sprite = _cursorSet.Get(_cursorShape);
        for (int sy = 0; sy < sprite.Height; sy++)
        {
            int dy = y + sy;
            if (dy < 0 || dy >= Screen.Height)
            {
                continue;
            }
            for (int sx = 0; sx < sprite.Width; sx++)
            {
                int dx = x + sx;
                if (dx < 0 || dx >= Screen.Width)
                {
                    continue;
                }
                byte pixel = sprite.GetPixel(sx, sy);
                if (pixel == SpriteSet.TransparentIndex)
                {
                    continue;
                }
                _screen.Pixels[dy * Screen.Width + dx] = pixel;
            }
        }
    }

    /// <summary>
    /// Realimentacion del cursor por modo (1e10:0611): la mano senala los
    /// objetos, la lupa muestra "!" sobre objetos con numero &gt; 6 y el
    /// puntero se vuelve entrada en las salidas de sala.
    /// </summary>
    private CursorShape ShapeAt(int x, int y)
    {
        if (_intro)
        {
            return CursorShape.Pointer;
        }
        switch (_actionMode)
        {
            case ActionMode.Look:
            {
                // 1e10:0671-06c6: 7220 (tipos 1/3) y 6F46 (objetos movidos)
                // dan 0x5E ("!"); 708D (tipo 0) solo si objNum > 6
                // (cmp [bx+0x5600],6 / jle -> lupa). Antes se usaba > 7.
                HotspotHit? hit = HotspotAt(x, y, ActionMode.Look);
                bool exclamation = hit is HotspotHit found &&
                    (found.Moved ||
                     found.Type != RoomConnector.TypeHotspot ||
                     found.ObjectNumber > 6);
                return exclamation ? CursorShape.Exclamation : CursorShape.Look;
            }
            case ActionMode.Pointer:
                return PointerShapeAt(x, y);
            // Mano y modos de objeto (2 o >4): 1e10:0627-0667 llama a 7220,
            // 708d y 6f46 y basta con que cualquiera encuentre para poner 0x5D
            // (93); si ninguno, 2. Aqui se usa el orden de 735f
            // (7220 -> 6f46 -> 708d), que da el mismo sprite porque solo
            // importa encontrado/no encontrado. En modo mirar las tres
            // funciones fuerzan el sprite 0x5E (1e10:7227/7094/6f4e).
            default:
                return HotspotAt(x, y) is not null
                    ? CursorShape.PointingHand
                    : CursorShape.Hand;
        }
    }

    /// <summary>
    /// FUN_1e10_0611 (1e10:06d9-08a0), rama del modo puntero:
    ///
    ///   lcall 708d                     ; solo conectores tipo 0
    ///   si (objNum &lt; 6) o (o59 == 2 &amp;&amp; objNum == 0x3B)
    ///      o (o78 == 2 &amp;&amp; objNum == 0x4E):
    ///       lcall 66c1 / lcall 6777     ; area destino -> 0x774C
    ///       lista de 13 bloqueos        ; 0x778-0x89c
    ///       si ninguno: 5CEC = 0x5C (92, cuatro flechas)
    ///   en cualquier otro caso: 5CEC = 0 (puntero normal)
    /// </summary>
    private CursorShape PointerShapeAt(int x, int y)
    {
        (int cw, int ch) = CursorSize();
        HotspotHit? hit = HotspotResolver.ResolveStatic(
            _room, _state, x, y, cw, ch, ActionMode.Pointer);
        if (hit is null)
        {
            return CursorShape.Pointer;
        }

        int dest = hit.Value.ObjectNumber;
        bool isExit = dest < 6;
        bool isOpenHouseDoor =
            (dest == HotspotResolver.ObjectDoorA && _state.ObjectVar(59) == 2) ||
            (dest == HotspotResolver.ObjectDoorB && _state.ObjectVar(78) == 2);
        if (!isExit && !isOpenHouseDoor)
        {
            return CursorShape.Pointer;
        }

        // 66c1 + 6777: area destino de la puerta (0x774C). 66c1 guarda el
        // indice del conector tipo 0 en 0x79A4 (solo si lo encuentra) y
        // devuelve su Dest; 6777 busca la puerta tipo 4 con ese Dest y el area
        // dentro de la caja del OBJETO seleccionado (`_roomObj[0x79A4]`,
        // room.cpp:846-855), no la de la puerta. Si no hay puerta/area, 0x774C
        // conserva el valor anterior (el asm no lo limpia; ScummVM devuelve
        // _targetRoomNumber), asi que el fallback es el area de la ultima
        // puerta valida, no -1.
        int exitIndex = _room.ObjectIndexAtCursor(x, y, cw, ch, out int objNum);
        if (exitIndex >= 0)
        {
            _selectedObjIndex = exitIndex;   // 0x79A4 (1e10:6753)
        }
        int target = _doorTargetRoom;        // 0x774C (valor anterior)
        if (_room.TryFindDoorForObject(objNum, out _) &&
            _selectedObjIndex >= 0 &&
            _selectedObjIndex < _room.Connectors.Length &&
            _room.TryFindAreaInsideConnector(
                _room.Connectors[_selectedObjIndex], out RoomArea area))
        {
            _doorTargetRoom = area.Room;     // 0x774C (1e10:68c7)
            target = area.Room;
        }

        CursorShape shape = DoorCursorBlocked(target)
            ? CursorShape.Pointer
            : CursorShape.Entrance;
        (int Dest, int Obj, int Area, CursorShape Shape) probe = (dest, objNum, target, shape);
        if (_lastPointerProbe != probe)
        {
            _lastPointerProbe = probe;
            Log($"puntero dest={dest} objeto={objNum} area={target} " +
                $"bloqueo={DoorCursorBlocked(target)} -> " +
                $"{CursorModes.ShapeName(shape)} ({(int)shape})");
        }
        return shape;
    }

    /// <summary>
    /// Los 13 casos de 1e10:0778-089c que dejan el puntero normal aunque
    /// 708d haya dado una salida. Son (sala actual, sala destino) con la
    /// variable que decide; equivalen a las reglas de `DoorRules` pero se
    /// mantienen aqui tal cual para no depender de la tabla de acciones.
    /// </summary>
    private bool DoorCursorBlocked(int target) => (_roomId, target) switch
    {
        (59, _) => _state.ObjectVar(190) < 2,
        (61, 13) => _state.ObjectVar(22) < 3,
        (7, 38) => _state.ObjectVar(137) == 0 || _state.ObjectVar(57) == 1,
        (46, 60) => _state.ObjectVar(57) == 1,
        (13, 31) => _state.ObjectVar(23) != 1,
        (2, 0) => _state.ObjectVar(78) != 2,
        (0, 2) => _state.ObjectVar(78) != 2,
        (32, 13) => _state.ObjectVar(23) != 1,
        (13, 32) => _state.ObjectVar(23) != 1,
        (39, 46) => _state.ObjectVar(117) == 0,
        (3, 9) => _state.ObjectVar(59) != 2,
        (9, 3) => _state.ObjectVar(59) != 2,
        _ => false,
    };

    /// <summary>
    /// FUN_1e10_735F: objeto bajo el cursor, por orden 7220 (tipos 1/3) ->
    /// 6F46 (objetos movidos) -> 708D (hotspots tipo 0). La caja del cursor se
    /// expande con el sprite que se esta dibujando (en modo mirar, el 0x5E).
    /// </summary>
    private HotspotHit? HotspotAt(int x, int y, ActionMode? mode = null)
    {
        ActionMode current = mode ?? _actionMode;
        int sprite = (int)_cursorShape;
        if (current == ActionMode.Look)
        {
            sprite = HotspotResolver.LookCursorSprite;
        }
        (int cw, int ch) = CursorSize(sprite);
        return HotspotResolver.Resolve(
            _room, _roomId, _state, x, y, cw, ch, current,
            RoomSpriteSize, CursorSize,
            dest => _state.Flags.TryGetValue($"x{dest}", out int gone) && gone != 0);
    }

    /// <summary>8FCA/91C4 del sprite del cursor (CBASE/GBASE).</summary>
    private (int W, int H) CursorSize(int sprite)
    {
        if (_cursorSet is null || !_cursorSet.Has(sprite))
        {
            return (0, 0);
        }
        Sprite found = _cursorSet.Get(sprite);
        return (found.Width, found.Height);
    }

    /// <summary>8FCA/91C4 del NSP de la sala (`_locationSprites`).</summary>
    private (int W, int H) RoomSpriteSize(int sprite)
    {
        SpriteSet? set = _locationAnim?.Set;
        if (set is null || sprite < 0 || sprite >= set.Sprites.Length)
        {
            return (0, 0);
        }
        Sprite found = set.Sprites[sprite];
        return (found.Width, found.Height);
    }

    /// <summary>
    /// showFullscreenPic: PIC centrado en (0x45, 0x28) con su .PAL. El original
    /// no borra la pantalla: el marco de la sala y la consola/inventario de
    /// alrededor siguen visibles (darkseed.cpp:326-337 y 1987-1991).
    /// </summary>
    private void ShowFullscreen(string name)
    {
        try
        {
            string dir = Path.Combine(_gameDir, "PICTURE");
            Picture picture = Picture.Load(Path.Combine(dir, name));
            Palette palette = Palette.LoadFile(
                Path.Combine(dir, Path.ChangeExtension(name, ".pal")));
            _fullscreen = picture;
            _fullscreenPalette = palette;
            _fullscreenName = name;
            Log($"pantalla completa {name} {picture.Width}x{picture.Height}");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            Log($"pantalla completa {name} no cargada: {ex.Message}");
        }
    }

    private void ComposeFullscreen()
    {
        if (_fullscreen is null)
        {
            return;
        }
        // Pic::draw solo copia su rectangulo: no se crea una pantalla nueva ni
        // se pinta negro alrededor. El ultimo frame (marco, consola, inventario)
        // se conserva, como en darkseed.cpp:326-337 y 1987-1991.
        _screen.DrawPicture(_fullscreen, 0x45, 0x28);
    }

    /// <summary>
    /// Arranca una secuencia a pantalla completa de animation.cpp. El fondo es
    /// el ultimo frame de la sala (el original dibuja el PIC encima).
    /// </summary>
    private void StartSequence(FullscreenSequence.Kind kind, bool reservedBook = false)
    {
        _fullscreen = null;
        _fullscreenPalette = null;
        _fullscreenName = null;
        try
        {
            _sequence = new FullscreenSequence(kind, _gameDir, this, _screen,
                                               reservedBook);
            _sequenceClock = 0;
            _nextSequenceShot = _clock.Elapsed.TotalMilliseconds + 500.0;
            _sequenceShotIndex = 0;
            Log($"secuencia {_sequence.Name} " +
                $"reservado={reservedBook} sala={_roomId}");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            _sequence = null;
            Log($"secuencia {kind}: {ex.Message}");
        }
    }

    /// <summary>Diagnostico: `--seq dcop|sargo|ganc|keeper|stuff|lib|won`.</summary>
    private void StartDebugSequence(string name)
    {
        _screen = new Screen();
        _screen.BlitFrom(_background);
        FullscreenSequence.Kind? kind = name.ToLowerInvariant() switch
        {
            "dcop" => FullscreenSequence.Kind.DCop,
            "sargo" => FullscreenSequence.Kind.Sargo,
            "ganc" => FullscreenSequence.Kind.Ganc,
            "keeper" => FullscreenSequence.Kind.Keeper,
            "stuff" => FullscreenSequence.Kind.StuffPlayer,
            "lib" => FullscreenSequence.Kind.LibAnim,
            "won" => FullscreenSequence.Kind.WonGame,
            _ => null,
        };
        if (kind is FullscreenSequence.Kind value)
        {
            StartSequence(value);
        }
        else
        {
            Log($"secuencia desconocida {name}");
        }
    }

    /// <summary>
    /// Final de una secuencia: si deja otra encadenada (ganc -> stuffPlayer) se
    /// arranca; la cutscene que haya pedido se ejecuta en el siguiente frame.
    /// </summary>
    private void EndSequence()
    {
        FullscreenSequence? finished = _sequence;
        if (finished is null)
        {
            return;
        }
        if (finished.HoldFrame)
        {
            // Victoria: se deja el ultimo frame (wonpic.pic) en pantalla.
            _cursorVisible = false;
            Log("victoria: pantalla final congelada");
            return;
        }
        _sequence = null;
        _cursorVisible = true;
        Log($"secuencia {finished.Name} terminada");
        // darkseed.cpp:218-222: DCop en ROOM57 lleva a la celda 59.
        if (_pendingJailAfterDcop &&
            finished.Name == nameof(FullscreenSequence.Kind.DCop))
        {
            _pendingJailAfterDcop = false;
            GotoJailAfterDcop();
            return;
        }
        if (finished.Next is FullscreenSequence.Kind next)
        {
            StartSequence(next);
        }
    }

    // ------------------------------------------------------------------
    // runDrekethSequence (animation.cpp:1184-1257, darkseed.cpp:2476-2483)
    // ------------------------------------------------------------------

    /// <summary>
    /// Disparador de la sala 55: si el objeto 58 esta activo y `o21 == 0`, el
    /// jugador no puede pasar de x=309; camina hasta (369,219) y alli arranca
    /// la secuencia de Dreketh.
    /// </summary>
    private void UpdateDrekethTrigger()
    {
        if (_roomId != 55 ||
            _state.GetObjectRunningCode(58) == 0 ||
            _state.ObjectVar(21) != 0)
        {
            return;
        }
        if (_player.Moving && _player.TargetX > 309 &&
            (_player.TargetX != 369 || _player.TargetY != 219))
        {
            WalkTo(369, 219);
        }
        if (_player.X == 369)
        {
            StartDreketh();
        }
    }

    /// <summary>
    /// room.cpp:1169-1182: cuando el jugador vuelve solo a la cama (secuencia de
    /// la noche) y pasa de x=150, la puerta secreta de ROOM2/ROOM3 se abre sola
    /// (`objectVar[78]`/`[59] = 2`) para que pueda atravesarla.
    /// </summary>
    private void UpdateAutoWalkSecretDoors()
    {
        if (!_player.IsAutoWalkingToBed || _player.X >= 150)
        {
            return;
        }
        if (_roomId == 2 && _state.ObjectVar(78) != 2)
        {
            _state.SetObjectVar(78, 2);
            Log("room.cpp:1170 puerta secreta o78=2 (caminata a la cama)");
        }
        else if (_roomId == 3 && _state.ObjectVar(59) != 2)
        {
            _state.SetObjectVar(59, 2);
            Log("room.cpp:1181 puerta secreta o59=2 (caminata a la cama)");
        }
    }

    /// <summary>
    /// darkseed.cpp:238-249, 227-231, 2512-2540 y 278-287: avanza el reloj del
    /// juego (+2 s por bloque, o +4,5 s en Giger con la misma perdida de medio
    /// segundo del original), activa el paquete de las 10:00, procesa timbre y
    /// entrega, y toca la campanada de cada hora. `darkenSky` se recalcula
    /// despues de cada cambio de hora.
    /// </summary>
    private void UpdateGameClock()
    {
        int previous = _state.TimeInSeconds;
        foreach (GameClockEvent clockEvent in _gameClock.Tick(_state, _roomId))
        {
            switch (clockEvent.Kind)
            {
                case GameClockEventKind.Doorbell:
                    PlaySfx(clockEvent.Sfx);
                    ShowMessage(_lang.Get("kI18N_TheDoorbellIsRingingText"));
                    Log($"timbre: suena sfx={clockEvent.Sfx} " +
                        $"t={_state.TimeInSeconds - 36000} sala={_roomId}");
                    break;
                case GameClockEventKind.PackageLeft:
                    Log($"paquete: dia={_state.Day} objeto={_state.Day + 30} " +
                        $"sala={_state.GetMoveObjectRoom(_state.Day + 30)} " +
                        $"pos={_state.GetMoveObjectPosition(_state.Day + 30)}");
                    break;
                case GameClockEventKind.HourChime:
                    PlaySfx(clockEvent.Sfx);
                    Log($"campanada: hora={_state.TimeInSeconds / 3600} " +
                        $"sfx={clockEvent.Sfx} sala={_roomId}");
                    break;
            }
        }
        if (_state.TimeInSeconds != previous)
        {
            DarkenSky();
        }
        UpdateShopsClosing();
        UpdateJailTimer();
        // darkseed.cpp:253-255: el dia 2 a las 18:00 Delbert sale a la calle
        // lateral (initDelbertAtSide) si la historia va por la etapa 4.
        if (_state.Day == 2 && previous < 64800 &&
            _state.TimeInSeconds >= 64800 && _state.ObjectVar(141) == 4)
        {
            _state.SetObjectVar(141, 12);
            _state.SetMoveObjectX(141, 563);
            if (!(_animation.IsPlaying && _animation.Type == 26))
            {
                _player.StopWalking();
                _player.SetWalkTargetHere();
                _pendingActionObject = -1;
                _pendingActionMode = ActionMode.Pointer;
                _arrivalPending = false;
            }
            Log("delbert: initDelbertAtSide (dia 2, 18:00)");
        }
    }

    /// <summary>
    /// `darkseed.cpp:194-203,321,2417-2431`: en el bloque de ~96 ms el
    /// contador `objectVar[1]` baja (en ROOM30 solo si no lleva la tarjeta
    /// 18); el sargento de la celda (`runningCode[53]` 1/2) quita los
    /// barrotes 189, recoloca el 64 y avanza su animacion 0 (al reiniciar,
    /// pasa a 2 y se queda en el primer frame); al llegar `o1` a 0 en la
    /// celda se sale durmiendo (`gotoSleepInJail` = siguiente manana +
    /// cutscene de cambio de dia).
    /// </summary>
    private void UpdateJailTimer()
    {
        int timer = _state.ObjectVar(1);
        if (timer != 0 &&
            !(_roomId == 30 && _state.Inventory.Contains(18)))
        {
            _state.SetObjectVar(1, timer - 1);
        }

        if (_roomId != 30)
        {
            return;
        }

        int code = _state.GetObjectRunningCode(53);
        if (code is 1 or 2)
        {
            RoomLocationSprites.UpdateJailHotspots(_room, _roomId, _state);
            bool anim40Block = _animation.IsPlaying && _animation.Type == 40;
            if (code == 1 && !anim40Block)
            {
                int oldFrame = _animation.AnimIndex[0];
                _animation.AdvanceAnimationFrame(0);
                if (_animation.ObjRestarted)
                {
                    _state.SetObjectRunningCode(53, 2);
                    _animation.AnimIndex[0] = oldFrame;
                }
            }
        }

        bool anim40 = _animation.IsPlaying && _animation.Type == 40;
        if (_state.ObjectVar(1) == 0 &&
            (!anim40 || _state.TimeInSeconds > 79199))
        {
            Log("carcel: o1 llega a 0, gotoSleepInJail");
            ((IPlayerAnimationHost)this).GotoNextMorning();
            ((IPlayerAnimationHost)this).PlayDayChangeCutscene();
        }
    }

    private Sprite? LocSprite(int index) =>
        _locationAnim is not null && index >= 0 &&
        index < _locationAnim.Set.Sprites.Length
            ? _locationAnim.Set.Sprites[index]
            : null;

    private void DelbertThrowStick(int spriteNum)
    {
        // darkseed.cpp: delbertThrowStick: en el frame 8 el palo sale de
        // (265,150) con velocidad vertical -6 y suena sfx 3; en el frame
        // del contador 2 el palo se oculta (x = 1000).
        if (_animation.FrameAdvanced && spriteNum == 8)
        {
            _state.SetMoveObjectPosition(19, 265, 150);
            _delbertStickYVec = -6;
            PlaySfx(3);
        }
        if (_locObjFrame[0] == 2)
        {
            _state.SetMoveObjectX(19, 1000);
        }
    }

    private void MovePlayerToDelbert32()
    {
        // darkseed.cpp: movePlayerToDelbert (solo ROOM32 sin animacion).
        if (_roomId != 32 || _animation.IsPlaying)
        {
            return;
        }
        _delbertHeroWaiting = true;
        if (!_player.Moving && (_player.X != 364 || _player.Y != 198))
        {
            WalkTo(364, 198, force: true);
        }
        if (_player.X == 364 && _player.Y == 198 && !_player.Turning &&
            _player.Facing != Direction.Right)
        {
            _player.TurnTo(Direction.Right);
            _player.SetWalkTargetHere();
            _player.StopWalking();
        }
    }

    /// <summary>
    /// Secuencias de Delbert/Fido (`runObjects`, darkseed.cpp:2165-2410):
    /// etapas 1-3 (encuentro, con el jugador forzado a (290,209)), la
    /// espera en el patio de la 31 (7: tira el palo y Fido lo trae; 8: con
    /// el whisky pasa a beber, 9; 10: se va andando) y el paso por el
    /// lateral de la 32 (12 entra, 4 habla, 5/6 sale al jardin).
    /// </summary>
    private void UpdateDelbert()
    {
        _delbertDraws.Clear();
        int o141 = _state.ObjectVar(141);
        int delbertSpriteIdx = 0;

        if (o141 == 8 && _roomId == 31)
        {
            _delbertHeroWaiting = true;
            if (_state.ObjectVar(45) == 3)
            {
                ObjectAnimation? drink = ObjectAnimation.Load(
                    Path.Combine(_gameDir, "ROOM"), "deldrink");
                if (drink is not null)
                {
                    _locationAnim = drink;
                }
                _state.SetObjectVar(141, 9);
                _locObjFrame[0] = 0;
                _locObjFrameTimer[0] = 2;
                delbertSpriteIdx = _animation.LocationFrameNo(0);
            }
            else
            {
                delbertSpriteIdx = _animation.LocationFrameNo(0);
                if (delbertSpriteIdx != 9)
                {
                    _animation.AdvanceLocationFrame(0);
                    delbertSpriteIdx = _animation.LocationFrameNo(0);
                    DelbertThrowStick(delbertSpriteIdx);
                }
                if (_state.ObjectVar(141) == 8 &&
                    LocSprite(delbertSpriteIdx) is { } spr8)
                {
                    DelbertThrowStick(delbertSpriteIdx);
                    _delbertDraws.Add(
                        (spr8, 145, 140, spr8.Height + 140, false));
                }
            }
        }

        if (_state.ObjectVar(141) == 9)
        {
            _animation.AdvanceLocationFrame(0);
            delbertSpriteIdx = _animation.LocationFrameNo(0);
            if (_animation.FrameAdvanced && delbertSpriteIdx == 5)
            {
                PlaySfx(32);
            }
            if (_animation.ObjRestarted)
            {
                _state.SetObjectVar(141, 10);
                ShowMessage(_texts.GetString(910).TrimEnd());
                _state.Inventory.Remove(7);
            }
            _state.SetMoveObjectPosition(141, 125, 140);
            if (_state.ObjectVar(141) == 9 &&
                LocSprite(delbertSpriteIdx) is { } spr9)
            {
                _delbertDraws.Add(
                    (spr9, 125, 140, spr9.Height + 140, false));
            }
        }

        if (_state.ObjectVar(141) == 10 && _roomId == 31)
        {
            _animation.AdvanceLocationFrame(1);
            delbertSpriteIdx = _animation.LocationFrameNo(1);
            (int px, int py) = _state.GetMoveObjectPosition(141);
            if (_animation.FrameAdvanced)
            {
                px += 10;
                _state.SetMoveObjectPosition(141, px, py);
            }
            if (px < 560 && LocSprite(delbertSpriteIdx) is { } spr10)
            {
                _delbertDraws.Add(
                    (spr10, px, 140, spr10.Height + 140, false));
                RoomLocationSprites.MoveObjectHotspot(
                    _room, 141, px, 140, spr10.Width, spr10.Height);
            }
            else if (px >= 560)
            {
                _state.SetObjectVar(141, 11);
                _room.RemoveObjectFromRoom(141);
                _delbertHeroWaiting = false;
            }
        }

        if (_state.ObjectVar(141) == 7 && _roomId == 31)
        {
            _animation.AdvanceLocationFrame(0);
            delbertSpriteIdx = _animation.LocationFrameNo(0);
            if (LocSprite(delbertSpriteIdx) is { } spr7)
            {
                DelbertThrowStick(delbertSpriteIdx);
                _delbertDraws.Add(
                    (spr7, 145, 140, spr7.Height + 140, false));
                RoomLocationSprites.MoveObjectHotspot(
                    _room, 141, 145, 140, spr7.Width, spr7.Height);
            }
        }

        if ((_state.ObjectVar(141) == 7 || _state.ObjectVar(141) == 8) &&
            _roomId == 31)
        {
            if (delbertSpriteIdx > 7 && _state.ObjectVar(45) == 0)
            {
                (int sx, int sy) = _state.GetMoveObjectPosition(19);
                if (sy < 205 && _delbertStickYVec != 100)
                {
                    sx += 12;
                    sy += _delbertStickYVec;
                    _state.SetMoveObjectPosition(19, sx, sy);
                    _delbertStickYVec++;
                }
                if (sy > 205)
                {
                    _state.SetMoveObjectPosition(19, 495, 205);
                    _delbertStickYVec = 100;
                }
            }
            if (_state.ObjectVar(45) < 3 && _roomId == 31 &&
                _state.ObjectVar(141) > 6)
            {
                _state.SetMoveObjectRoom(19, 100);
                _animation.AdvanceLocationFrame(_state.ObjectVar(45) + 1);
                (int sx2, int sy2) = _state.GetMoveObjectPosition(19);
                if (_animation.ObjRestarted && _state.ObjectVar(45) < 2)
                {
                    int nextFido = _state.ObjectVar(45) == 0 ? 1 : 0;
                    _state.SetObjectVar(45, nextFido);
                    if (nextFido == 0)
                    {
                        sx2 = 230;
                        sy2 = 205;
                    }
                    else
                    {
                        sx2 = 1000;
                    }
                    _state.SetMoveObjectPosition(19, sx2, sy2);
                }
                if (sx2 < 1000 && _cursorSet is not null &&
                    _cursorSet.Has(19))
                {
                    _delbertDraws.Add(
                        (_cursorSet.Get(19), sx2, sy2, 240 - 255, false));
                }
                (int fx, int fy) = _state.GetMoveObjectPosition(45);
                int fidoSpriteIdx =
                    _animation.LocationFrameNo(_state.ObjectVar(45) + 1);
                if (_animation.FrameAdvanced)
                {
                    int o45 = _state.ObjectVar(45);
                    if (o45 == 2)
                    {
                        fx += 30;
                        _state.SetMoveObjectPosition(45, fx, fy);
                        if (fx > 564)
                        {
                            _state.SetMoveObjectRoom(19, 31);
                            _state.SetObjectVar(45, o45 + 1);
                        }
                    }
                    else if (o45 == 0)
                    {
                        if (fidoSpriteIdx > 11 && fidoSpriteIdx < 18)
                        {
                            _state.SetMoveObjectPosition(45, fx + 30, fy);
                        }
                    }
                    else if (fidoSpriteIdx > 19 && fidoSpriteIdx < 26)
                    {
                        _state.SetMoveObjectPosition(45, fx - 30, fy);
                    }
                }
                if (_state.ObjectVar(45) < 3)
                {
                    int o45 = _state.ObjectVar(45);
                    bool flip = (o45 == 0 && _locObjFrame[1] < 6) ||
                                (o45 == 1 && _locObjFrame[2] > 7);
                    if (o45 == 1 && _locObjFrame[2] == 9 &&
                        _state.ObjectVar(141) == 8)
                    {
                        _state.SetMoveObjectPosition(19, 230, 205);
                        _state.SetObjectVar(45, 2);
                    }
                    (fx, fy) = _state.GetMoveObjectPosition(45);
                    if (LocSprite(fidoSpriteIdx) is { } fidoSpr)
                    {
                        _delbertDraws.Add(
                            (fidoSpr, fx, 173, fidoSpr.Height + 173, flip));
                    }
                }
            }
        }

        if (o141 is >= 1 and <= 3)
        {
            _delbertHeroWaiting = true;
            if (!_player.Moving &&
                (_player.X != 290 || _player.Y != 209))
            {
                WalkTo(290, 209, force: true);
            }
            if (_player.X == 290 && _player.Y == 209 && !_player.Turning &&
                _player.Facing != Direction.Left)
            {
                _player.TurnTo(Direction.Left);
            }
            if (!_speech.IsPlaying &&
                (_state.ObjectVar(141) != 2 || _delbertSpeech > 64))
            {
                _animation.NextFrame(_state.ObjectVar(141) - 1);
                if (_animation.ObjRestarted)
                {
                    int next = _state.ObjectVar(141) + 1;
                    _state.SetObjectVar(141, next);
                    if (next == 2)
                    {
                        _delbertSpeech = 63;
                        ShowMessage(_texts.GetString(907).TrimEnd());
                    }
                    else if (next == 4)
                    {
                        _delbertHeroWaiting = false;
                    }
                }
            }
            if (!_speech.IsPlaying && _state.ObjectVar(141) == 2)
            {
                if (_delbertSpeech < 65)
                {
                    _delbertSpeech++;
                }
                if (_delbertSpeech == 64)
                {
                    ShowMessage(_texts.GetString(908).TrimEnd());
                }
                else if (_delbertSpeech == 65)
                {
                    _animation.Setup(3, 20);
                    _locObjFrameTimer[1] = 3;
                    _delbertSpeech = 72;
                }
            }
            int stage = _state.ObjectVar(141);
            if (stage is >= 1 and <= 3 && _animation.Set is not null)
            {
                int frameNo = _animation.CurrentFrameNo(stage - 1);
                Sprite spr = _animation.Set.Set.Sprites[frameNo];
                (int dx, int dy) = _state.GetMoveObjectPosition(141);
                if (_animation.FrameAdvanced)
                {
                    if (stage == 1)
                    {
                        dx += 15;
                        dy -= 1;
                    }
                    else if (stage == 3)
                    {
                        dx -= 15;
                        dy += 1;
                    }
                    _state.SetMoveObjectPosition(141, dx, dy);
                }
                int spriteX = dx + (stage == 2 ? 23 : 0);
                _delbertDraws.Add(
                    (spr, spriteX, dy - spr.Height, dy, stage == 3));
            }
        }

        if (_roomId == 32 && _state.Day == 2 &&
            _state.TimeInSeconds > 64799 &&
            (_state.ObjectVar(141) == 5 || _state.ObjectVar(141) == 6))
        {
            int slot = _state.ObjectVar(141) - 4;
            _animation.AdvanceLocationFrame(slot);
            if (_animation.ObjRestarted)
            {
                int next = _state.ObjectVar(141) + 1;
                _state.SetObjectVar(141, next);
                if (next == 7)
                {
                    _delbertHeroWaiting = false;
                }
            }
            if (_state.ObjectVar(141) != 7)
            {
                (int dx, int dy) = _state.GetMoveObjectPosition(141);
                int frameNo = _animation.LocationFrameNo(
                    _state.ObjectVar(141) - 4);
                if (_animation.FrameAdvanced &&
                    _state.ObjectVar(141) > 5)
                {
                    dx += 8;
                    _state.SetMoveObjectX(141, dx);
                }
                if (LocSprite(frameNo) is { } spr32)
                {
                    _delbertDraws.Add(
                        (spr32, dx, 135, spr32.Height + 132, false));
                }
            }
        }

        if (_roomId == 32 && _state.Day == 2 &&
            _state.TimeInSeconds > 64799 && _state.ObjectVar(141) == 4)
        {
            _state.SetMoveObjectX(141, 395);
            if (LocSprite(0) is { } spr4)
            {
                _delbertDraws.Add(
                    (spr4, 395, 132, spr4.Height + 132, false));
            }
            MovePlayerToDelbert32();
            if (!_player.Turning && !_player.Moving)
            {
                ShowMessage(_texts.GetString(909).TrimEnd());
                _state.SetObjectVar(141, 5);
                _delbertHeroWaiting = true;
            }
        }

        if (_roomId == 32 && _state.Day == 2 &&
            _state.ObjectVar(141) == 12)
        {
            (int dx, int dy) = _state.GetMoveObjectPosition(141);
            if (_animation.AdvanceLocationFrame(2))
            {
                dx -= 8;
                _state.SetMoveObjectX(141, dx);
            }
            int frameNo = _animation.LocationFrameNo(2);
            if (LocSprite(frameNo) is { } spr12)
            {
                _delbertDraws.Add(
                    (spr12, dx, 135, spr12.Height + 135, true));
            }
            if (dx < 396)
            {
                if (_locationAnim is not null)
                {
                    _locObjFrameTimer[2] = _locationAnim.FrameDuration(
                        2, _locObjFrame[2]);
                }
                _locObjFrame[2] = 0;
                _state.SetObjectVar(141, 4);
            }
            MovePlayerToDelbert32();
        }
    }

    /// <summary>
    /// `DarkseedEngine::closeShops` (darkseed.cpp:2074-2092): a partir de las
    /// 19:00 (68400 s) la comisaria, la tienda y la biblioteca cierran y
    /// expulsan a Mike a la calle con su texto. Se evalua en el mismo bloque de
    /// ~96 ms que el reloj, igual que `_systemTimerCounter == 5`.
    /// </summary>
    private void UpdateShopsClosing()
    {
        if (_state.TimeInSeconds <= 68400)
        {
            return;
        }
        int text;
        int destination;
        if (_roomId == 15)
        {
            text = 79;
            destination = 11;
        }
        else if (_roomId == 16)
        {
            text = 80;
            destination = 11;
        }
        else if (_roomId == 28 || (_roomId > 16 && _roomId < 24))
        {
            text = 98;
            destination = 12;
            // darkseed.cpp:2086-2089 fija `_previousRoomNumber = 17` (no la
            // sala actual): al salir de la biblioteca a la calle, ROOM12 debe
            // colocar al jugador en su puerta a ROOM17, aunque se venga de
            // 18..23 o de 28.
            _previousRoomId = 17;
            Log($"cierre: sala={_roomId} -> {destination} texto={text} " +
                $"hora={_state.TimeInSeconds}");
            ShowMessage(_texts.GetString(text).TrimEnd());
            ChangeToRoom(destination, false);
            return;
        }
        else
        {
            return;
        }
        Log($"cierre: sala={_roomId} -> {destination} texto={text} " +
            $"hora={_state.TimeInSeconds}");
        ShowMessage(_texts.GetString(text).TrimEnd());
        _previousRoomId = _roomId;
        ChangeToRoom(destination, false);
    }

    /// <summary>
    /// darkseed.cpp:2486-2511: mientras `_objectRunningCode[47]` no sea cero y
    /// sea el dia 1 o 3, el contador sube de 2 en 2 a 10.4 Hz. En los valores
    /// 120/300/480/660/900 suena el telefono (sfx 24 en ROOM0, 25 en el resto)
    /// y se imprime "The phone is ringing."; al llegar a 1080 se apaga el
    /// contador y `objectVar[47] = 1`.
    /// </summary>
    private void UpdatePhoneRinging()
    {
        int code = _state.GetObjectRunningCode(47);
        if (code == 0 || (_state.Day != 1 && _state.Day != 3))
        {
            return;
        }
        code += 2;
        _state.SetObjectRunningCode(47, code);
        switch (code)
        {
            case 120:
            case 300:
            case 480:
            case 660:
            case 900:
                if (_roomId < 10 || _roomId is 61 or 62)
                {
                    PlaySfx(_roomId == 0 ? 24 : 25);
                    ShowMessage(_lang.Get("kI18N_ThePhoneIsRingingText"));
                    Log($"telefono: suena (codigo {code}) sala {_roomId}");
                }
                break;
            case 1080:
                _state.SetObjectRunningCode(47, 0);
                _state.SetObjectVar(47, 1);
                Log("telefono: contador 1080, deja de sonar (o47=1)");
                break;
        }
    }

    /// <summary>
    /// Captura del sargento en ROOM57 viniendo de la 54 (gameLoop,
    /// darkseed.cpp:205-224): segun `o56` (sprite del sargento visto,
    /// actualizado al dibujar en room.cpp:1119-1124) y si la pistola (28)
    /// sigue en juego.
    /// </summary>
    private void UpdateRoom57Capture()
    {
        if (_roomId != 57 || _previousRoomId != 54)
        {
            return;
        }
        if (_state.GetMoveObjectRoom(28) == 255)
        {
            if (_state.ObjectVar(56) == 4)
            {
                PlaySfx(21);
            }
            if (_state.ObjectVar(56) == 6)
            {
                ((IPlayerAnimationHost)this).PlayDeathMusic();
                PlaySfx(6);
                ((IPlayerAnimationHost)this).StuffPlayer();
            }
        }
        else if (_state.ObjectVar(56) > 0 && _sequence is null)
        {
            _pendingJailAfterDcop = true;
            StartSequence(FullscreenSequence.Kind.DCop);
        }
    }

    /// <summary>darkseed.cpp:218-222 + inventory.cpp:208-216: tras la
    /// secuencia DCop, a la celda 59 y el inventario a la sala 100 (la
    /// pistola desaparece con M28=255).</summary>
    private void GotoJailAfterDcop()
    {
        ChangeToRoom(59, true);
        _player.SetPosition(320, 200);
        _player.UpdateSprite();
        foreach (int item in _state.Inventory.ToArray())
        {
            _state.SetMoveObjectRoom(item, 100);
        }
        _state.SetMoveObjectRoom(28, 255);
        _state.Inventory.Clear();
        _inventoryBar.Reset();
        PlaySfx(6);
    }

    /// <summary>
    /// Evento del coche de policia de ROOM10 (darkseed.cpp:2411-2467).
    /// Al cargar la sala con codigo 72 activo, el sprite 4 de room15.nsp
    /// (coche) aparece en (348-w, 224-h) y Mike es conducido a (322,226), donde
    /// arranca la animacion de detencion (tipo 39) y acaba en la carcel.
    /// </summary>
    private void UpdateRoom10Police()
    {
        // darkseed.cpp:2411-2415: de vuelta a casa con el aviso pendiente.
        if (_state.GetObjectRunningCode(72) == 1 &&
            (_roomId < 10 || _roomId is 60 or 61))
        {
            _state.SetObjectRunningCode(72, 2);
            ShowMessage(_texts.GetString(933).TrimEnd());
            Log($"policia: de vuelta a casa, texto 933 (sala {_roomId})");
        }

        if ((_animation.IsPlaying && _animation.Type == 39) ||
            !Room10PoliceActive())
        {
            return;
        }

        if (_player.X == 322 && _player.Y == 226)
        {
            // animation.cpp:614-618: setupOtherNspAnimation(1, 39) usa
            // _room->_locationSprites (room15.nsp), no un NSP del jugador.
            _animation.Setup(1, 39);
            Log("policia: detencion de Mike (tipo 39)");
            return;
        }

        // darkseed.cpp:2442-2447: al oeste de x=368 no se puede seguir
        // caminando; el paseo a la comisaria es obligatorio. La condicion usa
        // `_walkTarget` (nodo actual de la ruta), no el destino final, y el
        // original exige que fallen LAS DOS coordenadas (`x != 322 && y != 226`).
        if (_player.Moving && !_player.Turning &&
            _player.Facing != Direction.Right &&
            (_player.X < 368 || _player.Y < 200) &&
            (!_animation.IsPlaying || _animation.Type == 53) &&
            _player.TargetX != 322 && _player.TargetY != 226)
        {
            _player.StopWalking();
        }

        // darkseed.cpp:2448-2465: si esta quieto al oeste de x=369, el original
        // fija el destino (322,226), mira hacia el y avisa una sola vez.
        if (_player.X < 369 && !_player.Moving &&
            (!_animation.IsPlaying || _animation.Type == 53) &&
            (_player.X != 322 || _player.Y != 226))
        {
            if (_animation.IsPlaying && _animation.Type == 53)
            {
                _animation.Stop();
            }
            WalkTo(322, 226);
            FaceTowards(322, 226);
            if (!_printedComeHereDawson)
            {
                ShowMessage(_texts.GetString(934).TrimEnd());
                _printedComeHereDawson = true;
                Log("policia: texto 934 (Come here, Dawson)");
            }
        }
    }

    /// <summary>Condicion comun de dibujo y logica del coche (darkseed.cpp:2432-2435).</summary>
    private bool Room10PoliceActive()
    {
        if (_roomId != 10 || _state.GetObjectRunningCode(72) == 0)
        {
            return false;
        }
        return (_state.Day == 3 && _state.TimeInSeconds > 39600 &&
                _state.ObjectVar(57) == 0) ||
               _state.ObjectVar(88) != 0;
    }

    /// <summary>`Player::playerFaceWalkTarget` (player.cpp:126-156).</summary>
    private void FaceTowards(int targetX, int targetY)
    {
        int xDelta = Math.Abs(targetX - _player.X);
        int yDelta = Math.Abs(targetY - _player.Y);
        if (yDelta * 2 <= xDelta)
        {
            if (_player.X < targetX)
            {
                _player.TurnTo(Direction.Right);
            }
            else if (targetX < _player.X)
            {
                _player.TurnTo(Direction.Left);
            }
        }
        else if (_player.Y < targetY)
        {
            _player.TurnTo(Direction.Down);
        }
        else
        {
            _player.TurnTo(Direction.Up);
        }
    }

    /// <summary>
    /// darkseed.cpp:2439-2441: sprite 4 de `_room->_locationSprites` (coche de
    /// policia) en `(348 - ancho, 224 - alto)` con profundidad 224.
    /// </summary>
    private void AddRoom10Police(DrawQueue queue)
    {
        if ((_animation.IsPlaying && _animation.Type == 39) ||
            !Room10PoliceActive() ||
            (_player.X == 322 && _player.Y == 226))
        {
            return;
        }
        SpriteSet? set = _locationAnim?.Set;
        if (set is null || set.Sprites.Length < 5)
        {
            return;
        }
        Sprite sprite = set.Sprites[4];
        (int w, int h) = RoomScaling.ScaledSize(
            10, 224, sprite.Width, sprite.Height);
        queue.AddSized(240 - 224, sprite, 348 - w, 224 - h, w, h);
    }

    /// <summary>
    /// darkseed.cpp:288-295: a partir de las 22:00 (79199 s), antes del dia 3 y
    /// en las salas 0..9, 13, 61 y 62, Mike vuelve solo a la cama. El reloj del
    /// port no avanza solo, asi que el disparo se evalua con el estado actual
    /// (por ejemplo al cargar una partida de noche).
    /// </summary>
    private void UpdateNightBedtime()
    {
        if (_state.Day >= 3 || _state.TimeInSeconds <= 79199 ||
            _player.IsAutoWalkingToBed)
        {
            return;
        }
        if (!(_roomId < 10 || _roomId is 13 or 61 or 62))
        {
            return;
        }
        _player.IsAutoWalkingToBed = true;
        _pendingActionObject = -1;
        _pendingActionMode = ActionMode.Pointer;
        _pendingFace = null;
        _arrivalPending = false;
        _doorEnabled = false;
        _doorCheckPending = false;
        SetPlayerTowardsBedroom();
        ShowMessage(_texts.GetString(944).TrimEnd());
        Log($"noche: vuelve solo a la cama (sala {_roomId} hora " +
            $"{_state.TimeInSeconds})");
    }

    /// <summary>
    /// `handleInput` (darkseed.cpp:514-518 y 1009-1011): al llegar al destino
    /// del paseo nocturno encadena el siguiente tramo; en ROOM0, al pisar
    /// (0xDF,0xBE), se acuesta (`time = 0x7E90`, BEDSLEEP.NSP, animacion 5).
    /// </summary>
    private void UpdateAutoWalk()
    {
        if (!_player.IsAutoWalkingToBed || _animation.IsPlaying)
        {
            return;
        }
        if (_roomId == 0 && _player.X == 0xDF && _player.Y == 0xBE)
        {
            ContinueAutoWalk();
            return;
        }
        if (_path.Count > 0 || _player.Turning || _arrivalPending ||
            _doorCheckPending)
        {
            return;
        }
        SetPlayerTowardsBedroom();
    }

    private void ContinueAutoWalk()
    {
        if (_roomId == 0 && _player.X == 0xDF && _player.Y == 0xBE)
        {
            _player.IsAutoWalkingToBed = false;
            _state.TimeInSeconds = 0x7E90;
            _animation.Load("bedsleep.nsp");
            _animation.Setup(1, 5);
            Log("noche: Mike llega a la cama, time=0x7E90, animacion 5");
            return;
        }
        SetPlayerTowardsBedroom();
    }

    /// <summary>`_closerroom[10]` (player.cpp:427-431).</summary>
    private static readonly int[] CloserRoom = [0, 5, 0, 9, 0, 0, 5, 6, 7, 6];

    /// <summary>
    /// Player::setPlayerTowardsBedroom (player.cpp:433-468): en ROOM0 camina a
    /// (0xDF,0xBE); en el resto elige la salida hacia `_closerroom` y usa el
    /// objeto de salida (tipo 0) y su puerta (tipo 4) para fijar el destino.
    /// </summary>
    private void SetPlayerTowardsBedroom()
    {
        if (_animation.IsPlaying)
        {
            return;
        }
        if (_roomId == 0)
        {
            WalkTo(0xDF, 0xBE);
            return;
        }
        int next = _roomId switch
        {
            < 10 => CloserRoom[_roomId],
            13 => 61,
            61 => 5,
            62 => 8,
            _ => -1,
        };
        if (_roomId == 6 && _state.ObjectVar(137) == 2)
        {
            next = 10;
        }
        if (next < 0)
        {
            return;
        }
        RoomArea? exit = null;
        foreach (RoomArea candidate in _room.Areas)
        {
            if (candidate.Room == next)
            {
                exit = candidate;
                break;
            }
        }
        if (exit is not RoomArea area)
        {
            Log($"noche: sala {_roomId} sin salida a {next}");
            return;
        }
        (int cursorW, int cursorH) = CursorSize();
        int index = _room.ObjectIndexAtCursor(
            area.X, area.Y, cursorW, cursorH, out int objectNumber);
        if (index >= 0 && objectNumber != 0 &&
            _room.TryFindDoorForObject(objectNumber, out RoomConnector door))
        {
            // player.cpp:447-455: el area se busca dentro del objeto tipo 0 que
            // hay bajo el cursor (el panel de la puerta), no dentro del trigger
            // tipo 4 al que camina el jugador. Si se usa el trigger, el area de
            // salida queda fuera de su caja y la caminata nocturna se queda
            // dando vueltas delante de la puerta.
            if (_room.TryFindAreaInsideConnector(
                    _room.Connectors[index], out RoomArea inside))
            {
                _pendingDoorFace = inside.Flags;
                _doorTargetRoom = inside.Room;
                _doorEnabled = _roomId != 0x3D || inside.Room == 5 ||
                               _state.ObjectVar(22) > 2;
            }
            WalkTo(door.X, door.Y);
            Log($"noche: sala {_roomId} -> {next} puerta objeto " +
                $"{objectNumber} destino=({door.X},{door.Y}) " +
                $"dir={_pendingDoorFace} enabled={_doorEnabled}");
            return;
        }
        WalkTo(area.X, area.Y);
        Log($"noche: sala {_roomId} -> {next} area=({area.X},{area.Y})");
    }

    private void StartDreketh()
    {
        _drekethActive = true;
        _drekethScreen = null;
        _drekethCounter = 0;
        _drekethToggle = false;
        _drekethLastMs = -1;
        _path = [];
        _player.StopWalking();
        // animation.cpp:1191: printTosText(2) + console.draw antes del bucle.
        ShowMessage(_texts.GetString(2).TrimEnd());
        Log($"dreketh: secuencia en sala {_roomId} pos=({_player.X},{_player.Y})");
    }

    private long _drekethLastMs = -1;

    /// <summary>Un paso de 16 ms (waitxticks(1)) con el frame ya capturado.</summary>
    private void StepDreketh()
    {
        if (_drekethScreen is null)
        {
            return;   // el primer Draw captura el frame de la sala
        }
        long now = _clock.ElapsedMilliseconds;
        if (_drekethLastMs < 0)
        {
            _drekethLastMs = now - 16;
        }
        int steps = 0;
        while (now - _drekethLastMs >= 16 && steps < 4 && _drekethActive)
        {
            _drekethLastMs += 16;
            AdvanceDrekethFrame();
            steps++;
        }
    }

    /// <summary>
    /// Un fotograma: sprites 0..5 con la base 15, 6..8 agarrando a Mike y
    /// 9..12 con la base 14; `adddrekbutt` (sprite 16) siempre. El contador
    /// avanza en los fotogramas pares y el sonido 19 suena al llegar a 7.
    /// </summary>
    private void AdvanceDrekethFrame()
    {
        if (_locationAnim is null || _drekethScreen is null)
        {
            FinishDreketh();
            return;
        }
        if (_drekethCounter < 6)
        {
            DrawDrekethSprite(15, 346, 133);
            DrawDrekethSprite(_drekethCounter, 395, 133);
        }
        else if (_drekethCounter < 9)
        {
            DrawDrekethSprite(_drekethCounter, 346, 133);
        }
        else
        {
            DrawDrekethSprite(14, 346, 175);
            DrawDrekethSprite(_drekethCounter, 346, 133);
        }
        DrawDrekethSprite(16, 466, 133);   // adddrekbutt

        _drekethToggle = !_drekethToggle;
        if (_drekethToggle)
        {
            _drekethCounter++;
            if (_drekethCounter == 7)
            {
                PlaySfx(19);
            }
        }
        if (_drekethCounter >= 13)
        {
            FinishDreketh();
        }
    }

    private void DrawDrekethSprite(int index, int x, int y)
    {
        SpriteSet set = _locationAnim!.Set;
        if (index < 0 || index >= set.Sprites.Length || _drekethScreen is null)
        {
            return;
        }
        _drekethScreen.DrawSprite(set.Sprites[index], x, y,
                                 SpriteSet.TransparentIndex, false,
                                 DrawQueue.RoomClip);
    }

    private void FinishDreketh()
    {
        _drekethActive = false;
        if (_drekethScreen is not null)
        {
            // El fondo de stuffPlayer es el ultimo frame de Dreketh.
            _screen.BlitFrom(_drekethScreen);
        }
        Log("dreketh: fin de secuencia, stuffPlayer()");
        // animation.cpp:1256: stuffPlayer() (lab.pic + labparts.nsp y cutscene Z).
        ((IPlayerAnimationHost)this).StuffPlayer();
    }

    private void Draw()
    {
        byte[] pixels = _sequence?.Frame.Pixels ?? _cutscene?.Frame.Pixels ??
                        _screen.Pixels;
        Palette palette = _menuPalette ?? _fullscreenPalette ?? _palette;
        for (int i = 0; i < pixels.Length; i++)
        {
            byte index = pixels[i];
            Rgb rgb = _menuPalette is null && _fadeColors is not null
                ? _fadeColors[index & 15]
                : _sequence is not null ? _sequence.Color(index)
                : _cutscene is not null ? _cutscene.Color(index)
                : palette[index];
            int o = i * 4;
            _rgba[o] = rgb.R;
            _rgba[o + 1] = rgb.G;
            _rgba[o + 2] = rgb.B;
            _rgba[o + 3] = 255;
        }
        Raylib.UpdateTexture(_texture, _rgba);

        Raylib.BeginDrawing();
        Raylib.ClearBackground(new Color(0, 0, 0, 255));
        if (_fullscreenMode)
        {
            float width = Screen.Width * _screenScaleX;
            float height = Screen.Height * _screenScaleY;
            Raylib.DrawTexturePro(
                _texture,
                new Rectangle(0, 0, Screen.Width, Screen.Height),
                new Rectangle(_screenOffsetX, _screenOffsetY, width, height),
                Vector2.Zero, 0f, Color.White);
        }
        else
        {
            Raylib.DrawTexture(_texture, 0, 0, Color.White);
        }

        // Rotulo de diagnostico (config.cfg DebugRoom=T): sala que se esta
        // ejecutando, arriba a la izquierda del marco. Se dibuja en espacio de
        // pantalla (encima del marco escalado) para que se lea igual en
        // ventana y en pantalla completa. No toca el framebuffer indexado ni
        // la logica del juego.
        if (_debugRoom)
        {
            string roomLabel = $"ROOM{_roomId:00}";
            int labelX = (int)_screenOffsetX + 4;
            int labelY = (int)_screenOffsetY + 4;
            Raylib.DrawRectangle(labelX - 2, labelY - 1,
                Raylib.MeasureText(roomLabel, 20) + 4, 22,
                new Color(0, 0, 0, 170));
            Raylib.DrawText(roomLabel, labelX, labelY, 20, Color.White);
        }
        Raylib.EndDrawing();

        if (Raylib.IsKeyPressed(KeyboardKey.F12))
        {
            string shot = Path.Combine(
                ProjectPaths.Temp(_gameDir), $"shot_{DateTime.Now:HHmmss}.png")
                .Replace('\\', '/');
            Image image = Raylib.LoadImageFromScreen();
            Raylib.ExportImage(image, shot);
            Raylib.UnloadImage(image);
            Log($"captura {shot} existe={File.Exists(shot)} " +
                $"raton=({(int)MouseGame().X},{(int)MouseGame().Y})");
        }

        // Diagnostico de coordenadas/parpadeo: capturas del frame indexado en
        // los milisegundos indicados con --shots (no depende del foco).
        if (_debugShotIndex < _debugShots.Length &&
            _clock.Elapsed.TotalMilliseconds >= _debugShots[_debugShotIndex])
        {
            int at = _debugShots[_debugShotIndex++];
            string path = Path.Combine(ProjectPaths.Temp(_gameDir),
                                       $"shot_ms{at}.png");
            // La captura guarda lo mismo que pinta Draw(): secuencia a pantalla
            // completa, cutscene o sala. Antes guardaba siempre `_screen`, asi
            // que durante una cutscene salia la sala de fondo.
            if (_sequence is not null)
            {
                _sequence.Frame.SaveImage(path, _sequence.Palette);
            }
            else if (_cutscene is not null)
            {
                _cutscene.Frame.SaveImage(path, _cutscene.VisiblePalette);
            }
            else
            {
                _screen.SaveImage(path, _menuPalette ?? _fullscreenPalette ?? _palette);
            }
            Log($"captura ms={at} menu={_menuMode} " +
                $"parpadeo={_headacheCounter & 1} " +
                $"o21={_state.ObjectVar(21)} anim={_animation.Type}/" +
                $"{_animation.FrameIdx} jugando={_animation.IsPlaying} " +
                $"pos=({_player.X},{_player.Y}) sprite={_player.SpriteIndex} " +
                $"cursor={CursorModes.ShapeName(_cursorShape)}({(int)_cursorShape})");
        }

        // Diagnostico de secuencias: capturas periodicas del frame indexado
        // (no dependen del foco de la ventana).
        if (_debugSequence.Length > 0 && _sequence is not null &&
            _clock.Elapsed.TotalMilliseconds >= _nextSequenceShot)
        {
            _nextSequenceShot += 700.0;
            string path = Path.Combine(
                ProjectPaths.Temp(_gameDir),
                $"seq_{_sequence.Name}_{_sequenceShotIndex++}.png");
            _sequence.Frame.SaveImage(path, _sequence.Palette);
            Log($"secuencia captura {path}");
        }

        // Diagnostico de la intro (doCircles + texto 8): capturas cada 250 ms
        // del frame indexado compuesto, sin depender del foco de la ventana.
        if (_debugIntro && _clock.Elapsed.TotalMilliseconds >= _nextIntroShot &&
            _introShotIndex < 40)
        {
            _nextIntroShot += 250.0;
            string path = Path.Combine(ProjectPaths.Temp(_gameDir),
                                       $"intro_{_introShotIndex++:00}.png");
            _screen.SaveImage(path, _palette);
            Log($"intro captura {path} radio={_introRadius} " +
                $"anim={_animation.Type}/{_animation.FrameIdx} " +
                $"pos=({_player.X},{_player.Y})");
        }

        // Diagnostico de la consola: captura del frame indexado con el texto.
        if (_nextTextShot > 0 && _clock.Elapsed.TotalMilliseconds >= _nextTextShot)
        {
            _nextTextShot = 0;
            string path = Path.Combine(ProjectPaths.Temp(_gameDir),
                                       "text_console.png");
            _screen.SaveImage(path, _palette);
            Log($"consola captura {path} visibles=[{string.Join(" | ", _console.Visible())}]");
        }

        // Diagnostico de cutscenes: capturas periodicas del frame indexado.
        if (_debugCutscene != '\0' && _cutscene is not null &&
            _clock.Elapsed.TotalMilliseconds >= _nextCutsceneShot)
        {
            _nextCutsceneShot += 1200.0;
            string path = Path.Combine(
                ProjectPaths.Temp(_gameDir),
                $"cut_{_cutscene.Id}_{_cutsceneShotIndex++}.png");
            _cutscene.Frame.SaveImage(path, _cutscene.VisiblePalette);
            Log($"cutscene captura {path} {_cutscene.DebugState}");
        }
    }

    private void RightClick(int x, int y)
    {
        if (_intro)
        {
            // doCircles no procesa el raton (darkseed.cpp:2669-2717).
            return;
        }
        // 74b9: el ciclo solo ocurre si no hay accion en curso.
        if (_path.Count > 0 || _pendingActionObject >= 0)
        {
            return;
        }
        _actionMode = CursorModes.Next(_actionMode);
        _cursorShape = CursorModes.BaseShape(_actionMode);
        Log($"cursor modo={CursorModes.Name(_actionMode)} ({(int)_actionMode}) " +
            $"pos=({x},{y})");
    }

    private void LeftClick(int x, int y)
    {
        if (_intro)
        {
            return;
        }
        // La franja superior (y < 41) es la barra de inventario
        // (darkseed.cpp:689-692 -> Inventory::handleClick).
        if (y < 41)
        {
            InventoryClick(x);
            return;
        }
        Log($"clic ({x},{y}) sala={_roomId} area={_currentArea} " +
            $"jugador=({_player.X},{_player.Y})");

        // Con un modo de accion activo el clic no camina al punto: el original
        // busca el objeto bajo el cursor y lleva al jugador a su punto de
        // aproximacion antes de ejecutar la accion (74b9:72-96).
        if (_actionMode != ActionMode.Pointer)
        {
            ActionClick(x, y);
            return;
        }

        // 74b9:158-183 (Player::calculateWalkTarget): en modo puntero el
        // destino es el cursor, salvo que este sobre un objeto de salida
        // (tipo 0 con Dest < 6, FUN_1e10_66c1) que tenga una puerta (tipo 4
        // con el mismo Dest, FUN_1e10_6777): entonces se camina al (X,Y) de la
        // puerta y se arma el giro + la comprobacion de areas.
        (int cursorW, int cursorH) = CursorSize();
        int objectIndex = _room.ObjectIndexAtCursor(
            x, y, cursorW, cursorH, out int objectNumber);
        if (objectIndex >= 0)
        {
            _selectedObjIndex = objectIndex;   // 0x79A4 (1e10:6753)
        }
        if (objectNumber != 0)
        {
            // player.cpp:172-181: en el beamer (34) y en las salas 19..23 el
            // clic sobre un objeto de salida cambia de sala sin caminar.
            if (_roomId == 34 || (_roomId > 18 && _roomId < 24))
            {
                int target = _roomId == 34 ? 33 : 28;
                _previousRoomId = _roomId;
                Log($"clic salida sala={_roomId} objeto={objectNumber} -> {target}");
                ChangeToRoom(target, false);
                return;
            }
            if (_room.TryFindDoorForObject(objectNumber, out RoomConnector door))
            {
                _doorEnabled = false;
                _pendingFace = null;
                bool hasExit = _room.TryFindAreaInsideConnector(
                    _room.Connectors[objectIndex], out RoomArea exit);
                if (hasExit)
                {
                    // 1e10:6777 lineas 31-37: la direccion del area y la sala
                    // destino (0x774C) se guardan siempre; 0x73DC solo si no
                    // estamos en ROOM61 sin el objeto. El asm compara
                    // [0x7DF0] = _objectVar[22] (o22), no o0.
                    _pendingDoorFace = exit.Flags;
                    _doorTargetRoom = exit.Room;   // 0x774C (1e10:68c7)
                    _doorEnabled = _roomId != 0x3D ||
                                   exit.Room == 5 ||
                                   _state.ObjectVar(22) > 2;
                }
                Log($"clic puerta objeto={objectNumber} " +
                    $"area={(hasExit ? exit.Room : -1)} " +
                    $"destino=({door.X},{door.Y}) dir={_pendingDoorFace} " +
                    $"enabled={_doorEnabled}");
                WalkTo(door.X, door.Y);
                return;
            }
        }
        WalkTo(x, y);
    }

    /// <summary>
    /// Tamano del sprite del cursor (`0x8FCA`/`0x91C4`). El original rellena
    /// esas tablas al cargar CBASE.NSP/GBASE.NSP (1e10:0F85); aqui se toma del
    /// frame del cursor en uso.
    /// </summary>
    private (int W, int H) CursorSize()
    {
        if (_cursorSet is not null && _cursorSet.Has(_cursorShape))
        {
            Sprite sprite = _cursorSet.Get(_cursorShape);
            return (sprite.Width, sprite.Height);
        }
        // Frame 0 del cursor (puntero): 7x13.
        return (7, 13);
    }

    /// <summary>
    /// Inventory::handleClick (inventory.cpp:132-176). Objetos especiales: 42/43
    /// desplazan la lista, 4 abre el menu de guardar/cargar, 21 se pone la cinta
    /// del pelo, 20/25 se combinan y con la mano el 35 da cuerda al reloj.
    /// </summary>
    private void InventoryClick(int x)
    {
        int icon = _inventoryBar.IconAt(x);
        if (icon < 0)
        {
            Log($"inventario clic ({x}) fuera de iconos");
            return;
        }
        Log($"inventario clic icono={icon} modo={CursorModes.Name(_actionMode)}");
        if (icon == InventoryBar.LeftArrow)
        {
            _inventoryBar.LeftArrowClicked();
            return;
        }
        if (icon == InventoryBar.RightArrow)
        {
            _inventoryBar.RightArrowClicked();
            return;
        }
        if (icon == InventoryBar.MenuObject)
        {
            // Inventory::handleClick: objeto 4 -> DarkseedEngine::loadMenu().
            // Se abre al final del frame para copiar la pantalla sin cursor.
            _menuRequested = true;
            Log("inventario icono 4: abrir menu guardar/cargar");
            return;
        }
        if (icon == 21)
        {
            _state.SetObjectVar(21, 1);
            _inventoryBar.RemoveItem(21);
            _state.Inventory.Remove(21);
            _state.Flags["x21"] = 1;
            ShowMessage(_texts.GetString(935).TrimEnd());
            return;
        }
        if ((_actionMode == (ActionMode)25 && icon == 20) ||
            (_actionMode == (ActionMode)20 && icon == 25))
        {
            PerformActionOn(icon);
            return;
        }
        if (_actionMode == ActionMode.Hand && icon == 35)
        {
            _state.SetObjectVar(35, 28800);
            ShowMessage(_texts.GetString(669).TrimEnd());
            return;
        }
        if (_actionMode == ActionMode.Look)
        {
            UsecodeResult look = _usecode.Look(icon, _state, IsGigerRoom(_roomId), true);
            ApplyUsecode(look, null, false, _usecode.SpeechIndexFor(look.Message));
            return;
        }
        _actionMode = (ActionMode)icon;
        _cursorShape = CursorModes.BaseShape(_actionMode);
        ShowMessage($"Holding {_catalog.GetName(icon)}.");
    }

    /// <summary>
    /// Carpeta de guardados del menu. El original abre `*.SAV` sin ruta, asi
    /// que usa el directorio de trabajo: el mismo donde estan TOS.EXE y ROOM
    /// (en la publicacion, `DarkseedOriginal`). Los diagnosticos
    /// `--sav-save/--sav-load` siguen usando TMP/saves.
    /// </summary>
    private string SaveDirectory => _gameDir;

    /// <summary>Carpeta de los guardados de diagnostico (nunca la del juego).</summary>
    private string DebugSaveDirectory =>
        Path.Combine(ProjectPaths.Temp(_gameDir), "saves");

    /// <summary>
    /// `loadMenu` de FUN_14f2_5a68/6c7a: detiene voz, efectos y musica (con
    /// fundido) y sustituye la pantalla por el menu. La copia del frame se hace
    /// antes del cursor para que no quede un cursor fantasma.
    /// </summary>
    private void OpenMenu()
    {
        if (_menuMode != MenuMode.None || _intro)
        {
            return;
        }

        _menuMode = MenuMode.Main;
        _menuStatus = "";
        _saveInput = "";
        _pendingSaveName = "";
        _savePage = 0;
        _menuNoFiles = false;
        _menuConsoleShift = 0;

        _speech.Stop();
        ((IPlayerAnimationHost)this).StopSfx();
        if (_music.IsPlaying)
        {
            _music.StartFadeOut();
            _menuMusicFading = true;
        }

        _menuBack = new Screen();
        _menuBack.BlitFrom(_screen);

        try
        {
            if (!_newSaveStyle)
            {
                string dir = Path.Combine(_gameDir, "PICTURE");
                string picName = IsGigerRoom(_roomId) ? "GLADY.PIC" : "CLADY.PIC";
                string palName = IsGigerRoom(_roomId) ? "GLADY.PAL" : "CLADY.PAL";
                string palPath = Path.Combine(dir, palName);
                if (!File.Exists(palPath))
                {
                    // La version CD no incluye GLADY.PAL; CLADY.PAL es la unica
                    // paleta del menu disponible.
                    palPath = Path.Combine(dir, "CLADY.PAL");
                }
                _menuPicture = Picture.Load(Path.Combine(dir, picName));
                _menuPalette = Palette.LoadFile(palPath);
                Log($"menu: {picName} + {Path.GetFileName(palPath)} " +
                    $"mute={_state.SoundMuted}");
            }
            else
            {
                _menuPicture = null;
                _menuPalette = null;
                Log($"menu nuevo: fondo de sala atenuado mute={_state.SoundMuted}");
            }
        }
        catch (Exception error) when (
            error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            _menuPicture = null;
            _menuPalette = null;
            Log($"menu: no se pudo cargar la imagen ({error.Message})");
        }

        Vector2 menuMouse = MouseGame();
        if (_newSaveStyle)
        {
            ResetNewSaveMenu(refresh: true);
        }
        ComposeMenu((int)menuMouse.X, (int)menuMouse.Y);
    }

    /// <summary>
    /// Sale del menu y restaura la musica de la sala. No restaura el frame
    /// antiguo cuando se acaba de cargar una partida (ApplyLoadedState ya ha
    /// recompuesto la sala).
    /// </summary>
    private void CloseMenu(bool restoreMusic = true)
    {
        Screen? back = _menuBack;
        _menuMode = MenuMode.None;
        _menuBack = null;
        _menuPicture = null;
        _menuPalette = null;
        _menuStatus = "";
        _saveInput = "";
        _pendingSaveName = "";
        _savePage = 0;
        _menuNoFiles = false;
        _menuConsoleShift = 0;
        _cursorVisible = true;
        if (_newSaveStyle)
        {
            ResetNewSaveMenu(refresh: false);
        }

        if (back is not null)
        {
            _screen = new Screen();
            _screen.BlitFrom(back);
        }
        if (restoreMusic && _soundsOn)
        {
            LoadRoomMusic();
        }
        Log($"menu cerrado restaurarMusica={restoreMusic && _soundsOn}");
    }

    /// <summary>
    /// Bucle del menu (FUN_14f2_6c7a): clic en la caja x 111..178,
    /// y 50..235, elemento (y-50)/37, y atajos L/S/R/Q. No bloquea el hilo de
    /// raylib: cada frame procesa la entrada y recompone el menu.
    /// </summary>
    private void UpdateMenu()
    {
        _music.Update();
        if (_newSaveStyle)
        {
            UpdateNewSaveMenu();
            return;
        }
        if (_menuMusicFading && !_music.IsFading)
        {
            _menuMusicFading = false;
        }

        // Los clics de diagnostico tambien deben funcionar dentro del menu,
        // que es un bucle bloqueante en el original.
        if (_debugClicks.Count > 0 &&
            _clock.Elapsed.TotalSeconds >= _nextDebugClick)
        {
            (int cx, int cy) = _debugClicks[0];
            _debugClicks.RemoveAt(0);
            _nextDebugClick = _clock.Elapsed.TotalSeconds + 1.0;
            Log($"debug clic menu ({cx},{cy}) modo={_menuMode}");
            HandleMenuClick(cx, cy);
            if (_menuMode == MenuMode.None)
            {
                return;
            }
        }

        Vector2 mouse = MouseGame();
        int x = (int)mouse.X;
        int y = (int)mouse.Y;
        bool left = Raylib.IsMouseButtonPressed(MouseButton.Left);

        if (left)
        {
            _menuNoFiles = false;
            HandleMenuClick(x, y);
        }

        if (_menuMode == MenuMode.None)
        {
            return;
        }

        // El original solo usa Escape en la lista de carga (0x81b). En el
        // nombre de partida lo consume FUN_14f2_6559 y en las confirmaciones
        // Y/N (o S/N) se ignora.
        if (Raylib.IsKeyPressed(KeyboardKey.Escape) && _menuMode == MenuMode.Load)
        {
            _menuMode = MenuMode.Main;
            _menuStatus = "";
        }

        if (_menuMode == MenuMode.Save)
        {
            UpdateSaveInput();
        }
        else
        {
            UpdateMenuKeys();
        }

        ComposeMenu(x, y);
    }

    private void HandleMenuClick(int x, int y)
    {
        if (_newSaveStyle)
        {
            HandleNewSaveMenuClick(x, y);
            return;
        }
        switch (_menuMode)
        {
            case MenuMode.Main:
                if (x > 111 && x < 178 && y > 50 && y < 235)
                {
                    int item = (y - 50) / 37;
                    switch (item)
                    {
                        case 0:
                            OpenLoadDialog();
                            break;
                        case 1:
                            OpenSaveDialog();
                            break;
                        case 2:
                            ToggleSound();
                            break;
                        case 3:
                            CloseMenu();
                            break;
                        case 4:
                            _menuMode = MenuMode.Quit;
                            _menuStatus = "";
                            _menuNoFiles = false;
                            // FUN_14f2_6c7a llama a FUN_1295_11a5 antes de
                            // imprimir "Quit game?".
                            _menuConsoleShift = 1;
                            break;
                    }
                }
                break;

            case MenuMode.Load:
                {
                    // 0x1a1 <= x < 0x1f1, 0x3e < y < 0xae (FUN_14f2_6175).
                    if (x >= 417 && x < 497 && y > 62 && y < 174)
                    {
                        int row = (y - 62) / 14;
                        int index = _savePage + row;
                        if (row == 0)
                        {
                            if (_savePage > 0)
                            {
                                _savePage--;
                            }
                            else if (_saveFiles.Count > 0)
                            {
                                LoadGameFile(_saveFiles[0]);
                            }
                        }
                        else if (row == 7)
                        {
                            // FUN_14f2_6175 solo procesa la fila si
                            // local_6 < count+1; con menos de 7 ficheros
                            // la fila 7 no hace nada.
                            if (row > _saveFiles.Count)
                            {
                                break;
                            }
                            if (_savePage == 0)
                            {
                                if (_saveFiles.Count != 7)
                                {
                                    _savePage++;
                                }
                                else
                                {
                                    _menuMode = MenuMode.Main;
                                }
                            }
                            else if (_savePage + 7 < _saveFiles.Count)
                            {
                                _savePage++;
                            }
                            else
                            {
                                _menuMode = MenuMode.Main;
                            }
                        }
                        else if (row <= _saveFiles.Count)
                        {
                            if (index < _saveFiles.Count)
                            {
                                LoadGameFile(_saveFiles[index]);
                            }
                            else
                            {
                                _menuMode = MenuMode.Main;
                            }
                        }
                    }
                    break;
                }
        }
    }

    private void UpdateMenuKeys()
    {
        switch (_menuMode)
        {
            case MenuMode.Overwrite:
                {
                    // FUN_14f2_6b79: Y/N en la version inglesa; S/N en la espanola
                    // (el texto 977 ya lo dice). El resto de teclas se ignoran.
                    bool confirm = (_spanish && Raylib.IsKeyPressed(KeyboardKey.S)) ||
                                   (!_spanish && Raylib.IsKeyPressed(KeyboardKey.Y));
                    if (_debugConfirm && _debugConfirmAt >= 0 &&
                        _clock.Elapsed.TotalSeconds >= _debugConfirmAt)
                    {
                        _debugConfirmAt = -1;
                        confirm = true;
                        Log($"debug confirmar sobrescritura ({(_spanish ? "S" : "Y")})");
                    }
                    if (confirm)
                    {
                        SaveGameFile(_pendingSaveName);
                    }
                    else if (Raylib.IsKeyPressed(KeyboardKey.N))
                    {
                        _menuMode = MenuMode.Save;
                        _menuStatus = "";
                        // FUN_14f2_6b79 pone '\n' en el buffer y vuelve a pedir
                        // el nombre desde cero.
                        _saveInput = "";
                        _pendingSaveName = "";
                    }
                    break;
                }

            case MenuMode.Quit:
                if ((_spanish && Raylib.IsKeyPressed(KeyboardKey.S)) ||
                    (!_spanish && Raylib.IsKeyPressed(KeyboardKey.Y)))
                {
                    _quitGame = true;
                    CloseMenu(false);
                }
                else if (Raylib.IsKeyPressed(KeyboardKey.N))
                {
                    _menuMode = MenuMode.Main;
                    _menuStatus = Text(17);
                }
                break;
        }
    }

    private void UpdateSaveInput()
    {
        // --type: un caracter por frame, igual que el teclado real; al agotarse
        // se pulsa Enter una sola vez. Con --type "" solo se pulsa Enter.
        if (_debugTypeIndex < _debugType.Length)
        {
            char typed = char.ToUpperInvariant(_debugType[_debugTypeIndex++]);
            if (typed is (>= 'A' and <= 'Z') or (>= '0' and <= '9'))
            {
                if (_saveInput.Length < 8)
                {
                    _saveInput += typed;
                }
                Log($"debug tecleado '{typed}' nombre={_saveInput}");
            }
            return;
        }

        int ch;
        while ((ch = Raylib.GetCharPressed()) != 0)
        {
            if (ch is >= 'a' and <= 'z')
            {
                ch -= 'a' - 'A';
            }
            if (ch is >= 'A' and <= 'Z' && _saveInput.Length < 8)
            {
                _saveInput += (char)ch;
            }
        }

        if (Raylib.IsKeyPressed(KeyboardKey.Backspace) && _saveInput.Length > 0)
        {
            _saveInput = _saveInput[..^1];
        }

        bool enter = Raylib.IsKeyPressed(KeyboardKey.Enter) ||
                     Raylib.IsKeyPressed(KeyboardKey.KpEnter);
        if (!enter && _debugTypeSet && !_debugTypeEntered)
        {
            _debugTypeEntered = true;
            enter = true;
            Log($"debug enter nombre='{_saveInput}'");
        }

        if (enter)
        {
            // FUN_14f2_6559 anade ".SAV" al buffer aunque no se haya tecleado
            // nada: el nombre vacio es valido y crea el fichero ".SAV".
            _pendingSaveName = _saveInput;
            if (File.Exists(SavePath(_pendingSaveName)))
            {
                _menuMode = MenuMode.Overwrite;
                _menuStatus = "";
                _debugConfirmAt = _clock.Elapsed.TotalSeconds + 0.5;
                Log($"menu: sobrescribir {_pendingSaveName}");
            }
            else
            {
                SaveGameFile(_pendingSaveName);
            }
        }
        else if (Raylib.IsKeyPressed(KeyboardKey.Escape))
        {
            // 0x81b en FUN_14f2_6559: cancela y vuelve al menu principal.
            _menuMode = MenuMode.Main;
            _menuStatus = _menuTexts.SaveCancelled;
            _saveInput = "";
            _pendingSaveName = "";
        }
    }

    private void OpenLoadDialog()
    {
        RefreshSaveFiles();
        _savePage = 0;
        _menuStatus = "";
        _menuConsoleShift = 1;
        if (_saveFiles.Count == 0)
        {
            // FUN_14f2_6175: "No files" en (417,62) y vuelve al menu.
            _menuMode = MenuMode.Main;
            _menuNoFiles = true;
        }
        else
        {
            _menuMode = MenuMode.Load;
            _menuNoFiles = false;
        }
        Log($"menu: cargar ({_saveFiles.Count} ficheros)");
    }

    private void OpenSaveDialog()
    {
        _menuMode = MenuMode.Save;
        _saveInput = "";
        _pendingSaveName = "";
        _menuStatus = "";
        _menuNoFiles = false;
        _menuConsoleShift = 1;
        Log("menu: guardar");
    }

    private void ToggleSound()
    {
        _soundsOn = !_soundsOn;
        _state.SoundMuted = !_soundsOn;
        if (!_soundsOn)
        {
            _music.Stop();
            _speech.Stop();
            ((IPlayerAnimationHost)this).StopSfx();
            _menuMusicFading = false;
        }
        SaveState();
        Log($"menu: sonido={(_soundsOn ? "Sounds" : "Silent")}");
    }

    private string Text(int index) => _texts.GetString(index).TrimEnd();

    /// <summary>
    /// Texto sin recortar los espacios finales. El 975 ingles acaba en
    /// "as " y ese espacio separa el nombre tecleado; el 975 espanol no lo
    /// lleva. Solo se quitan CR/LF y los rellenos de fin de fichero.
    /// </summary>
    private string TextExact(int index) =>
        _texts.GetString(index).TrimEnd('\r', '\n', '\0', '\x1a', '\xff');

    /// <summary>Nombre de fichero normalizado: A-Z/0-9, maximo 8 caracteres.</summary>
    private static string NormalizeSaveName(string name)
    {
        var chars = new List<char>(8);
        foreach (char ch in name.ToUpperInvariant())
        {
            if (ch is >= 'A' and <= 'Z' or >= '0' and <= '9')
            {
                chars.Add(ch);
                if (chars.Count == 8)
                {
                    break;
                }
            }
        }
        return new string(chars.ToArray());
    }

    private string SavePath(string name, string? directory = null) =>
        Path.Combine(directory ?? SaveDirectory,
                     NormalizeSaveName(name) + ".SAV");

    /// <summary>
    /// FUN_14f2_5aed: busca `*.SAV` en el directorio de trabajo, admite como
    /// maximo 50, descarta los nombres que empiezan por '1', corta cada nombre
    /// en el primer '.' (o a 8 caracteres) y, si quedan mas de 2, invierte la
    /// lista (el orden de findfirst de DOS).
    /// </summary>
    private void RefreshSaveFiles()
    {
        _saveFiles.Clear();
        try
        {
            Directory.CreateDirectory(SaveDirectory);
            var found = Directory.EnumerateFiles(SaveDirectory, "*.SAV")
                .Select(Path.GetFileName)
                .Where(name => !string.IsNullOrEmpty(name))
                .ToList();
            foreach (string? file in found)
            {
                if (_saveFiles.Count >= 50)
                {
                    break;
                }
                string name = file!;
                if (name[0] == '1')
                {
                    continue;
                }
                int dot = name.IndexOf('.');
                string baseName = dot >= 0 && dot < 8 ? name[..dot] : name;
                if (baseName.Length > 8)
                {
                    baseName = baseName[..8];
                }
                _saveFiles.Add(baseName);
            }
            if (_saveFiles.Count > 2)
            {
                _saveFiles.Reverse();
            }
        }
        catch (Exception error) when (
            error is IOException or UnauthorizedAccessException)
        {
            Log($"menu: no se pudo listar {SaveDirectory}: {error.Message}");
        }
    }

    /// <summary>
    /// FUN_14f2_666c: escribe el estado nativo. El nombre incrustado lleva la
    /// extension .SAV (como TEST.SAV en RESTART.SAV).
    /// </summary>
    private bool SaveGameFile(string name, bool menuFeedback = true,
                              string? directory = null)
    {
        string baseName = NormalizeSaveName(name);
        string path = SavePath(baseName, directory);
        string header = baseName + ".SAV";

        try
        {
            Directory.CreateDirectory(directory ?? SaveDirectory);
            CaptureRuntimeState();
            _state.SaveName = header;
            _state.SaveSav(path, header);
            SaveState();
            if (menuFeedback)
            {
                _pendingSaveName = baseName;
                _menuStatus = _menuTexts.NowSaving + header;
                _menuMode = MenuMode.Main;
            }
            Log($"guardado {path} bytes=" +
                $"{(File.Exists(path) ? new FileInfo(path).Length : -1)}");
            return true;
        }
        catch (Exception error) when (
            error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            if (menuFeedback)
            {
                _menuStatus = Text(976);
                _menuMode = MenuMode.Main;
            }
            Log($"error guardando {baseName}: {error.Message}");
            ErrorLog.Write($"guardado de partida {baseName}", error);
            return false;
        }
    }

    /// <summary>FUN_14f2_5d73 + recompone la sala tras `1e10_2a85`.</summary>
    private bool LoadGameFile(string baseName, string? directory = null)
    {
        string path = Path.Combine(directory ?? SaveDirectory, baseName + ".SAV");
        try
        {
            GameState loaded = GameState.LoadSav(path);
            _state.CopyFrom(loaded);
            ApplyLoadedState();
            Log($"cargado {path} sala={_state.Room} " +
                $"pos=({_state.PlayerX},{_state.PlayerY}) " +
                $"dia={_state.Day} hora={_state.TimeInSeconds}");
            return true;
        }
        catch (Exception error) when (
            error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _menuMode = MenuMode.Main;
            _menuStatus = Text(973);
            Log($"error cargando {path}: {error.Message}");
            ErrorLog.Write($"carga de partida {path}", error);
            return false;
        }
    }

    /// <summary>
    /// Aplica un estado ya copiado: sala, posicion, inventario, musica y voces.
    /// El original carga los datos y luego vuelve a montar la sala; no usa la
    /// tabla de llegada de changeToRoom, por eso la posicion es exacta.
    /// </summary>
    private void ApplyLoadedState()
    {
        _speech.Stop();
        ((IPlayerAnimationHost)this).StopSfx();
        _music.Stop();
        _musicRoomId = -1;
        _animation.Stop();
        _path = [];
        _pendingActionObject = -1;
        _pendingActionMode = ActionMode.Pointer;
        _pendingFace = null;
        _arrivalPending = false;
        _doorEnabled = false;
        _doorCheckPending = false;
        _drekethActive = false;
        _drekethScreen = null;
        _cutscene = null;
        _sequence = null;
        _fullscreen = null;
        _fullscreenPalette = null;
        _fullscreenName = null;
        _fadingToBlack = false;
        _fadeColors = null;
        _intro = false;
        _introRing = false;
        _introNewGame = false;

        _menuMode = MenuMode.None;
        _menuBack = null;
        _menuPicture = null;
        _menuPalette = null;
        _menuStatus = "";
        _saveInput = "";
        _pendingSaveName = "";
        _savePage = 0;
        _menuNoFiles = false;
        _menuConsoleShift = 0;
        if (_newSaveStyle)
        {
            ResetNewSaveMenu(refresh: false);
        }

        _soundsOn = !_state.SoundMuted;
        _previousRoomId = _state.PreviousRoom;
        _console.Clear();
        LoadRoom(_state.Room);
        DarkenSky();

        _player.SetPosition(_state.PlayerX, _state.PlayerY);
        _player.SetWalkTargetHere();
        _player.SetDirection(_state.PlayerFacing);
        _player.UpdateSprite();
        _currentArea = _state.CurrentArea;
        _inventoryBar.SetItems(_state.Inventory);
        InitRoom();
        _speech.SetDidSpeech(_state.DidSpeech);

        if (_soundsOn)
        {
            LoadRoomMusic();
        }
        else
        {
            _music.Stop();
        }
        SaveState();

        _screen = new Screen();
        _screen.BlitFrom(_background);
        Log($"partida aplicada: sala={_roomId} anterior={_previousRoomId} " +
            $"pos=({_player.X},{_player.Y}) area={_currentArea} " +
            $"inventario=[{string.Join(",", _state.Inventory)}] " +
            $"dia={_state.Day} hora={_state.TimeInSeconds} " +
            $"sonido={_soundsOn}");
    }

    /// <summary>Copia el estado vivo a `GameState` antes de guardar.</summary>
    private void CaptureRuntimeState()
    {
        _state.Room = _roomId;
        _state.PreviousRoom = _previousRoomId;
        _state.PlayerX = _player.X;
        _state.PlayerY = _player.Y;
        _state.PlayerFacing = (int)_player.Facing;
        _state.CurrentArea = _currentArea;
        _state.SoundMuted = !_soundsOn;
        byte[] didSpeech = _speech.GetDidSpeech();
        Array.Copy(didSpeech, _state.DidSpeech, GameState.SpeechCount);
    }

    private void ComposeMenu(int mouseX, int mouseY)
    {
        if (_newSaveStyle)
        {
            ComposeNewSaveMenu(mouseX, mouseY);
            return;
        }
        var screen = new Screen();
        if (_menuBack is not null)
        {
            screen.BlitFrom(_menuBack);
        }
        else
        {
            screen.BlitFrom(_background);
        }
        if (_menuConsoleShift > 0)
        {
            // FUN_1295_11a5: la consola sube 11 px y deja libre la linea de
            // abajo. Sin esto el nombre tecleado se mezcla con el texto viejo.
            screen.ScrollUp(ConsoleLog.AreaX, ConsoleLog.AreaY,
                            ConsoleLog.Width, ConsoleLog.Height,
                            ConsoleLog.LineHeight);
        }
        if (_menuPicture is not null)
        {
            screen.DrawPicture(_menuPicture, 0x45, 0x28);
        }

        // Textos de FUN_14f2_59c5: posiciones exactas del original. La version
        // espanola usa otras coordenadas (0x4ae4..0x4afc).
        if (_spanish)
        {
            screen.DrawText(_dialogFont, 119, 62, _menuTexts.Load);
            screen.DrawText(_dialogFont, 119, 99, _menuTexts.Save);
            screen.FillRect(115, 136, 62, 13, 0);
            screen.DrawText(_dialogFont, _soundsOn ? 121 : 115, 136,
                            _soundsOn ? _menuTexts.Sounds : _menuTexts.Silent);
            screen.DrawText(_dialogFont, 122, 173, _menuTexts.Resume);
            screen.DrawText(_dialogFont, 125, 210, _menuTexts.Quit);
        }
        else
        {
            screen.DrawText(_dialogFont, 127, 62, _menuTexts.Load);
            screen.DrawText(_dialogFont, 127, 99, _menuTexts.Save);
            screen.FillRect(115, 136, 62, 13, 0);
            screen.DrawText(_dialogFont, _soundsOn ? 117 : 123, 136,
                            _soundsOn ? _menuTexts.Sounds : _menuTexts.Silent);
            screen.DrawText(_dialogFont, 118, 173, _menuTexts.Resume);
            screen.DrawText(_dialogFont, 129, 210, _menuTexts.Quit);
        }

        if (_menuNoFiles)
        {
            // FUN_14f2_6175: "No files" en (0x1a1,0x3e) y vuelta al menu.
            screen.DrawText(_dialogFont, 417, 62, _menuTexts.NoFiles);
        }

        if (_menuMode == MenuMode.Load)
        {
            DrawLoadList(screen);
            if (_saveFiles.Count > 0)
            {
                screen.DrawText(_dialogFont, 112, 313, Text(974));
            }
        }
        else if (_menuMode == MenuMode.Save)
        {
            // El texto 975 ya lleva el espacio final (en ES no lo lleva); el
            // nombre se dibuja justo donde termina, sin separacion extra.
            int x = screen.DrawText(_dialogFont, 112, 313, TextExact(975));
            screen.DrawText(_dialogFont, x, 313, _saveInput);
        }
        else if (_menuMode == MenuMode.Overwrite)
        {
            screen.DrawText(_dialogFont, 112, 313, Text(977));
        }
        else if (_menuMode == MenuMode.Quit)
        {
            screen.DrawText(_dialogFont, 112, 313, Text(16));
        }
        else if (_menuStatus.Length > 0)
        {
            screen.DrawText(_dialogFont, 112, 313, _menuStatus);
        }

        _screen = screen;
        DrawCursor(mouseX, mouseY);
    }

    /// <summary>
    /// Lista de FUN_14f2_6175/5c66: 8 filas de 14 px en x=415, y=62. La fila 0
    /// es "More" al desplazarse; la 7 es "More"/"Exit".
    /// </summary>
    private void DrawLoadList(Screen screen)
    {
        if (_saveFiles.Count == 0)
        {
            screen.DrawText(_dialogFont, 417, 62, _menuTexts.NoFiles);
            return;
        }

        for (int row = 0; row < 8; row++)
        {
            int y = 62 + row * 14;
            screen.FillRect(415, y, 180, 11, 0);
        }

        // FUN_14f2_5c66: `di` es el indice de fichero que avanza solo cuando
        // se imprime un nombre. En la fila 0 de una pagina >0 se imprime
        // "More" y tambien avanza, por eso esa pagina empieza en page+1.
        int fileOffset = 0;
        for (int row = 0; row < 8; row++)
        {
            int y = 62 + row * 14;
            int index = _savePage + fileOffset;
            string name = index < _saveFiles.Count ? _saveFiles[index] : "";
            if (name.Length > 8)
            {
                name = name[..8];
            }

            if (row == 0)
            {
                if (_savePage == 0)
                {
                    screen.DrawText(_dialogFont, 417, y, name);
                }
                else
                {
                    screen.DrawText(_dialogFont, 417, y, _menuTexts.More);
                }
                fileOffset++;
            }
            else if (row == 7)
            {
                bool more = _savePage == 0
                    ? _saveFiles.Count != 7
                    : _savePage + 7 < _saveFiles.Count;
                screen.DrawText(_dialogFont, 417, y,
                                more ? _menuTexts.More : _menuTexts.Exit);
            }
            else
            {
                if (_savePage + row < _saveFiles.Count)
                {
                    screen.DrawText(_dialogFont, 417, y, name);
                    fileOffset++;
                }
                else
                {
                    screen.DrawText(_dialogFont, 417, y, _menuTexts.Exit);
                    break;
                }
            }
        }
    }

    /// <summary>
    /// handleObjCollision sin desplazamiento: se usa al combinar dos objetos del
    /// inventario o al usarlos directamente sobre otro objeto.
    /// </summary>
    private void PerformActionOn(int obj)
    {
        // El blanco esta en la barra (cursor y < 40): el original usa
        // genericResponse para los modos de objeto (darkseed.cpp:1522-1540).
        DispatchAction(obj, _actionMode, null, overItem: true);
    }

    /// <summary>
    /// darkseed.cpp:2030-2042: `_headAcheMessageCounter` avanza a 10.4 Hz y
    /// hace &amp; 63. Al dar la vuelta (0) pasa al siguiente mensaje de jaqueca
    /// (textos 9..13) si no se ha tomado la medicacion (o112) y no hay voz
    /// sonando. El mismo contador hace parpadear al jugador con la cinta.
    /// </summary>
    private void UpdateHeadache()
    {
        _headacheCounter = (_headacheCounter + 1) & 63;
        if (_headacheCounter != 0)
        {
            return;
        }
        _headacheMessageIdx++;
        if (_headacheMessageIdx > 4)
        {
            _headacheMessageIdx = 0;
        }
        if (_state.ObjectVar(112) == 0 && !_speech.IsPlaying)
        {
            ShowMessage(_texts.GetString(_headacheMessageIdx + 9).TrimEnd());
        }
    }

    private void ShowMessage(string text, int? speechIndex = null)
    {
        if (text.Length > 0)
        {
            Log($"mensaje \"{text.Replace("\r", " ").Replace("\n", " ")}\"");
        }
        if (text.Length > 0)
        {
            // Console::printTosText: reparte a 416 px. La primera pagina de 4
            // lineas se escribe ya; si hay una quinta, FUN_1e10_0cfa se bloquea
            // en FUN_14f2_566f y la escribe tras teclado/clic izquierdo nuevo.
            List<List<string>> pages =
                TextLayout.Paginate(_dialogFont, text, ConsoleLog.Width);
            if (_textPageWaiting)
            {
                // El original estaria bloqueado; no deberia llegar otro texto.
                foreach (List<string> extra in pages)
                {
                    _textPages.Enqueue(extra);
                }
            }
            else if (pages.Count > 0)
            {
                AddConsolePage(pages[0]);
                for (int i = 1; i < pages.Count; i++)
                {
                    _textPages.Enqueue(pages[i]);
                }
                _textPageWaiting = _textPages.Count > 0;
                if (_textPageWaiting)
                {
                    Log($"texto paginado paginas={pages.Count} " +
                        $"lineas={TextLayout.Wrap(_dialogFont, text, ConsoleLog.Width).Count}");
                }
            }
        }
        if (speechIndex is int index)
        {
            // Indice exacto de Console::printTosText (necesario con textos
            // duplicados en TOSTEXT.BIN: 566/562, 948/752, 481/548).
            _speech.Play(index);
        }
        else
        {
            PlaySpeechForText(text);
        }
    }

    private void AddConsolePage(List<string> page)
    {
        foreach (string line in page)
        {
            _console.AddLine(line);
        }
    }

    /// <summary>
    /// Espera de pagina de `FUN_14f2_566f`: termina con cualquier tecla
    /// disponible o con un clic izquierdo nuevo (no vale mantener pulsado).
    /// Devuelve true mientras la logica de la sala debe seguir congelada.
    /// </summary>
    private bool UpdateTextPageWait(int x, int y)
    {
        if (!_textPageWaiting)
        {
            return false;
        }
        bool advance = Raylib.GetKeyPressed() != 0 ||
                       Raylib.IsMouseButtonPressed(MouseButton.Left);
        // Gancho de pruebas: el clic sintetico de --click tambien pasa de
        // pagina, igual que el clic izquierdo real de FUN_14f2_566f.
        if (!advance && _debugClicks.Count > 0 &&
            _clock.Elapsed.TotalSeconds >= _nextDebugClick)
        {
            (int cx, int cy) = _debugClicks[0];
            _debugClicks.RemoveAt(0);
            _nextDebugClick = _clock.Elapsed.TotalSeconds + 1.0;
            Log($"debug clic de pagina ({cx},{cy})");
            advance = true;
        }
        // Con --actions la pagina se pasa sola cuando toca la siguiente
        // accion; la accion no se consume aqui, se ejecuta en el tick
        // siguiente (si no, el texto de mirar bloquearia la secuencia).
        if (!advance && _debugActions.Count > 0 &&
            _clock.Elapsed.TotalSeconds >= _nextDebugAction)
        {
            (int am, int ax, int ay) = _debugActions[0];
            Log($"debug accion de pagina, espera modo={am} ({ax},{ay})");
            advance = true;
        }
        // Con --play la pagina se pasa sola tras un margen para poder verla
        // en la captura.
        if (!advance && PlayAutoAdvance(1.2))
        {
            Log("play pasa pagina de texto");
            advance = true;
        }
        if (advance)
        {
            AddConsolePage(_textPages.Dequeue());
            _textPageWaiting = _textPages.Count > 0;
            Log($"texto pagina nueva pendientes={_textPages.Count}");
        }
        // FUN_14f2_566f bloquea el juego pero la pantalla sigue mostrando el
        // texto ya escrito. Si no se compone aqui, la primera pagina se queda
        // en negro (el retorno temprano salta el ComposeScene del final de
        // Update).
        ComposeScene(x, y);
        return true;
    }

    /// <summary>
    /// Console::printTosText: ademas de mostrar el texto lanza su voz
    /// (SPEECH/&lt;indice+1&gt;.VOC). Se busca el indice por el contenido porque
    /// los mensajes ya vienen formateados desde el usecode.
    /// </summary>
    private void PlaySpeechForText(string text)
    {
        if (text.Length == 0)
        {
            return;
        }
        int index = _texts.FindIndex(text);
        if (index >= 0)
        {
            _speech.Play(index);
        }
    }

    /// <summary>
    /// Clic con un modo de accion: el original busca el objeto bajo el cursor
    /// (1e10:735f), lleva al jugador a su punto de aproximacion y deja la
    /// accion pendiente hasta llegar (74b9:72-96).
    /// </summary>
    private void ActionClick(int x, int y)
    {
        if (HotspotAt(x, y) is not HotspotHit found)
        {
            // 74b9:7613-7619: sin objeto bajo el cursor el clic no hace nada.
            // El texto 938 solo sale al volver de un paseo (84d3).
            Log($"accion {CursorModes.Name(_actionMode)} sin objeto ({x},{y})");
            return;
        }
        _pendingActionObject = found.ObjectNumber;
        _pendingActionMode = _actionMode;
        _pendingActionCursor = (x, y);
        // 74b9:7628-7637: el punto de caminata por defecto es el cursor. La
        // tabla estatica (dir != 4) o los casos especiales pueden moverlo; el
        // centro del conector no interviene nunca (el original solo usa el
        // rectangulo para saber que objeto hay debajo).
        _pendingActionPoint = (x, y);
        // Los casos especiales de 74b9 consultan el raton (77F6/77F8) y el
        // modo de accion (7DA2); p. ej. el reloj de ROOM61 (id 35) solo se
        // aproxima a (437,203) con o22 < 2 y el raton por debajo de y=0x28.
        // La columna `from` de la tabla es 0x90CC, la SALA actual
        // (darkseed.cpp:636-646 compara `_room->_roomNumber`), no el area de
        // entrada (`_currentArea`). Con `_currentArea` la puerta 59 de ROOM3
        // caia en el destino por defecto de ROOM9: (520,229), la escalera.
        var walkRuntime = new RuleRuntime(x, y, _actionMode);
        // 74b9:637-657: para los objetos 104..108 el original usa
        // `_roomObj[i].xOffset + 30`, no la X del cursor; el conector es el
        // rectangulo de ese mismo objeto. Con la X del cursor los cuatro
        // armarios y el fogon acababan todos en el mismo punto.
        int areaX = found.Connector?.X ?? x;
        if (_walkTargets.Find(found.ObjectNumber, _roomId, _state, areaX, walkRuntime)
                is (int wx, int wy, int face))
        {
            _pendingFace = face;
            Log($"accion {CursorModes.Name(_actionMode)} objeto={found.ObjectNumber} " +
                $"tipo={found.Type} movido={found.Moved} destino=({wx},{wy}) dir={face}");
            WalkTo(wx, wy);
            return;
        }
        // dir 4 (o id sin entrada): se camina al cursor. El original ajusta
        // luego la Y y, si no hay ruta, avanza recto hasta chocar.
        Log($"accion {CursorModes.Name(_actionMode)} objeto={found.ObjectNumber} " +
            $"tipo={found.Type} movido={found.Moved} destino=({x},{y}) dir=cursor");
        WalkTo(x, y);
    }

    /// <summary>Ejecuta la accion pendiente al llegar al punto de aproximacion.</summary>
    private void PerformAction()
    {
        ActionMode mode = _pendingActionMode;
        (int cx, int cy) = _pendingActionCursor;
        _pendingActionObject = -1;

        // 74b9:8404-842C: al llegar se repite 735F con la posicion del clic
        // (5C1E/5C20) y solo se despacha si sigue habiendo conector activo.
        HotspotHit? hit = HotspotAt(cx, cy, mode);
        Log($"accion modo={CursorModes.Name(mode)} ({(int)mode}) clic=({cx},{cy}) " +
            $"punto=({_pendingActionPoint.X},{_pendingActionPoint.Y}) " +
            $"objeto={(hit is HotspotHit h ? h.ObjectNumber : -1)}");

        // 74b9:8436-84AA: una salida (tipo 0, 4 o >= 10) con obj <= 5 y sin
        // objeto movido no despacha nada.
        bool exitConnector = hit is HotspotHit found &&
            found.Type is RoomConnector.TypeHotspot
                       or RoomConnector.TypeTransition
                       or >= 10;
        if (hit is HotspotHit resolved &&
            !(exitConnector && resolved.ObjectNumber <= 5 && !resolved.Moved))
        {
            // darkseed.cpp:1518-1521: mientras el baul de ROOM61 no se ha
            // apartado lo suficiente (objectVar[22] < 2) el reloj (objeto 35)
            // queda tapado por el baul y el original redirige *cualquier*
            // accion sobre el al objeto 22 (empujar). Solo fuera de la barra
            // de inventario (cursor.getY() > 40).
            int target = resolved.ObjectNumber;
            if (target == 35 && _state.ObjectVar(22) < 2 && cy > 40)
            {
                Log($"redireccion reloj 35 -> baul 22 (o22={_state.ObjectVar(22)})");
                target = 22;
            }
            DispatchAction(target, mode,
                           InteractionText(target), overItem: false,
                           movedObject: resolved.Moved);
            return;
        }
        if (hit is null)
        {
            // 74b9:84D3-84DC: nada bajo el cursor -> texto 938.
            ShowMessage(_texts.GetString(938).TrimEnd());
        }
        if ((int)mode > (int)ActionMode.Look)
        {
            _actionMode = ActionMode.Pointer;
            _cursorShape = CursorShape.Pointer;
        }
    }

    /// <summary>
    /// Texto de respaldo de un objeto de la sala cuando usecode no responde
    /// (tabla `interactions.tsv`); si no hay entrada, el 938 del original.
    /// </summary>
    private string InteractionText(int obj)
    {
        Interaction? interaction = _interactions.Find(_roomId, obj);
        return interaction is not null && interaction.Value.TextStart >= 0
            ? _texts.GetString(interaction.Value.TextStart).TrimEnd()
            : _texts.GetString(938).TrimEnd();
    }

    /// <summary>
    /// handleObjCollision (darkseed.cpp:1517-1663): la mano usa useCode, la lupa
    /// lookCode y los modos de objeto (>=5) tienen su propia rutina. Al acabar,
    /// los modos mayores que mirar vuelven al puntero (darkseed.cpp:882-889).
    /// </summary>
    private void DispatchAction(int obj, ActionMode mode, string? fallback,
                                bool overItem, bool movedObject = false)
    {
        bool giger = IsGigerRoom(_roomId);
        UsecodeResult result = mode switch
        {
            ActionMode.Look => _usecode.Look(obj, _state, giger, overItem),
            ActionMode.Hand => _usecode.Hand(obj, _state, _roomId, giger, true),
            _ => _usecode.UseItem((int)mode, obj, overItem, _state, _roomId),
        };
        ApplyUsecode(result, fallback, movedObject,
                     _usecode.SpeechIndexFor(result.Message));
        if ((int)mode > (int)ActionMode.Look)
        {
            _actionMode = ActionMode.Pointer;
            _cursorShape = CursorShape.Pointer;
        }
    }

    /// <summary>Room::isGiger() (room.cpp): salas 38..60 y 66+.</summary>
    private static bool IsGigerRoom(int room) => WorldAssets.IsGiger(room);

    private void PlayRoomObjectSound(RoomObject roomObject)
    {
        // room.cpp:975-993: sonidos ligados al frame que acaba de avanzar.
        int frame = roomObject.Motion.Frame;
        switch (_roomId)
        {
            case 7 when frame == 0:
                PlaySfx(43); // reloj del living
                break;
            case 7 when frame == 5:
                PlaySfx(44);
                break;
            case 5 when frame is 1 or 3:
                PlaySfx(53); // mosquito del pasillo
                break;
            case 17 when frame == 6 && !_animation.IsPlaying:
                PlaySfx(54); // bibliotecario (room.cpp:975-978)
                break;
            case 67 when frame == 6:
                PlaySfx(50); // barbero
                break;
        }
    }

    private void ApplyUsecode(UsecodeResult result, string? fallback,
                              bool movedObject = false, int? speechIndex = null)
    {
        foreach (string pending in result.Pending)
        {
            ApplyPending(pending);
        }
        if (result.Sound is int sfx)
        {
            PlaySfx(sfx);
        }
        foreach (int pickUp in result.InventoryAdd)
        {
            _inventoryBar.AddItem(pickUp);
            _state.Inventory.Add(pickUp);
            // inventory.cpp:156-162: Inventory::addItem siempre reproduce el
            // sfx 6 (PICKUPIT.SFX) al meter un objeto en la barra.
            PlaySfx(6);
            Log($"inventario +{pickUp} ({_catalog.GetName(pickUp)}) items={_inventoryBar.Items.Count}");
        }
        foreach (int drop in result.InventoryRemove)
        {
            _inventoryBar.RemoveItem(drop);
            _state.Inventory.Remove(drop);
            Log($"inventario -{drop} ({_catalog.GetName(drop)}) items={_inventoryBar.Items.Count}");
        }
        if (result.Consumed is int consumed)
        {
            // usecode.cpp:466-481: la recogida llama a removeObjectFromRoom en
            // el acto. Sin esto el conector sigue vivo (se podia recoger dos
            // veces) y los objetos tipo 2 seguian dibujandose hasta recargar.
            if (movedObject)
            {
                // room.cpp:1315-1327: con _collisionType != 0 (objeto movido
                // bajo el cursor) solo se hace setMoveObjectRoom(253), que es
                // lo que deja de dibujarlo y de resolverlo en 6f46. Sin esto
                // el paquete 31/32/33 seguia en pantalla tras recogerlo.
                _state.Flags[$"x{consumed}"] = 1;
                _state.SetMoveObjectRoom(consumed, 253);
            }
            else
            {
                // room.cpp:1315-1324: con _collisionType == 0 el objeto solo
                // se apaga en la instancia de sala actual; la persistencia la
                // decide usecode con moveObjectRoom (254/100...). No se marca
                // `x<obj>`: eso lo ocultaba tambien al recargar y no ocurre en
                // el original (ROOM16: los bienes 36..40 reaparecen al entrar
                // otra vez, el whisky 7 no porque usecode lo mueve a 100).
                _roomObjects.RemoveAll(roomObject => roomObject.ObjNum == consumed);
                _room.RemoveObjectFromRoom(consumed);
            }
            Log($"objeto {consumed} retirado de la sala" +
                (movedObject ? " (movido -> 253)" : ""));
        }
        if (result.FullscreenPicture is string picture)
        {
            ShowFullscreen(picture);
        }
        if (result.NewRoom is int newRoom)
        {
            // El original cambia de sala con changeToRoom: la tabla de areas
            // decide posicion y direccion (aqui, la rama del beamer).
            _previousRoomId = _roomId;
            ChangeToRoom(newRoom, false);
            return;
        }
        // El original nunca combina el texto de respaldo de la sala con una
        // accion de usecode: useCode imprime su propio texto o arranca la
        // animacion/cambio. El respaldo solo vale si usecode no hizo nada.
        bool acted = result.Pending.Count > 0 ||
                     result.InventoryAdd.Count > 0 ||
                     result.InventoryRemove.Count > 0 ||
                     result.Consumed is not null ||
                     result.FullscreenPicture is not null ||
                     result.NewRoom is not null ||
                     result.Sound is not null;
        string text = result.Message ?? (acted ? "" : fallback) ?? "";
        ShowMessage(text, speechIndex);
    }

    /// <summary>
    /// Room::loadRoomMusic: si no hay musica sonando o la sala anterior tenia
    /// otra musica, arranca (en bucle) la de esta sala. Los .MID son SMF
    /// estandar y los reproduce el secuenciador MIDI del sistema.
    /// </summary>
    private void LoadRoomMusic()
    {
        if (!_soundsOn)
        {
            Log($"musica sala {_roomId}: silencio");
            return;
        }
        MusicId next = MusicCatalog.RoomMusicFor(_roomId);
        MusicId previous = _musicRoomId >= 0
            ? MusicCatalog.RoomMusicFor(_musicRoomId)
            : MusicId.None;
        if ((!_music.IsPlaying || previous != next) && next != MusicId.None)
        {
            PlayMusic(next, _roomId);
        }
        else
        {
            Log($"musica sala {_roomId}: {next} (sin cambios, " +
                $"sonando={_music.IsPlaying})");
        }
    }

    /// <summary>Sound::playMusic(MusicId, loop = true).</summary>
    private void PlayMusic(MusicId music, int roomId)
    {
        string? path = MusicCatalog.PathFor(_gameDir, music);
        if (path is null)
        {
            Log($"musica {music}: falta {MusicCatalog.CdName(music)} en SOUND/");
            return;
        }
        if (_music.Play(path, MusicCatalog.Loops(music)))
        {
            _musicRoomId = roomId;
        }
    }

    /// <summary>Sound::playMusic(StartMusicId): musica de secuencia, sin bucle.</summary>
    private void PlayMusic(StartMusicId music)
    {
        string? path = MusicCatalog.PathFor(_gameDir, music);
        if (path is null)
        {
            Log($"musica {music}: falta {MusicCatalog.CdName(music)} en SOUND/");
            return;
        }
        _music.Play(path, MusicCatalog.Loops(music));
        // La musica de secuencia no es la de la sala: al acabar, loadRoomMusic
        // la vuelve a arrancar (isPlayingMusic() = false).
        _musicRoomId = -1;
    }

    /// <summary>Sound::startFadeOut si hay musica sonando.</summary>
    private void FadeOutMusic()
    {
        if (_music.IsPlaying)
        {
            _music.StartFadeOut();
        }
    }

    /// <summary>
    /// Sound::playSfx de la version CD: id 1..48 (sin 43/44), un solo efecto a
    /// la vez y sin repetir si el anterior sigue sonando. Los .SFX son VOC de
    /// 8 bits sin signo; se convierten a WAV 16 bits y se cachean.
    /// </summary>
    private void PlaySfx(int id)
    {
        if (!SfxCatalog.IsPlayableOnCd(id))
        {
            Log($"sfx {id} sin efecto en la version CD");
            return;
        }
        if (_hasCurrentSfx && Raylib.IsSoundPlaying(_currentSfx))
        {
            Log($"sfx {id} ignorado: sigue sonando {_lastSfx}");
            return;
        }
        if (!_sfxCache.TryGetValue(id, out Sound sound))
        {
            string? path = SfxCatalog.PathFor(_gameDir, id);
            if (path is null)
            {
                Log($"sfx {id}: falta {SfxCatalog.Name(id)} en SOUND/");
                return;
            }
            SfxFile sfx = SfxFile.Load(path);
            Wave wave = Raylib.LoadWaveFromMemory(".wav", sfx.ToWave16());
            sound = Raylib.LoadSoundFromWave(wave);
            Raylib.UnloadWave(wave);
            _sfxCache[id] = sound;
            Log($"sfx cache {id} {Path.GetFileName(path)} {sfx.DurationMs}ms " +
                $"rate={sfx.SampleRate}");
        }
        Raylib.PlaySound(sound);
        _currentSfx = sound;
        _hasCurrentSfx = true;
        _lastSfx = id;
        Log($"sfx {id} {SfxCatalog.Name(id)} suena={Raylib.IsSoundPlaying(sound)} " +
            $"frames={sound.FrameCount} device={Raylib.IsAudioDeviceReady()}");
    }

    private void WalkTo(int x, int y, bool force = false)
    {
        if (_delbertHeroWaiting && !force)
        {
            return;
        }
        // Player::updateWalkTarget + createConnectorPathToDest (player.cpp:160-355):
        // linea directa si se puede; si no, cadena de nodos de paseo.
        _arrivalPending = false;
        _path = _room.BuildWalkPath(_roomId, _player.X, _player.Y, x, y,
                                    out int targetX, out int targetY);
        if (_path.Count == 0)
        {
            // 1e10:74b9:697-698: si no hay ruta, el destino sigue siendo el
            // punto ajustado y el jugador camina recto hasta chocar con el
            // borde transitable (FUN_14f2_8ea3). Sin este punto la accion
            // pendiente se quedaba sin llegada (cama de ROOM01, etc.).
            _path.Add((targetX, targetY));
        }
        _player.SetPath(_path);
        Log($"camino {_path.Count} puntos ({_player.X},{_player.Y})->({targetX},{targetY})" +
            (_path.Count > 0
                ? " [" + string.Join(" ", _path.Select(p => $"({p.X},{p.Y})")) + "]"
                : ""));
    }

    /// <summary>
    /// Cierre de la llegada pendiente. Se ejecuta cuando ya termino el giro
    /// pedido por la secuencia de accion (o en el tick siguiente si la
    /// direccion ya era la correcta, como el `changeDirection + return`).
    /// </summary>
    private void CompleteArrival()
    {
        _arrivalPending = false;
        if (_pendingActionObject >= 0)
        {
            PerformAction();
        }
        else
        {
            TryDoor();
        }
    }

    /// <summary>
    /// Llegada a un punto de paseo (1e10:74b9:289-511). Si el clic fue sobre
    /// una puerta se gira primero a la direccion del area de salida
    /// (0x73DC -> 0x7DBC, FUN_14f2_5466) y la comprobacion se hace al frame
    /// siguiente (0x5CF6). La transicion **no** la decide la puerta pulsada:
    /// se recorre la tabla de areas de la sala y se compara la caja del
    /// jugador escalada con cada area cuyo Flags sea su direccion (301-313).
    /// </summary>
    private void TryDoor()
    {
        if (_doorEnabled)
        {
            // 74b9:291-296: girar a la direccion destino y salir. El giro es
            // animado; la comprobacion de areas espera a que termine.
            _doorEnabled = false;
            _doorCheckPending = true;
            _player.TurnTo(Player.FromCode(_pendingDoorFace));
            Log($"puerta giro dir={_pendingDoorFace} " +
                $"giro={(_player.Turning ? "animado" : "directo")}");
            return;
        }
        if (!_doorCheckPending)
        {
            return;
        }
        _doorCheckPending = false;

        // 0x7753/0x743C: ancho y alto del sprite del jugador escalados por la
        // profundidad (FUN_1e10_51cc). Se usa el frame de caminata, no el idle:
        // en este punto del original `_heroMoving` sigue a true y
        // `updateSprite()` deja `_frameIdx = walkFrameIdx + walkFrameOffset`
        // (darkseed.cpp:545-559, 693-711). El frame idle es mas estrecho y las
        // areas de puerta quedan fuera de la caja por pocos pixeles (ROOM0->2).
        int frame = _player.WalkSpriteIndex;
        Sprite body = frame >= 0 && frame < _playerSet.Sprites.Length
            ? _playerSet.Sprites[frame]
            : _playerSet.Sprites[0];
        (int playerW, int playerH) = RoomScaling.ScaledSize(
            _roomId, _player.Y, body.Width, body.Height, _animation.Threshold);
        // El modelo de paseo del port (BFS de celdas de 5 px y parada al primer
        // pixel no transitable) deja al jugador 1-2 px mas abajo que el
        // original, y las areas de puerta son tiras de 2x15: ROOM0->4 fallaba
        // por 1 px (caja 96..195, area y=94..96). Se da 2 px de holgura a la
        // caja solo en la comprobacion de areas de puerta.
        const int DoorBoxTolerance = 2;
        playerW += DoorBoxTolerance * 2;
        playerH += DoorBoxTolerance * 2;
        Log($"puerta {_roomId}: chequeo pos=({_player.X},{_player.Y}) " +
            $"caja=({_player.X - playerW / 2}..{_player.X + playerW / 2}," +
            $"{_player.Y - playerH}..{_player.Y}) dir={Player.ToCode(_player.Facing)}");
        bool areaMatched = false;

        foreach (RoomArea area in _room.Areas)
        {
            if (area.Room == 0xFF)
            {
                continue;
            }
            if (!RoomDefinition.Overlaps(area, _player.X, _player.Y, playerW, playerH))
            {
                continue;
            }
            if (area.Flags != Player.ToCode(_player.Facing))
            {
                continue;
            }
            areaMatched = true;
            int destination = area.Room;
            DoorOutcome? door = _doors.Check(_roomId, destination, _state,
                new RuleRuntime(0, 0, _actionMode,
                                _player.IsAutoWalkingToBed));
            Log($"puerta {_roomId}: area={destination} " +
                $"{(door is null ? "libre" : door.Blocked ? "bloqueada" : "accion")}");
            if (door is not null && door.Blocked)
            {
                // 74b9: guardas independientes: 11->15/16 con hora > 64800 y
                // o52 == 1 imprime 936 y 437 seguidos (darkseed.cpp:736-778).
                foreach (int message in door.Texts)
                {
                    ShowMessage(_texts.GetString(message).TrimEnd());
                }
                continue;
            }
            if (door is not null && door.Loads.Count > 0)
            {
                (string nsp, int type, int slot) = door.Loads[0];
                // 74b9:433-469: las escaleras colocan al jugador antes de
                // cargar el .NSP (la de bajada solo actua desde (466,195)).
                if (_roomId == 6 && destination == 5)
                {
                    // 75C0 = 0x15A y luego +4 -> (0x15E,0xB0).
                    _player.SetPosition(0x15E, 0xB0);
                }
                else if (_roomId == 5 && destination == 6)
                {
                    if (_player.X != 0x1D2 || _player.Y != 0xC3)
                    {
                        continue;
                    }
                    _player.SetPosition(_player.X - 0x23, _player.Y);
                }
                if (type == 14)
                {
                    PlaySfx(1);
                }
                else if (type == 25)
                {
                    PlaySfx(15);
                }
                StartPlayerAnimation(nsp, type, slot);
                return;
            }
            // 74b9:487-507: la sala cambia siempre; solo se omite parar y
            // redibujar la caminata en 0x13..0x17 y 0x22.
            _previousRoomId = _roomId;
            ChangeToRoom(destination, false);
            return;
        }
        // Diagnostico: la puerta pulsada no cae en ninguna area con la
        // direccion del jugador. Se deja la caja usada en el log para poder
        // compararla con el area del ROM.
        if (!areaMatched)
        {
            Log($"puerta {_roomId}: sin area pos=({_player.X},{_player.Y}) " +
                $"dir={Player.ToCode(_player.Facing)} frame={frame} " +
                $"caja=({_player.X - playerW / 2}..{_player.X + playerW / 2}," +
                $"{_player.Y - playerH}..{_player.Y}) " +
                $"areas={_room.Areas.Length}");
        }
    }

    // ---- doCircles / newGame (intro) --------------------------------------

    /// <summary>`doCircles` (darkseed.cpp:2646): Mike duerme en (0x87,0x5B).</summary>
    private const int IntroBedX = 0x87;   // 135
    private const int IntroBedY = 0x5B;   // 91

    /// <summary>`case 1` de `updateAnimation`: al despertar queda en (0xDF,0xBE).</summary>
    private const int IntroStandX = 0xDF; // 223
    private const int IntroStandY = 0xBE; // 190

    /// <summary>Iris de `doCircles`: xOffset de 5 en 5 hasta 260 (52 pasos).</summary>
    private const int IntroRingStep = 5;
    private const int IntroRingLast = 260;

    /// <summary>
    /// `newGame()` (darkseed.cpp:2729) tras la cutscene 'J': `doCircles()` carga
    /// BEDSLEEP.NSP, coloca a Mike en la cama (135,91), arranca la animacion de
    /// despertar (tipo 1, hueco 0) y revela la sala con el iris; al terminar el
    /// iris se imprime el texto 8 (el unico de `newGame`, darkseed.cpp:2778).
    /// Los textos 944/12/14 pertenecen al reloj y a los cambios de dia.
    /// </summary>
    private void StartIntro()
    {
        _player = new Player(IntroBedX, IntroBedY, _roomId);
        _player.SetDirection(1);
        _animation.Load("bedsleep.nsp");
        _animation.Setup(0, 1);
        // darkseed.cpp:2773-2776: newGame limpia la consola antes de doCircles.
        _console.Clear();
        StartIris(8);
        _introNewGame = true;
        Log($"intro: doCircles jugador=({IntroBedX},{IntroBedY}) " +
            $"nsp={_animation.Set?.Name} tipo={_animation.Type} " +
            $"frames={_animation.Set?.NumFrames(0)}");
    }

    /// <summary>
    /// Iris circular de `doCircles` (darkseed.cpp:2669-2717): captura la
    /// pantalla, la deja en negro y la descubre en circulos de radio creciente
    /// (un `wait()` de 16 ms por paso). Al acabar imprime el texto indicado.
    /// </summary>
    private void StartIris(int text)
    {
        _intro = true;
        _introRing = true;
        _introRadius = 0;
        _introRingText = text;
        _introNewGame = false;
        _cursorVisible = false;
    }

    private void StepIntroRing()
    {
        _introRadius += IntroRingStep;
        if (_introRadius < IntroRingLast)
        {
            return;
        }
        _introRadius = IntroRingLast;
        _introRing = false;
        _intro = false;
        _cursorVisible = true;

        int text = _introRingText;
        _introRingText = 0;
        if (text > 0)
        {
            // newGame: _console->printTosText(8); cambio de dia: 12 o 14.
            ShowMessage(_texts.GetString(text).TrimEnd());
            Log($"iris completo: texto {text}");
        }
        if (_introNewGame)
        {
            _introNewGame = false;
            _state.IntroPending = false;
            _state.IntroStage = 3;
            SaveState();
        }
    }

    /// <summary>
    /// `doCircles`: las lineas 175-y y 176+y se copian desde x=320-((int)ceil(
    /// sqrt(r*r-y*y))*3)>>1 hasta el mismo margen a la derecha; el resto de la
    /// pantalla queda negra. Aqui se ennegrece lo que cae fuera del circulo
    /// (el interior ya esta compuesto por la sala y el jugador).
    /// </summary>
    private static void ApplyIntroRing(Screen screen, int radius)
    {
        int rows = Math.Min(radius, 175);
        byte[] pixels = screen.Pixels;
        var revealed = new bool[Screen.Height];
        for (int y = 0; y < rows; y++)
        {
            revealed[175 - y] = true;
            if (176 + y < Screen.Height)
            {
                revealed[176 + y] = true;
            }
        }
        for (int row = 0; row < Screen.Height; row++)
        {
            if (!revealed[row])
            {
                Array.Clear(pixels, row * Screen.Width, Screen.Width);
            }
        }
        for (int y = 0; y < rows; y++)
        {
            int local6 = radius * radius - y * y;
            int half = (CeilSqrt(local6) * 3) >> 1;
            ClearRowOutside(pixels, 175 - y, half);
            ClearRowOutside(pixels, 176 + y, half);
        }
    }

    private static void ClearRowOutside(byte[] pixels, int row, int half)
    {
        if (row < 0 || row >= Screen.Height)
        {
            return;
        }
        int offset = row * Screen.Width;
        int left = Math.Clamp(Screen.Width / 2 - half, 0, Screen.Width);
        int right = Math.Clamp(Screen.Width / 2 + half, 0, Screen.Width);
        Array.Clear(pixels, offset, left);
        Array.Clear(pixels, offset + right, Screen.Width - right);
    }

    /// <summary>El bucle del original suma 1,3,5,... hasta local_6.</summary>
    private static int CeilSqrt(int value)
    {
        int root = (int)Math.Sqrt(value);
        return root * root >= value ? root : root + 1;
    }

    /// <summary>
    /// Carga un .NSP de animacion con cache (equivale a `_player->loadAnimations`).
    /// </summary>
    private ObjectAnimation? LoadAnimation(string name)
    {
        if (_objectCache.TryGetValue(name, out ObjectAnimation? cached))
        {
            return cached;
        }
        try
        {
            var animation = ObjectAnimation.Load(
                Path.Combine(_gameDir, "ROOM"), name);
            _objectCache[name] = animation;
            return animation;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            Log($"animacion {name}: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Interpreta los `Pending` que emiten las rutinas de usecode:
    /// `anims:<nsp>` carga el NSP, `anim:<tipo>:<hueco>` arranca la secuencia.
    /// </summary>
    private void ApplyPending(string pending)
    {
        if (pending.StartsWith("seq:", StringComparison.Ordinal))
        {
            string name = pending[4..];
            FullscreenSequence.Kind? kind = name switch
            {
                "dcop" => FullscreenSequence.Kind.DCop,
                "sargo" => FullscreenSequence.Kind.Sargo,
                "ganc" => FullscreenSequence.Kind.Ganc,
                "keeper" => FullscreenSequence.Kind.Keeper,
                "stuff" => FullscreenSequence.Kind.StuffPlayer,
                "lib" => FullscreenSequence.Kind.LibAnim,
                "won" => FullscreenSequence.Kind.WonGame,
                _ => null,
            };
            if (kind is FullscreenSequence.Kind value)
            {
                StartSequence(value);
            }
            else
            {
                Log($"secuencia desconocida {name}");
            }
            return;
        }
        if (pending.StartsWith("anims:", StringComparison.Ordinal))
        {
            _animation.Load(pending[6..]);
            Log($"animacion carga {pending[6..]}");
            return;
        }
        if (pending.StartsWith("anim:", StringComparison.Ordinal))
        {
            string data = pending[5..];
            string[] parts = data.Split(':');
            if (parts.Length == 2 &&
                int.TryParse(parts[0], out int type) &&
                int.TryParse(parts[1], out int slot))
            {
                _animation.Setup(slot, type);
                Log($"animacion tipo={type} hueco={slot} nsp={_animation.Set?.Name}");
            }
            else if (data.EndsWith(".nsp", StringComparison.OrdinalIgnoreCase))
            {
                _animation.Load(data);
                Log($"animacion carga {data}");
            }
            else
            {
                Log($"pendiente {pending} (secuencia sin portar)");
            }
            return;
        }
        if (pending.StartsWith("anim-fuera-sala30:", StringComparison.Ordinal))
        {
            if (_roomId != 30)
            {
                ShowMessage(_texts.GetString(488).TrimEnd());
            }
            return;
        }
        if (pending.StartsWith("dir:", StringComparison.Ordinal))
        {
            if (int.TryParse(pending[4..], out int direction))
            {
                _player.SetDirection(direction);
            }
            return;
        }
        Log($"pendiente {pending}");
    }

    // ------------------------------------------------------------------
    // IPlayerAnimationHost: puente entre el motor de animacion (Core) y el
    // bucle del juego.
    // ------------------------------------------------------------------

    Player IPlayerAnimationHost.Player => _player;
    GameState IPlayerAnimationHost.State => _state;
    SpriteSet IPlayerAnimationHost.PlayerSpriteSet => _playerSet;
    int IPlayerAnimationHost.RoomId => _roomId;
    bool IPlayerAnimationHost.IsGiger => IsGigerRoom(_roomId);
    bool IPlayerAnimationHost.IsOutside => IsOutsideRoom(_roomId);
    int IPlayerAnimationHost.HeadacheMessageCounter => _headacheCounter;

    int IPlayerAnimationHost.PhoneStatus
    {
        get => _phoneStatus;
        set => _phoneStatus = value;
    }

    int IPlayerAnimationHost.PreviousRoom
    {
        get => _previousRoomId;
        set => _previousRoomId = value;
    }

    void IPlayerAnimationHost.ChangeRoom(int room) =>
        ChangeRoomCore(room, false);

    void IPlayerAnimationHost.ChangeRoomDirect(int room) =>
        ChangeRoomCore(room, true);

    /// <summary>
    /// `changeToRoom(room, placeDirectly)` desde una animacion: `_previousRoom`
    /// ya lo fijo la animacion (animation.cpp), asi que se usa tal cual.
    /// </summary>
    private void ChangeRoomCore(int room, bool placeDirectly)
    {
        Log($"animacion cambia de sala {_roomId}->{room} " +
            $"previa={_previousRoomId} directo={placeDirectly}");
        ChangeToRoom(room, placeDirectly);
        SaveState();
    }

    /// <summary>
    /// `DarkseedEngine::changeToRoom` (darkseed.cpp:1097-1211). Es el unico
    /// camino para entrar en una sala: resetea las variables de un solo uso,
    /// carga la sala, oscurece el cielo, aplica los ajustes por sala, coloca al
    /// jugador (ramas de animacion o tabla de areas), refresca el sprite,
    /// reinicia la sala, cambia la musica e imprime la descripcion.
    /// </summary>
    private void ChangeToRoom(int newRoom, bool placeDirectly)
    {
        // darkseed.cpp:1116-1123: variables que solo valen para la sala actual.
        _state.SetObjectVar(99, 0);
        _state.SetObjectVar(66, 0);
        _state.SetObjectVar(67, 0);
        _state.SetObjectVar(68, 0);
        if (_state.ObjectVar(53) == 3)
        {
            _state.SetObjectVar(53, 0);
        }

        LoadRoom(newRoom);                                  // 1125

        DarkenSky();                                        // 1127
        if (newRoom == 54)                                  // 1128-1130
        {
            _state.SetObjectVar(21, 0);
        }
        if ((newRoom == 9 && _previousRoomId == 3) ||
            (newRoom == 3 && _previousRoomId == 9))         // 1131-1133
        {
            _state.SetObjectVar(59, 1);
        }
        if ((newRoom == 0 && _previousRoomId == 2) ||
            (newRoom == 2 && _previousRoomId == 0))         // 1134-1136
        {
            _state.SetObjectVar(78, 1);
        }

        PlacePlayerAfterRoomChange(newRoom, placeDirectly);  // 1137-1202

        // darkseed.cpp:1160: la llegada con cutscene ('E') sale de changeToRoom
        // antes de initRoom/loadRoomMusic/descripcion; la cutscene manda.
        if (_cutscene is not null)
        {
            return;
        }

        // darkseed.cpp:1199-1201: bajar delante de la casa el primer dia.
        if (_previousRoomId == 10 && newRoom == 6 &&
            _state.ObjectVar(47) == 0 && _state.Day == 1)
        {
            _state.SetObjectRunningCode(47, 2);
        }

        if (!_animation.IsPlaying)                           // 1204-1206
        {
            _player.UpdateSprite();
        }
        InitRoom();                                         // 1207
        LoadRoomMusic();                                    // 1209
        PrintRoomDescription();                             // 1210

        // handleInput (darkseed.cpp:1009-1011): tras cambiar de sala el jugador
        // esta en el punto de llegada; si va solo a la cama, sigue el paseo.
        if (_player.IsAutoWalkingToBed && !_animation.IsPlaying)
        {
            SetPlayerTowardsBedroom();
        }
    }

    /// <summary>
    /// `Room::initRoom` (room.cpp:133-152): reinicia los contadores de las 30
    /// secuencias y las variables del perro (45) y de Delbert (141).
    /// </summary>
    private void InitRoom()
    {
        _animation.ResetAllIndices();
        if (_state.ObjectVar(141) == 10)
        {
            _state.SetObjectVar(141, 11);
        }
        if (_state.ObjectVar(45) < 3)
        {
            _state.SetMoveObjectX(19, 1000);
        }
        _state.SetMoveObjectX(45, 230);
        if (_state.ObjectVar(45) < 3)
        {
            _state.SetObjectVar(45, 0);
            _state.SetMoveObjectPosition(19, 230, 205);
        }
        if (_state.ObjectVar(141) == 8)
        {
            _state.SetObjectVar(141, 7);
        }
    }

    /// <summary>
    /// `Room::darkenSky` (room.cpp:1463-1479): de noche (a partir de las 17:00)
    /// en las salas exteriores la paleta se oscurece; cuanto mas tarde, mas.
    /// </summary>
    private void DarkenSky()
    {
        if (!IsOutsideRoom(_roomId) || _state.TimeInSeconds / 3600 <= 16)
        {
            return;
        }
        int timeOffset = _state.TimeInSeconds - 61200;
        if (timeOffset == 0)
        {
            timeOffset = 1;
        }
        int divisor = 26 - timeOffset / 750;
        if (divisor <= 0)
        {
            divisor = 1;
        }
        // room.cpp:1465: se parte de la paleta original de la sala, no de la
        // que ya esta oscurecida; si no, cada tick la oscureceria otra vez.
        Rgb[] colors = (_basePalette ?? _palette).ToArray();
        for (int i = 0; i < colors.Length; i++)
        {
            colors[i] = new Rgb(Darken(colors[i].R, divisor),
                                Darken(colors[i].G, divisor),
                                Darken(colors[i].B, divisor));
        }
        _palette = Palette.FromColors(colors);
        Log($"darkenSky: hora={_state.TimeInSeconds / 3600} divisor={divisor}");

        static byte Darken(byte value, int divisor)
        {
            int p = value == 0 ? 1 : value;
            return (byte)Math.Max(0, p - p / divisor);
        }
    }

    /// <summary>`Room::printRoomDescriptionText` (room.cpp:745-750).</summary>
    private void PrintRoomDescription()
    {
        int textId = RoomTexts.Description(_roomId);
        if (textId == 0)
        {
            return;
        }
        string text = _texts.GetString(textId).TrimEnd();
        if (text.Length > 0)
        {
            ShowMessage(text);
            Log($"descripcion sala={_roomId} texto={textId}");
        }
    }

    void IPlayerAnimationHost.GotoNextMorning()
    {
        // darkseed.cpp: gotoNextMorning.
        _state.Day++;
        _state.SetObjectVar(47, 0);
        _state.SetObjectVar(62, 0);
        _state.SetObjectVar(112, 0);
        _state.SetObjectVar(52, 1);
        _state.TimeInSeconds = 32400;
        _speech.Reset();
        if (_state.Day == 2)
        {
            _state.SetMoveObjectRoom(7, 253);
        }
        else if (_state.Day == 3)
        {
            _state.SetMoveObjectRoom(7, 255);
        }
        SaveState();
        Log($"nuevo dia {_state.Day} hora={_state.TimeInSeconds}");
    }

    void IPlayerAnimationHost.PlayDayChangeCutscene()
    {
        string id = _state.Day switch
        {
            2 => "B",
            3 => "C",
            4 => "Y",
            _ => "",
        };
        if (id.Length == 0)
        {
            return;
        }
        StartCutscene(id[0]);
    }

    /// <summary>
    /// `_cutscene.play(id)`: arranca una cutscene concreta ('B','C','G','Z'...).
    /// Una secuencia a pantalla completa deja paso a la cutscene.
    /// </summary>
    private void StartCutscene(char id)
    {
        _sequence = null;
        if (id is 'Z' or 'H')
        {
            BeginFadeToBlack(id);
            return;
        }
        _cutscene = new CutscenePlayer(_gameDir, id)
        {            Log = message => Log($"cutscene {id}: {message}"),
            Music = PlayMusic,
            FadeOutMusic = FadeOutMusic,
            IsMusicFading = () => _music.IsFading,
            IsMusicPlaying = () => _music.IsPlaying,
            KillAllSound = () =>
            {
                _music.Stop();
                _speech.Reset();
                ((IPlayerAnimationHost)this).StopSfx();
            },
            NextCutscene = next => StartCutscene(next),
            NewGame = RestartGame,
        };
        _cutsceneClock = 0;
        _cursorVisible = false;   // cutscene.cpp: _cursor.showCursor(false)
        Log($"cutscene '{id}'");
    }

    /// <summary>
    /// Cutscene 'Z'/'H' (cutscene.cpp:56): fadeOut de la paleta visible y 64
    /// fadeStep de -4 por canal. 'Z' reinicia la partida; 'H' se queda negro.
    /// </summary>
    private void BeginFadeToBlack(char id)
    {
        _cutscene = null;
        _cursorVisible = false;
        _fadeColors = (_fullscreenPalette ?? _palette).ToArray();
        _fadeSteps = 0;
        _fadingToBlack = true;
        _fadeRestarts = id == 'Z';
        Log($"fundido a negro (cutscene '{id}')");
    }

    private bool _fadeRestarts;

    private void StepFadeToBlack()
    {
        if (_fadeColors is null)
        {
            _fadingToBlack = false;
            return;
        }
        for (int i = 0; i < _fadeColors.Length; i++)
        {
            Rgb c = _fadeColors[i];
            _fadeColors[i] = new Rgb(
                (byte)Math.Max(0, c.R - 4),
                (byte)Math.Max(0, c.G - 4),
                (byte)Math.Max(0, c.B - 4));
        }
        _fadeSteps++;
        if (_fadeSteps < 64)
        {
            return;
        }
        _fadingToBlack = false;
        _fadeColors = null;
        _music.Stop();
        if (_fadeRestarts)
        {
            // darkseed.cpp:119: restartGame() sale del bucle y el motor llama
            // a _cutscene.play('I'), que acaba en 'J' y luego newGame().
            StartCutscene('I');
        }
    }

    /// <summary>
    /// `DarkseedEngine::restartGame` + `newGame` (darkseed.cpp:119 y 2729): el
    /// bucle principal sale, se reinicia el estado y se lanza la intro ('I').
    /// </summary>
    private void RestartGame()
    {
        Log("reinicio de partida: nuevo juego");
        _speech.Reset();
        _cutscene = null;
        _sequence = null;
        _fullscreen = null;
        _fullscreenPalette = null;
        _fullscreenName = null;
        _console.Clear();
        _intro = false;
        _introRing = false;
        _introRadius = 0;
        _introRingText = 0;
        _introNewGame = false;
        _animation.Stop();

        GameState fresh = GameState.FromCatalog(_catalog);
        _state.Pointers.Clear();
        foreach (KeyValuePair<int, int> pair in fresh.Pointers)
        {
            _state.Pointers[pair.Key] = pair.Value;
        }
        _state.Seen.Clear();
        _state.Flags.Clear();
        _state.Story = false;
        _state.IntroStage = 1;
        _state.IntroPending = true;
        _state.Inventory.Clear();
        _state.ResetMovedObjects();
        _state.RunningCodes.Clear();
        _state.MoveObjectXY.Clear();
        // objects.cpp:71-73: estado inicial de `_objectVar` en `reset()`.
        _state.SetObjectVar(52, 1);
        _state.SetObjectVar(112, 0);
        _state.TimeInSeconds = 0x7E8E;
        _state.Day = 1;

        _inventoryBar.SetItems(_state.Inventory);
        _player = new Player(223, 190);
        LoadRoom(0);
        SaveState();
        // newGame(): changeToRoom(0) y despues doCircles().
        StartIntro();
    }

    /// <summary>
    /// Final de una cutscene (cutscene.cpp:102-118): las de cambio de dia
    /// restauran la paleta, redibujan el frame e imprimen el texto del dia.
    /// 'Z' es el fundido final (restartGame), que aqui solo detiene la musica.
    /// </summary>
    private void EndCutscene()
    {
        char id = _cutscene?.Id ?? '?';
        _cutscene = null;
        if (id is 'B' or 'C')
        {
            // cutscene.cpp:102-118: paleta, frame, doCircles y texto del dia.
            int text = _state.Day switch
            {
                2 => 12,
                3 => 14,
                _ => 0,
            };
            StartIris(text);
            LoadRoomMusic();
        }
        else if (id is 'D' or 'G')
        {
            // cutscene.cpp:119-124: paleta de la sala, frame, cursor y musica.
            // El frame de la sala sigue en _screen; solo se restaura la musica
            // y el cursor (la paleta de la sala nunca se toco).
            _cursorVisible = true;
            LoadRoomMusic();
        }
        else if (id == 'E')
        {
            // cutscene.cpp:82-85: _previousRoomNumber = 38 y changeToRoom(7).
            _previousRoomId = 38;
            ChangeToRoom(7, false);
            _cursorVisible = true;
        }
        else if (id == 'Z')
        {
            _music.Stop();
            Log("cutscene 'Z': reinicio de partida pendiente");
        }
        Log($"cutscene '{id}' terminada dia={_state.Day}");
    }

    void IPlayerAnimationHost.PrintText(int line)
    {
        Log($"animacion texto={line}");
        ShowMessage(_texts.GetString(line).TrimEnd());
    }

    void IPlayerAnimationHost.PrintLangText(string key)
    {
        ShowMessage(_lang.Get(key));
    }

    void IPlayerAnimationHost.PlaySound(int sfx) => PlaySfx(sfx);

    void IPlayerAnimationHost.PlayDeathMusic()
    {
        // animation.cpp: playMusic(MusicId::kDth) (dth.mid, en bucle).
        PlayMusic(MusicId.Dth, _roomId);
    }

    void IPlayerAnimationHost.StopSfx()
    {
        if (_hasCurrentSfx)
        {
            Raylib.StopSound(_currentSfx);
            _hasCurrentSfx = false;
            Log("sfx detenido");
        }
    }

    void IPlayerAnimationHost.WaitForSpeech()
    {
    }

    void IPlayerAnimationHost.WaitTicks(int ticks) => Log($"wait {ticks} ticks");

    void IPlayerAnimationHost.AddItem(int obj)
    {
        if (_state.Inventory.Contains(obj))
        {
            return;
        }
        _inventoryBar.AddItem(obj);
        _state.Inventory.Add(obj);
        // inventory.cpp:156-162: mismo sfx 6 que Inventory::addItem.
        PlaySfx(6);
        Log($"inventario +{obj} ({_catalog.GetName(obj)})");
    }

    void IPlayerAnimationHost.RemoveItem(int obj)
    {
        _inventoryBar.RemoveItem(obj);
        _state.Inventory.Remove(obj);
        Log($"inventario -{obj} ({_catalog.GetName(obj)})");
    }

    bool IPlayerAnimationHost.HasItem(int obj) => _state.Inventory.Contains(obj);

    void IPlayerAnimationHost.ThrowMikeInJail()
    {
        // throwmikeinjail (darkseed.cpp:2104).
        ShowMessage(_texts.GetString(912).TrimEnd());
        if (_roomId == 15)
        {
            // darkseed.cpp:2106-2108: playSound(0, 6, -1); en el CD el 6 es
            // PICKUPIT.SFX (1009 B), el mismo id que usa Sound::playSfx.
            PlaySfx(6);
            Log("sfx 6 (detencion)");
        }
        _player.SetPosition(250, 200);
        _player.SetWalkTargetHere();
        _player.SetDirection(2);
        _player.UpdateSprite();
        LoadRoom(30);
        _player.Room = 30;
        _state.SetMoveObjectRoom(28, 255);
        _inventoryBar.RemoveItem(28);
        _state.Inventory.Remove(28);
        _state.SetObjectVar(1, 500);
        _state.SetObjectVar(88, 0);
        _state.SetObjectRunningCode(72, 0);
        SaveState();
        Log("detenido Mike: jugador a la carcel (sala 30)");
    }

    void IPlayerAnimationHost.GetPackageObject(int day)
    {
        // getPackageObj (darkseed.cpp:2280).
        ShowMessage(_texts.GetString(424).TrimEnd());
        switch (day)
        {
            case 1:
                Log("cutscene del paquete 'D'");
                StartCutscene('D');
                break;
            case 2:
                ((IPlayerAnimationHost)this).AddItem(15);
                ShowFullscreen("shard.pic");
                break;
            case 3:
                ((IPlayerAnimationHost)this).AddItem(20);
                ShowFullscreen("handle.pic");
                break;
        }
    }

    void IPlayerAnimationHost.StuffPlayer()
    {
        // stuffPlayer (animation.cpp:1147): lab.pic + labparts.nsp y cutscene Z.
        StartSequence(FullscreenSequence.Kind.StuffPlayer);
    }

    void IPlayerAnimationHost.RestorePalette()
    {
        try
        {
            _palette = Palette.LoadFile(
                Path.Combine(_gameDir, "PICTURE",
                    $"ROOM{RoomDefinition.FileRoomNumber(_roomId)}.PAL"));
            _basePalette = _palette;
            Log("paleta restaurada");
        }
        catch (IOException)
        {
        }
    }

    void IPlayerAnimationHost.WonGame() =>
        StartSequence(FullscreenSequence.Kind.WonGame);

    void IPlayerAnimationHost.LibAnim(bool pickingUpReservedBook) =>
        StartSequence(FullscreenSequence.Kind.LibAnim, pickingUpReservedBook);

    void IPlayerAnimationHost.LoadRoom61AWalkableLocations()
    {
        // animation.cpp:425: al empujar el baul hasta objectVar[22] == 3 se
        // sustituye el mapa en el acto, sin recargar la sala. LoadRoom aplica
        // la misma sustitucion al entrar de nuevo en la sala 61.
        string alternate = Path.Combine(
            _gameDir, "ROOM", "ROOM61A.ROM");
        if (File.Exists(alternate))
        {
            _room.LoadWalkableMap(alternate);
            Log($"room61a mapa cargado en caliente sala={_roomId}");
        }
        else
        {
            Log($"room61a ausente sala={_roomId}");
        }
    }

    void IPlayerAnimationHost.SetPlayerTowardsBedroom() =>
        SetPlayerTowardsBedroom();

    void IPlayerAnimationHost.Log(string message) => Log(message);

    ObjectAnimation? IPlayerAnimationHost.LocationAnimation => _locationAnim;
    int[] IPlayerAnimationHost.LocationFrame => _locObjFrame;
    int[] IPlayerAnimationHost.LocationFrameTimer => _locObjFrameTimer;

    // ------------------------------------------------------------------
    // IFullscreenSequenceHost: puente de las secuencias de animation.cpp
    // ------------------------------------------------------------------

    bool IFullscreenSequenceHost.IsPlayingSpeech => _speech.IsPlaying;
    bool IFullscreenSequenceHost.IsPlayingMusic => _music.IsPlaying;
    bool IFullscreenSequenceHost.ShouldQuit => Raylib.WindowShouldClose();

    void IFullscreenSequenceHost.PlaySpeech(int textIndex) => _speech.Play(textIndex);
    void IFullscreenSequenceHost.ResetSpeech(int textIndex) => _speech.ResetOne(textIndex);

    void IFullscreenSequenceHost.LoadAnimation(string nsp) => _animation.Load(nsp);
    void IFullscreenSequenceHost.ResetAnimationSlot(int slot) => _animation.ResetSlot(slot);
    void IFullscreenSequenceHost.AdvanceAnimationFrame(int slot) =>
        _animation.AdvanceAnimationFrame(slot);
    bool IFullscreenSequenceHost.ObjRestarted => _animation.ObjRestarted;
    int IFullscreenSequenceHost.AnimationFrameNo(int slot) =>
        _animation.CurrentFrameNo(slot);

    Sprite? IFullscreenSequenceHost.AnimationSprite(int index)
    {
        SpriteSet? set = _animation.Set?.Set;
        return set is not null && index >= 0 && index < set.Sprites.Length
            ? set.Sprites[index]
            : null;
    }

    void IFullscreenSequenceHost.PlayMusic(MusicId id, bool loop)
    {
        string? path = MusicCatalog.PathFor(_gameDir, id);
        if (path is null)
        {
            Log($"secuencia: falta {MusicCatalog.CdName(id)} en SOUND/");
            return;
        }
        _music.Play(path, loop);
        // No es la musica de la sala: al acabar, loadRoomMusic la restaura.
        _musicRoomId = -1;
    }

    void IFullscreenSequenceHost.PlaySound(int sfxId) => PlaySfx(sfxId);
    void IFullscreenSequenceHost.StopMusic() => _music.Stop();
    void IFullscreenSequenceHost.ShowCursor(bool visible) => _cursorVisible = visible;
    void IFullscreenSequenceHost.PlayCutscene(char id) => StartCutscene(id);

    void IFullscreenSequenceHost.LibAnimFinished(bool pickingUpReservedBook)
    {
        if (!pickingUpReservedBook)
        {
            return;
        }
        // animation.cpp:1332-1336.
        _state.SetObjectVar(49, 1);
        _state.SetObjectVar(62, 0);
        StartCutscene('G');
    }

    void IFullscreenSequenceHost.Log(string message) => Log(message);

    /// <summary>Room::isOutside(): salas exteriores del original.</summary>
    private static bool IsOutsideRoom(int room) =>
        room == 61 ||
        room is >= 10 and <= 14 ||
        room is >= 24 and <= 27 ||
        room is >= 63 and <= 65 ||
        room is 31 or 32 or 36;

    /// <summary>
    /// Con `--play`, deja pasar <paramref name="seconds"/> y devuelve true una
    /// sola vez (paginas de texto, pantalla completa del plano).
    /// </summary>
    private bool PlayAutoAdvance(double seconds)
    {
        if (!_playScript)
        {
            return false;
        }
        if (_playWaitUntil < 0)
        {
            _playWaitUntil = _clock.Elapsed.TotalSeconds + seconds;
            return false;
        }
        if (_clock.Elapsed.TotalSeconds < _playWaitUntil)
        {
            return false;
        }
        _playWaitUntil = -1;
        return true;
    }

    private void UpdatePlayScript()
    {
        if (!_playScript || _playSteps.Count == 0)
        {
            _playWaitUntil = -1;
            return;
        }
        if (!PlayIdle())
        {
            _playWaitUntil = -1;
            return;
        }
        if (_playWaitUntil < 0)
        {
            _playWaitUntil = _clock.Elapsed.TotalSeconds + 0.45;
            return;
        }
        if (_clock.Elapsed.TotalSeconds < _playWaitUntil)
        {
            return;
        }
        (int mode, int x, int y) = _playSteps[0];
        _playSteps.RemoveAt(0);
        _playWaitUntil = -1;
        _playIndex++;
        Log($"play paso {_playIndex} modo=" +
            $"{(mode < 0 ? "actual" : CursorModes.Name((ActionMode)mode))} " +
            $"({x},{y}) sala={_roomId}");
        if (mode == 0)
        {
            _actionMode = ActionMode.Pointer;
            _cursorShape = CursorShape.Pointer;
            LeftClick(x, y);
        }
        else if (mode > 0)
        {
            _actionMode = (ActionMode)mode;
            _cursorShape = CursorModes.BaseShape(_actionMode);
            ActionClick(x, y);
        }
        else
        {
            // -1: no tocar el modo (p. ej. justo despues de elegir un objeto
            // del inventario, que ya puso el modo de uso).
            LeftClick(x, y);
        }
    }

    /// <summary>
    /// Sala en reposo: sin paseo, accion pendiente, animacion, giro, puerta,
    /// texto paginado, cutscene, menu ni intro. Es la condicion para lanzar el
    /// siguiente paso de `--play`.
    /// </summary>
    private bool PlayIdle() =>
        _path.Count == 0 && _pendingActionObject < 0 && !_animation.IsPlaying &&
        !_arrivalPending && !_doorCheckPending && !_player.Turning &&
        !_textPageWaiting && _cutscene is null && _sequence is null &&
        !_intro && _menuMode == MenuMode.None;

    private void LoadPlayScript(string path)
    {
        foreach (string raw in File.ReadLines(path))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }
            string[] parts = line.Split([' ', '\t'],
                StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3 ||
                !int.TryParse(parts[0], out int mode) ||
                !int.TryParse(parts[1], out int x) ||
                !int.TryParse(parts[2], out int y))
            {
                Log($"play linea ignorada: {line}");
                continue;
            }
            _playSteps.Add((mode, x, y));
        }
        _playScript = _playSteps.Count > 0;
        Log($"play guion={path} pasos={_playSteps.Count}");
    }

    private void SaveState()
    {
        try
        {
            CaptureRuntimeState();
            _state.Save(Path.Combine(ProjectPaths.Temp(_gameDir), "state.dat"));
        }
        catch (Exception error) when (
            error is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write("guardado de state.dat", error);
        }
    }

    private void Log(string line)
    {
        string stamp = $"{DateTime.Now:HH:mm:ss.fff} {line}";
        lock (_historyLock)
        {
            _history.Enqueue(stamp);
            while (_history.Count > HistoryLimit)
            {
                _history.Dequeue();
            }
        }
        try
        {
            File.AppendAllText(
                Path.Combine(ProjectPaths.Temp(AppContext.BaseDirectory), "ray.log"),
                stamp + Environment.NewLine);
        }
        catch (IOException)
        {
        }
    }

    /// <summary>
    /// Foto del estado para `LogError.txt` (y para cualquier error anotado):
    /// sala y PIC, mundo, jugador, animación, modo y cursor, día/hora,
    /// inventario, menú/consola y los últimos 40 eventos de `ray.log`. Se
    /// instala en el constructor (`ErrorLog.Context`) y nunca debe lanzar.
    /// </summary>
    private string DescribeContext()
    {
        var text = new StringBuilder();
        string picture = _room?.PictureName ?? "(sala sin cargar)";
        text.AppendLine($"  sala: {_roomId} ({picture}) " +
                        $"mundo={(_gigerWorld ? "giger" : "humano")} " +
                        $"previa={_previousRoomId} area={_currentArea}");
        text.AppendLine($"  jugador: ({_player.X},{_player.Y}) " +
                        $"dir={_player.Facing} sprite={_player.SpriteIndex} " +
                        $"objetivo=({_player.TargetX},{_player.TargetY}) " +
                        $"camino={_path.Count} giro={_player.Turning} " +
                        $"llegada={_arrivalPending} puerta={_doorCheckPending}");
        text.AppendLine($"  animacion: tipo={_animation?.Type} " +
                        $"frame={_animation?.FrameIdx} " +
                        $"jugando={_animation?.IsPlaying}");
        Vector2 mouse = Raylib.IsWindowReady()
            ? MouseGame()
            : new Vector2(-1, -1);
        text.AppendLine($"  modo: {CursorModes.Name(_actionMode)} " +
                        $"({(int)_actionMode}) cursor={_cursorShape} " +
                        $"({(int)_cursorShape}) visible={_cursorVisible} " +
                        $"raton=({mouse.X:0},{mouse.Y:0})");
        text.AppendLine($"  accion pendiente: objeto={_pendingActionObject} " +
                        $"modo={CursorModes.Name(_pendingActionMode)} " +
                        $"punto=({_pendingActionPoint.X},{_pendingActionPoint.Y}) " +
                        $"cursor=({_pendingActionCursor.X},{_pendingActionCursor.Y})");
        text.AppendLine($"  dia: {_state?.Day} " +
                        $"hora: {DescribeTime(_state?.TimeInSeconds ?? 0)} " +
                        $"inventario=[{(_state is null ? "?" : string.Join(",", _state.Inventory))}] " +
                        $"sonido={_soundsOn} menu={_menuMode} " +
                        $"intro={_intro} texto={_textPageWaiting}");
        text.AppendLine($"  consola: \"{_console.DebugText()}\"");
        if (_state is not null)
        {
            text.AppendLine($"  vars: o22={_state.ObjectVar(22)} " +
                            $"o34={_state.ObjectVar(34)} o80={_state.ObjectVar(80)} " +
                            $"o86={_state.ObjectVar(86)} o141={_state.ObjectVar(141)} " +
                            $"flags=[{string.Join(",", _state.Flags.Select(p => $"{p.Key}={p.Value}"))}] " +
                            $"movidos={_state.MovedObjects.Count}");
        }
        text.AppendLine("  ultimos eventos:");
        lock (_historyLock)
        {
            foreach (string entry in _history)
            {
                text.AppendLine("    " + entry);
            }
        }
        return text.ToString().TrimEnd();
    }

    /// <summary>Hora del reloj del juego en formato HH:MM:SS (0x7E8E = 9:01).</summary>
    private static string DescribeTime(int seconds)
    {
        int clamped = Math.Max(0, seconds);
        return $"{clamped / 3600:00}:{clamped / 60 % 60:00}:{clamped % 60:00}";
    }
}
