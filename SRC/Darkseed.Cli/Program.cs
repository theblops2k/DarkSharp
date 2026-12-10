using Darkseed.Core;

if (args.Length == 0)
{
    Console.Error.WriteLine("""
        uso:
          darkseed info   <gameDir>
          darkseed render <gameDir> <room> <out.ppm> [--text "linea"] [--frame X.PIC]
          darkseed renderall <gameDir> <outDir> [--frame X.PIC]
          darkseed text   <gameDir> <out.ppm>
          darkseed walk   <gameDir> <room> <x> <y> <tx> <ty> <out.ppm> [ticks] [--direct] [--stop N]
          darkseed probe  <gameDir> <room> <x> <y>
          darkseed hotspots <gameDir> <room> [--overlay out.ppm] [--state file|o86=1,o80=2]
                           [--at x y] [--mode n] [--cursor n] [--explain]
          darkseed anim   <gameDir> <nsp> <record> <x> <y> <out.ppm> [--room N] [--ticks N] [--path N]
          darkseed obt    <gameDir> <nsp> [--slot N]
          darkseed assets <gameDir> [--only NSP]
          darkseed sprites <gameDir> <nsp> [--limit N]
          darkseed intro  <gameDir> <out.ppm> [--state file] [--stage N]
          darkseed scene  <gameDir> <room> <out.ppm> [--px x --py y] [--ticks N] [--all] [--nsp name] [--draw] [--state f] [--from room] [--anim] [--time s]
          darkseed objects <gameDir> [--id N] [--search texto] [--room N]
          darkseed state   <gameDir> <stateFile> [--init] [--show]
          darkseed clock   <gameDir> [--room N] [--day N] [--time S] [--ticks N] [--o6 N] [--o29 N] [--state f] [--save f]
          darkseed sav     <gameDir> <file.sav> [--show] [--write out.sav] [--verify]
          darkseed rules   <gameDir> [room]
          darkseed doors   <from> <to> [--state file|o52=1] [--time S]
          darkseed walktarget <id> [--from n] [--state file|o22=2] [--cursor x,y] [--area-x n] [--mode n]
          darkseed findgame [startDir]
          darkseed interact <gameDir> <room> <id> [--render out.ppm]
          darkseed interact <gameDir> <room> --at <x> <y> [--render out.ppm]
          darkseed travel <gameDir> <fromRoom> <toRoom> <out.ppm> [startX startY]
          darkseed tour   <gameDir> <fromRoom> <toRoom> <out.ppm>
          darkseed stats  <gameDir>
          darkseed texts  <gameDir> [index] [--search palabra] [--limit N]
          darkseed console <gameDir> [out.ppm] [indices] [--say "texto sintetico"]
          darkseed usecode <gameDir> <room> <obj> [hand|look|use:MODO|over:MODO] [--raw]
          darkseed img    <gameDir> <artName> <out.ppm> [--pal name] [--mode N]
          darkseed anm    <gameDir> <artName> <outDir> [--delta N] [--pal name]
          darkseed sfx    <gameDir> <id|nombre> [out.wav]
          darkseed cutscene <gameDir> B|C <outDir> [--frames N]
        gameDir = Original\cd\DARKSEED
        """);
    return 1;
}

try
{
    return args[0].ToLowerInvariant() switch
    {
        "info" => Info(args),
        "render" => Render(args),
        "renderall" => RenderAll(args),
        "text" => Text(args),
        "walk" => Walk(args),
        "probe" => Probe(args),
        "hotspots" => Hotspots(args),
        "interact" => Interact(args),
        "objects" => Objects(args),
        "scene" => Scene(args),
        "intro" => Intro(args),
        "sprites" => Sprites(args),
        "assets" => Assets(args),
        "anim" => Anim(args),
        "obt" => Obt(args),
        "state" => State(args),
        "clock" => Clock(args),
        "sav" => Sav(args),
        "rules" => Rules(args),
        "doors" => Doors(args),
        "walktarget" => WalkTarget(args),
        "findgame" => FindGame(args),
        "travel" => Travel(args),
        "tour" => Tour(args),
        "stats" => Stats(args),
        "texts" => Texts(args),
        "console" => ConsoleText(args),
        "usecode" => UsecodeCmd(args),
        "img" => ImgCmd(args),
        "anm" => AnmCmd(args),
        "sfx" => SfxCmd(args),
        "cutscene" => CutsceneCmd(args),
        _ => Fail($"comando desconocido: {args[0]}"),
    };
}
catch (Exception ex)
{
    Console.Error.WriteLine($"error: {ex.Message}");
    if (Environment.GetEnvironmentVariable("DARKSEED_DEBUG") is not null)
    {
        Console.Error.WriteLine(ex.StackTrace);
    }
    return 1;
}

static string Arg(string[] args, int index)
{
    if (index >= args.Length)
    {
        throw new ArgumentException($"falta el argumento {index}");
    }
    return args[index];
}

static string RoomPath(string gameDir, int room) =>
    Path.Combine(gameDir, "ROOM",
        $"ROOM{RoomDefinition.FileRoomNumber(room)}.ROM");

static string PicturePath(string gameDir, string name) =>
    Path.Combine(gameDir, "PICTURE", name);

static Palette RoomPalette(string gameDir, int room)
{
    // FUN_1e10_1eb3/FUN_1e10_0b01: paleta de la base de fichero; si falta
    // el .PAL el EXE conserva la anterior (aqui, sin sesion, negro).
    string path = PicturePath(gameDir,
        $"ROOM{RoomDefinition.FileRoomNumber(room)}.PAL");
    return File.Exists(path)
        ? Palette.LoadFile(path)
        : Palette.FromColors(new Rgb[Palette.ColorCount]);
}

static Picture LoadFrame(string gameDir, string? name, int room = -1)
{
    name ??= room >= 0 ? WorldAssets.FramePic(room) : "CFRAME.PIC";
    string path = PicturePath(gameDir, name);
    if (!File.Exists(path))
    {
        throw new FileNotFoundException($"no existe el marco {path}");
    }
    return Picture.Load(path);
}

static List<(int X, int Y)> FindPath(
    int roomNumber, RoomDefinition room, int fromX, int fromY, int toX, int toY,
    out string kind)
{
    var path = room.BuildWalkPath(roomNumber, fromX, fromY, toX, toY);
    if (path.Count > 0)
    {
        kind = "connector";
        return path;
    }
    kind = "none";
    return path;
}

static string TypeName(ushort type) => type switch
{
    0 => "hotspot",
    1 => "walk",
    2 => "type2",
    3 => "type3",
    4 => "door",
    1000 => "empty",
    0xFF => "consumed",
    _ => "other",
};

static int Rules(string[] args)
{
    string gameDir = Arg(args, 1);
    int? room = args.Length > 2 && int.TryParse(args[2], out int parsed)
        ? parsed : null;
    var script = RoomScript.LoadDefault();
    var state = new GameState();

    foreach (RoomRule rule in script.Rules)
    {
        if (room is int wanted && rule.Room != -1 && rule.Room != wanted)
        {
            continue;
        }
        string condition = rule.Flag is null
            ? "-"
            : $"{rule.Flag} {rule.Op} {rule.Value?.ToString() ?? "-"}";
        Console.WriteLine($"sala={rule.Room,3} area={rule.AreaId,3} " +
                          $"cond={condition,-14} {rule.Action,-8} " +
                          $"{rule.Data,-18} {rule.Note}");
    }
    return 0;
}

/// <summary>
/// Evalua el grafo de puertas (FUN_1e10_74b9) para una transicion: lista las
/// reglas de esa pareja con su resultado y el desenlace final. Sirve para
/// auditar las guardas con texto de ROOM11/ROOM12: `doors 11 15 --time 70000
/// --state o52=1` debe dar los textos 936 y 437.
/// </summary>
static int Doors(string[] args)
{
    int from = int.Parse(Arg(args, 1));
    int to = int.Parse(Arg(args, 2));
    string? stateArg = null;
    int? time = null;
    for (int i = 3; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--state" when i + 1 < args.Length:
                stateArg = args[++i];
                break;
            case "--time" when i + 1 < args.Length:
                time = int.Parse(args[++i]);
                break;
        }
    }
    GameState state = LoadProbeState(stateArg);
    if (time is int seconds)
    {
        state.TimeInSeconds = seconds;
    }
    var runtime = new RuleRuntime(0, 0, ActionMode.Pointer);
    DoorRules table = DoorRules.LoadDefault();
    Console.WriteLine($"puerta {from}->{to} hora={state.TimeInSeconds} " +
                      $"o52={state.Flags.GetValueOrDefault("o52")}");
    foreach (DoorRule rule in table.Rules)
    {
        if ((rule.From != -1 && rule.From != from) ||
            (rule.To != -1 && rule.To != to))
        {
            continue;
        }
        bool holds = StateCondition.Holds(rule.Flag, rule.Op, rule.Value,
                                          state, runtime);
        Console.WriteLine($"  {(holds ? "SI" : "no"),2} {rule.Action,-5} " +
                          $"{rule.Flag ?? "-"} {rule.Op ?? "-"} " +
                          $"{rule.Value?.ToString() ?? "-"} " +
                          $"{rule.Data ?? "-"} {rule.Note}");
    }
    DoorOutcome? outcome = table.Check(from, to, state, runtime);
    if (outcome is null)
    {
        Console.WriteLine("resultado: libre (cambia de sala)");
    }
    else if (outcome.Blocked)
    {
        Console.WriteLine("resultado: bloqueada textos=" +
                          string.Join(",", outcome.Texts));
    }
    else if (outcome.Loads.Count > 0)
    {
        (string nsp, int type, int slot) = outcome.Loads[0];
        Console.WriteLine($"resultado: carga {nsp} tipo={type} hueco={slot}");
    }
    else
    {
        Console.WriteLine("resultado: accion sin carga");
    }
    return 0;
}

/// <summary>
/// Sonda del destino de caminata de FUN_1e10_74b9: tabla estatica + casos
/// especiales de 74b9:7637-7a9b (raton 77F6/77F8, modo 7DA2, o22/o23 por
/// direccion DS 7DF0/7DF2). Devuelve el punto y la direccion que usa
/// <see cref="Game.ActionClick"/>.
/// </summary>
static int FindGame(string[] args)
{
    string start = args.Length > 1 ? args[1] : AppContext.BaseDirectory;
    string? gameDir = ProjectPaths.FindGameDir(start);
    if (gameDir is null)
    {
        return Fail($"no se encontro ninguna carpeta ROOM en {Path.GetFullPath(start)}");
    }
    Console.WriteLine($"gameDir={gameDir}");
    Console.WriteLine($"ROOM={Path.Combine(gameDir, "ROOM")}");
    Console.WriteLine($"TOS.EXE={(File.Exists(ProjectPaths.Executable(gameDir)) ? "si" : "NO")}");
    return 0;
}

static int WalkTarget(string[] args)
{
    if (args.Length < 2 || !int.TryParse(args[1], out int id))
    {
        return Fail("uso: darkseed walktarget <id> [--from n] " +
                    "[--state file|o22=2] [--cursor x,y] [--area-x n] [--mode n]");
    }
    int from = 0;
    int cursorX = 320;
    int cursorY = 190;
    int? areaX = null;
    var mode = ActionMode.Pointer;
    string? stateArgument = null;
    for (int i = 2; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--from" when i + 1 < args.Length:
                from = int.Parse(args[++i]);
                break;
            case "--state" when i + 1 < args.Length:
                stateArgument = args[++i];
                break;
            case "--cursor" when i + 1 < args.Length:
                string[] xy = args[++i].Split(',');
                cursorX = int.Parse(xy[0]);
                cursorY = int.Parse(xy[1]);
                break;
            case "--area-x" when i + 1 < args.Length:
                areaX = int.Parse(args[++i]);
                break;
            case "--mode" when i + 1 < args.Length:
                mode = (ActionMode)int.Parse(args[++i]);
                break;
            default:
                return Fail($"opcion desconocida: {args[i]}");
        }
    }

    GameState state = LoadProbeState(stateArgument);
    var table = WalkTargets.LoadDefault();
    var runtime = new RuleRuntime(cursorX, cursorY, mode);
    // 74b9:637-657: las filas `ax+30` (objetos 104..108) usan la X del
    // rectangulo del objeto, no la del cursor. Sin `--area-x` se conserva el
    // comportamiento historico de la sonda (cursor como area).
    int effectiveAreaX = areaX ?? cursorX;
    Console.WriteLine(
        $"id={id} from={from} o22={state.ObjectVar(22)} o23={state.ObjectVar(23)} " +
        $"cursor=({cursorX},{cursorY}) areaX={effectiveAreaX} modo={(int)mode}");
    if (table.Find(id, from, state, effectiveAreaX, runtime) is (int wx, int wy, int face))
    {
        Console.WriteLine($"-> destino=({wx},{wy}) dir={face}");
    }
    else
    {
        Console.WriteLine("-> sin entrada (dir 4: camina al cursor)");
    }
    return 0;
}

static int State(string[] args)
{
    string gameDir = Arg(args, 1);
    string path = Arg(args, 2);
    bool init = args.Contains("--init");
    bool show = args.Contains("--show") || init;
    string exe = ProjectPaths.Executable(gameDir);

    if (init)
    {
        var catalog = ObjectCatalog.Load(exe);
        var fresh = GameState.FromCatalog(catalog);
        fresh.Save(path);
        Console.WriteLine($"estado inicializado: {fresh.Pointers.Count} objetos, " +
                          $"fichero={path}");
        show = true;
    }

    for (int i = 3; i < args.Length; i++)
    {
        if (args[i] == "--set" && i + 1 < args.Length)
        {
            string[] parts = args[++i].Split('=');
            if (parts.Length == 2)
            {
                var edited = GameState.Load(path);
                edited.Flags[GameState.CanonicalFlagName(parts[0])] = int.Parse(parts[1]);
                edited.Save(path);
                Console.WriteLine($"flag {parts[0]}={parts[1]}");
            }
        }
    }

    if (!show)
    {
        return 0;
    }

    var state = GameState.Load(path);
    var names = ObjectCatalog.Load(exe);
    foreach (int id in state.Pointers.Keys.Order())
    {
        Console.WriteLine($"id={id,3} linea={state.Pointers[id],4} " +
                          $"visto={state.Seen.Contains(state.Pointers[id]),-5} " +
                          $"{names.GetName(id)}");
    }
    Console.WriteLine($"objetos={state.Pointers.Count} vistos={state.Seen.Count}");
    return 0;
}

static int Sav(string[] args)
{
    string gameDir = Arg(args, 1);
    string path = Arg(args, 2);
    string? write = null;
    bool show = args.Contains("--show");
    bool verify = args.Contains("--verify");
    for (int i = 3; i < args.Length; i++)
    {
        if (args[i] == "--write" && i + 1 < args.Length)
        {
            write = args[++i];
        }
    }

    var state = GameState.LoadSav(path);
    int spoken = state.DidSpeech.Count(value => value != 0);
    int minutes = state.TimeInSeconds / 60;
    int seconds = state.TimeInSeconds % 60;
    Console.WriteLine($"SAV {path} bytes={new FileInfo(path).Length}");
    Console.WriteLine($"  sala={state.Room} anterior={state.PreviousRoom} " +
                      $"pos=({state.PlayerX},{state.PlayerY}) " +
                      $"direccion={state.PlayerFacing} area={state.CurrentArea}");
    Console.WriteLine($"  dia={state.Day} hora={minutes / 60:00}:{minutes % 60:00}:{seconds:00} " +
                      $"intro={state.IntroStage} pendiente={state.IntroPending} " +
                      $"mute={state.SoundMuted} nombre={state.SaveName}");
    Console.WriteLine($"  inventario=[{string.Join(",", state.Inventory)}] " +
                      $"objetos={state.MovedObjects.Count} " +
                      $"codigos={state.RunningCodes.Count} " +
                      $"posObjetos={state.MoveObjectXY.Count}");
    Console.WriteLine($"  objectVar={state.Flags.Count(flag => flag.Key.StartsWith('o'))} " +
                      $"flagsPort={state.Flags.Count(flag => !flag.Key.StartsWith('o'))} " +
                      $"pointers={state.Pointers.Count} vistos={state.Seen.Count} " +
                      $"didSpeech={spoken}/{GameState.SpeechCount}");

    if (show)
    {
        var catalog = ObjectCatalog.Load(ProjectPaths.Executable(gameDir));
        foreach (int id in state.MovedObjects.Keys.Order())
        {
            Console.WriteLine($"  objeto {id,3} sala={state.MovedObjects[id],4} " +
                              $"{catalog.GetName(id)}");
        }
    }

    if (write is null)
    {
        return 0;
    }

    string full = Path.GetFullPath(write);
    string? directory = Path.GetDirectoryName(full);
    if (!string.IsNullOrEmpty(directory))
    {
        Directory.CreateDirectory(directory);
    }
    state.SaveSav(full, state.SaveName);
    Console.WriteLine($"escrito {full} bytes={new FileInfo(full).Length} " +
                      $"extension={new FileInfo(full).Length - 2794 - state.Inventory.Count}");

    if (!verify)
    {
        return 0;
    }

    byte[] original = File.ReadAllBytes(path);
    byte[] roundtrip = File.ReadAllBytes(full);
    int prefix = 2794 + state.Inventory.Count;
    bool equal = original.Length >= prefix && roundtrip.Length >= prefix &&
                 original.AsSpan(0, prefix).SequenceEqual(roundtrip.AsSpan(0, prefix));
    Console.WriteLine($"verificacion base nativa {prefix} bytes: " +
                      (equal ? "OK" : "DIFERENTE"));
    if (!equal)
    {
        int limit = Math.Min(Math.Min(original.Length, roundtrip.Length), prefix);
        for (int i = 0; i < limit; i++)
        {
            if (original[i] != roundtrip[i])
            {
                Console.WriteLine($"  primer byte distinto: {i} " +
                                  $"original=0x{original[i]:x2} " +
                                  $"roundtrip=0x{roundtrip[i]:x2}");
                break;
            }
        }
        return 1;
    }
    return 0;
}

static int Anim(string[] args)
{
    string gameDir = Arg(args, 1);
    string nsp = Arg(args, 2);
    int record = int.Parse(Arg(args, 3));
    int x = int.Parse(Arg(args, 4));
    int y = int.Parse(Arg(args, 5));
    string output = Arg(args, 6);
    int roomId = 0;
    int ticks = 0;
    int pathTicks = -1;
    for (int i = 7; i < args.Length; i++)
    {
        if (args[i] == "--room" && i + 1 < args.Length)
        {
            roomId = int.Parse(args[++i]);
        }
        else if (args[i] == "--ticks" && i + 1 < args.Length)
        {
            ticks = int.Parse(args[++i]);
        }
        else if (args[i] == "--path" && i + 1 < args.Length)
        {
            pathTicks = int.Parse(args[++i]);
        }
    }

    var room = RoomDefinition.LoadFile(RoomPath(gameDir, roomId));
    var frame = LoadFrame(gameDir, null, roomId);
    var picture = Picture.Load(PicturePath(gameDir, room.PictureName));
    var animation = ObjectAnimation.Load(
        Path.Combine(gameDir, "ROOM"), nsp);

    int spriteIndex = animation.FrameAt(record, ticks);
    if (pathTicks >= 0)
    {
        string exePath = ProjectPaths.Executable(gameDir);
        (int scaleX, int scaleY) = File.Exists(exePath)
            ? ObjectCatalog.Load(exePath).GetRoomScale(roomId)
            : (1000, 1000);
        var motion = new ObjectMotion(animation, record, x, y, scaleX, scaleY);
        for (int t = 0; t < pathTicks; t++)
        {
            motion.Tick();
        }
        spriteIndex = motion.Frame;
        x = motion.X;
        y = motion.Y;
        Console.WriteLine($"path tras {pathTicks} ticks: pos=({x},{y}) " +
                          $"frame={spriteIndex} index={motion.Index} " +
                          $"counter={motion.Counter} escala={scaleX} " +
                          $"fin={motion.Finished}");
    }
    if (spriteIndex < 0 || spriteIndex >= animation.Set.Sprites.Length)
    {
        return Fail($"frame {spriteIndex} fuera de rango en {nsp}");
    }
    Sprite sprite = animation.Set.Sprites[spriteIndex];

    var screen = new Screen();
    screen.ComposeRoom(frame, picture);
    var queue = new DrawQueue();
    queue.Add(y, sprite, x - sprite.Width / 2, y - sprite.Height);
    queue.Flush(screen);
    screen.SaveImage(output, RoomPalette(gameDir, roomId));

    List<ObjectPath> points = animation.GetRecord(record);
    Console.WriteLine($"{animation.Name} registro={record} puntos=" +
                      string.Join(",", points.Select(p =>
                          $"{p.Frame}/{p.Speed}@({p.X},{p.Y})")) +
                      $" -> frame={spriteIndex} ({sprite.Width}x{sprite.Height})");
    Console.WriteLine($"wrote {output} fnv={screen.Checksum():x16}");
    return 0;
}

static int Assets(string[] args)
{
    string gameDir = Arg(args, 1);
    string? only = null;
    for (int i = 2; i < args.Length; i++)
    {
        if (args[i] == "--only" && i + 1 < args.Length)
        {
            only = args[++i];
        }
    }

    string roomDir = Path.Combine(gameDir, "ROOM");
    int total = 0, withSprites = 0;
    foreach (string path in Directory.GetFiles(roomDir, "*.NSP").Order())
    {
        string name = Path.GetFileNameWithoutExtension(path);
        if (only is not null && !name.Contains(only, StringComparison.OrdinalIgnoreCase))
        {
            continue;
        }
        total++;
        var set = SpriteSet.LoadFile(path);
        int real = set.Sprites.Count(sprite => sprite.Width > 1 && sprite.Height > 1);
        if (real > 0)
        {
            withSprites++;
        }
        int slots = 0;
        List<ObjectPath> points = [];
        string obtPath = Path.Combine(roomDir, name + ".OBT");
        if (File.Exists(obtPath))
        {
            byte[] data = File.ReadAllBytes(obtPath);
            for (int r = 0; r * ObjectAnimation.RecordSize < data.Length; r++)
            {
                int offset = r * ObjectAnimation.RecordSize;
                int count = Math.Min((int)data[offset], ObjectAnimation.MaxEntries);
                int used = 0;
                for (int i = 0; i < count; i++)
                {
                    int entry = offset + 1 + i * ObjectAnimation.EntrySize;
                    if (entry + ObjectAnimation.EntrySize > data.Length)
                    {
                        break;
                    }
                    if (data[entry + 6] != 0 || data[entry + 7] != 5)
                    {
                        used++;
                    }
                }
                if (used > 0)
                {
                    slots++;
                }
            }
        }
        Console.WriteLine($"{name,-14} sprites={real,3} obt_slots={slots}");
    }
    Console.WriteLine($"nsp={total} con_sprites={withSprites}");
    return 0;
}

static int Sprites(string[] args)
{
    string gameDir = Arg(args, 1);
    string nsp = Arg(args, 2);
    int limit = args.Length > 3 && int.TryParse(args[3], out int parsed)
        ? parsed : 96;
    var set = SpriteSet.LoadFile(Path.Combine(gameDir, "ROOM", nsp));
    for (int i = 0; i < Math.Min(limit, set.Sprites.Length); i++)
    {
        Sprite sprite = set.Sprites[i];
        Console.WriteLine($"{i,3} {sprite.Width,4}x{sprite.Height,4}");
    }
    return 0;
}

static int Intro(string[] args)
{
    string gameDir = Arg(args, 1);
    string output = Arg(args, 2);
    string? stateFile = null;
    int? stage = null;
    int ticks = 0;
    for (int i = 3; i < args.Length; i++)
    {
        if (args[i] == "--state" && i + 1 < args.Length)
        {
            stateFile = args[++i];
        }
        else if (args[i] == "--stage" && i + 1 < args.Length)
        {
            stage = int.Parse(args[++i]);
        }
        else if (args[i] == "--ticks" && i + 1 < args.Length)
        {
            ticks = int.Parse(args[++i]);
        }
    }

    var state = stateFile is not null && File.Exists(stateFile)
        ? GameState.Load(stateFile)
        : new GameState();
    if (stage is int forced)
    {
        state.IntroStage = forced;
    }

    const int roomId = 0;
    const int startX = 223;   // 0xDF
    const int startY = 190;   // 0xBE
    var room = RoomDefinition.LoadFile(RoomPath(gameDir, roomId));
    var frame = LoadFrame(gameDir, null, roomId);
    var picture = Picture.Load(PicturePath(gameDir, room.PictureName));
    var texts = TextTable.LoadFile(Path.Combine(gameDir, "TOSTEXT.BIN"));
    var font = Font.LoadFile(Path.Combine(gameDir, "ROOM", "TOSFONT.NSP"));

    // El original carga BEDSLEEP.NSP y arranca su animacion (hueco 1) cuando
    // el jugador aparece en (223,190) de ROOM0; el objeto se coloca sobre la
    // cama (caja del hotspot "bed" del ROM).
    var animation = ObjectAnimation.Load(
        Path.Combine(gameDir, "ROOM"), "BEDSLEEP.NSP");
    int bedX = startX, bedY = startY;
    foreach (RoomConnector connector in room.Connectors)
    {
        if (connector.Type == RoomConnector.TypeHotspot && connector.Dest == 123 &&
            connector.Y + connector.H > bedY)
        {
            bedX = connector.X + connector.W / 2;
            bedY = connector.Y + connector.H;
        }
    }
    // La posicion real sale de TOS1.NTE (la caja del hotspot es solo la zona
    // de interaccion).
    var placement = ObjectPlacement.Load(Path.Combine(gameDir, "ROOM"));
    ObjectPlacement.Entry? bedEntry = placement.Nearest(roomId, bedX, bedY);
    if (bedEntry is not null)
    {
        (bedX, bedY) = placement.ToScreen(bedEntry.Value);
    }
    var motion = new ObjectMotion(animation, 1, bedX, bedY);
    // Sin --ticks se reproduce la captura de doCircles (sprite 0 en la cama);
    // con --ticks se simula la animacion de despertar (tipo 1).
    bool introCapture = ticks == 0;
    for (int t = 0; t < ticks; t++)
    {
        motion.Tick();
    }

    int textIndex = state.IntroPending
        ? 944
        : state.IntroStage switch
        {
            1 => 8,
            2 => 12,
            3 => 14,
            _ => 944,
        };
    string text = texts.GetString(textIndex).TrimEnd();

    var screen = new Screen();
    screen.ComposeRoom(frame, picture);
    var queue = new DrawQueue();
    if (introCapture)
    {
        // doCircles: sprite 0 de BEDSLEEP.NSP en (0x75,0x71).
        Sprite bedSprite = animation.Set.Sprites[0];
        queue.Add(0x5B, bedSprite, 0x75, 0x71);
    }
    else if (motion.Frame >= 0 && motion.Frame < animation.Set.Sprites.Length)
    {
        Sprite sprite = animation.Set.Sprites[motion.Frame];
        // darkseed.cpp:1328-1338: con la animacion tipo 1 (cama) el sprite se
        // coloca en (0x75,0x71) mientras frame < 4, (0x75,0x69) en el frame 4,
        // (0xA6,0x5B) en el 7 y (0xA6,0x69) en el resto.
        int spriteX = 0xA6, spriteY = 0x69;
        if (motion.Frame < 4)
        {
            spriteX = 0x75;
            spriteY = 0x71;
        }
        else if (motion.Frame == 4)
        {
            spriteX = 0x75;
        }
        else if (motion.Frame == 7)
        {
            spriteY = 0x5B;
        }
        // profundidad = 240 - y del jugador (0x5B = 91); la cola ordena por
        // clave ascendente, asi que la clave es 240 - profundidad = 91.
        queue.Add(0x5B, sprite, spriteX, spriteY);
    }
    queue.Flush(screen);
    screen.DrawTextPage(font, 112, 313, 528, text + "\r\n", 0, out int pages);
    screen.SaveImage(output, RoomPalette(gameDir, roomId));

    Console.WriteLine($"intro etapa={state.IntroStage} texto[{textIndex}] " +
                      $"\"{text}\"");
    Console.WriteLine(introCapture
        ? "bedsleep frame=0 (doCircles) pos=(135,91) pending=" +
          $"{state.IntroPending}"
        : $"bedsleep frame={motion.Frame} pos=({motion.X}," +
          $"{motion.Y}) pending={state.IntroPending}");
    if (stateFile is not null)
    {
        state.IntroStage = state.IntroStage >= 3 ? 3 : state.IntroStage + 1;
        state.IntroPending = false;
        state.Save(stateFile);
    }
    Console.WriteLine($"wrote {output} pages={pages} " +
                      $"fnv={screen.Checksum():x16}");
    return 0;
}

static int Scene(string[] args)
{
    string gameDir = Arg(args, 1);
    int roomId = int.Parse(Arg(args, 2));
    string output = Arg(args, 3);
    int playerX = -1, playerY = -1;
    int ticks = 0;
    bool all = false;
    bool respectDraw = false;
    bool animationPlaying = false;
    string? nspName = null;
    string? stateFile = null;
    int previousRoom = -1;
    int? timeOverride = null;
    for (int i = 4; i < args.Length; i++)
    {
        if (args[i] == "--px" && i + 1 < args.Length)
        {
            playerX = int.Parse(args[++i]);
        }
        else if (args[i] == "--py" && i + 1 < args.Length)
        {
            playerY = int.Parse(args[++i]);
        }
        else if (args[i] == "--ticks" && i + 1 < args.Length)
        {
            ticks = int.Parse(args[++i]);
        }
        else if (args[i] == "--all")
        {
            all = true;
        }
        else if (args[i] == "--draw")
        {
            respectDraw = true;
        }
        else if (args[i] == "--anim")
        {
            animationPlaying = true;
        }
        else if (args[i] == "--from" && i + 1 < args.Length)
        {
            previousRoom = int.Parse(args[++i]);
        }
        else if (args[i] == "--time" && i + 1 < args.Length)
        {
            timeOverride = int.Parse(args[++i]);
        }
        else if (args[i] == "--state" && i + 1 < args.Length)
        {
            stateFile = args[++i];
        }
        else if (args[i] == "--nsp" && i + 1 < args.Length)
        {
            nspName = args[++i];
        }
    }

    GameState state = LoadProbeState(stateFile);
    if (timeOverride is int forcedTime)
    {
        state.TimeInSeconds = forcedTime;
    }
    string spriteBase = roomId is 20 or 22 ? "room19" : $"room{roomId}";
    if (roomId == 10 &&
        ((state.Day == 3 && state.TimeInSeconds > 39600) ||
         state.ObjectVar(88) != 0))
    {
        spriteBase = "room15";
    }
    string exePath = ProjectPaths.Executable(gameDir);
    (int scaleX, int scaleY) = File.Exists(exePath)
        ? ObjectCatalog.Load(exePath).GetRoomScale(roomId)
        : (1000, 0);

    var room = RoomDefinition.LoadFile(RoomPath(gameDir, roomId));
    int movedConnectors = room.DisableConnectorsForMovedObjects(state);
    if (movedConnectors > 0)
    {
        Console.WriteLine($"conectores_desactivados={movedConnectors}");
    }
    // room.cpp:897-898: hotspots del baul de ROOM61 recolocados por drawTrunk.
    RoomTrunk.UpdateHotspots(room, roomId, state.ObjectVar(22));
    RoomLocationSprites.UpdateJailHotspots(room, roomId, state);
    var frame = LoadFrame(gameDir, null, roomId);
    var picture = Picture.Load(PicturePath(gameDir, room.PictureName));
    var placement = ObjectPlacement.Load(Path.Combine(gameDir, "ROOM"));

    var screen = new Screen();
    screen.ComposeRoom(frame, picture);
    var queue = new DrawQueue();

    // room.cpp:905-939 (caso 1/3): cuerda de ROOM02 y demas conectores tipo
    // 1/3, con los sprites de CBASE/GBASE.
    int connectors = 0;
    int moved = 0;
    string baseNsp = WorldAssets.BaseNsp(roomId);
    if (File.Exists(Path.Combine(gameDir, "ROOM", baseNsp)))
    {
        CursorSprites baseSet = CursorSprites.Load(
            Path.Combine(gameDir, "ROOM"), baseNsp);
        connectors = RoomConnectorSprites.Add(
            queue, roomId, room, baseSet, state.ObjectVar(86));
        // room.cpp:1135-1142: objetos movidos (el paquete 31..33 de ROOM10).
        moved = RoomMovedObjects.Add(queue, roomId, state, baseSet);
    }

    int objects = 0;
    if (all)
    {
        nspName ??= $"ROOM{roomId}.NSP";
        string nspPath = Path.Combine(gameDir, "ROOM", nspName);
        if (!File.Exists(nspPath))
        {
            Console.WriteLine($"no existe {nspName}");
        }
        else
        {
            var set = SpriteSet.LoadFile(nspPath);
            int ordinal = 0;
            foreach (ObjectPlacement.Entry entry in placement.ForRoom(roomId))
            {
                if (ordinal >= set.Sprites.Length)
                {
                    break;
                }
                Sprite sprite = set.Sprites[ordinal];
                if (sprite.Width > 0 && sprite.Height > 0)
                {
                    queue.Add(entry.Y, sprite, entry.X - sprite.Width / 2,
                              entry.Y - sprite.Height);
                    objects++;
                }
                ordinal++;
            }
        }
    }
    SpriteSet? playerSet = null;
    Player? player = null;
    if (playerX >= 0 || (roomId == 7 && state.ObjectVar(137) == 2))
    {
        // room.cpp:1305-1308 dibuja el reflejo del espejo con el sprite 12
        // del set del jugador aunque no se pinte al jugador.
        playerSet = SpriteSet.LoadFile(
            Path.Combine(gameDir, "ROOM", WorldAssets.PlayerNsp(roomId)));
    }
    if (playerX >= 0)
    {
        player = new Player(playerX, playerY);
    }
    int playerWidth = player is not null
        ? playerSet!.Sprites[player.SpriteIndex].Width
        : 0;

    var objectCache = new Dictionary<string, ObjectAnimation>();
    foreach (RoomObject roomObject in RoomObjects.Build(
                 roomId, room, Path.Combine(gameDir, "ROOM"), objectCache,
                 spriteBase, scaleX, scaleY))
    {
        var motion = roomObject.Motion;
        for (int t = 0; t < ticks; t++)
        {
            motion.Tick();
        }
        int frameIndex = motion.Frame;
        if (frameIndex < 0 ||
            frameIndex >= motion.Animation.Set.Sprites.Length)
        {
            continue;
        }
        Sprite sprite = motion.Animation.Set.Sprites[frameIndex];
        if (respectDraw && !RoomDepths.ShouldDraw(
                roomId, roomObject, sprite.Width,
                player?.X ?? -9999, playerWidth, animationPlaying,
                state.ObjectVar(141), state.ObjectVar(79),
                state.TimeInSeconds, state.ObjectVar(28),
                state.ObjectVar(48), previousRoom))
        {
            continue;
        }
        queue.Add(240 - RoomDepths.Type2(
                      roomId, roomObject.Y + sprite.Height, roomObject.Slot),
                  sprite, roomObject.X, roomObject.Y);
        objects++;
    }

    if (player is not null)
    {
        Sprite sprite = playerSet!.Sprites[player.SpriteIndex];
        queue.Add(playerY, sprite, playerX - sprite.Width / 2,
                  playerY - sprite.Height, player.Mirrored);
    }

    // room.cpp:1161-1186: sprite 0 del NSP de la sala = puerta secreta abierta.
    RoomLocationSprites.AddSecretDoor(
        queue, roomId,
        objectCache.TryGetValue(spriteBase, out ObjectAnimation? locationAnim)
            ? locationAnim.Set
            : null,
        state.ObjectVar(59), state.ObjectVar(78));

    // room.cpp:1165-1168: ROOM0, pie de la cama (sprite 1) mientras el jugador
    // esta en una animacion.
    int footboard = RoomLocationSprites.AddBedFootboard(
        queue, roomId,
        objectCache.TryGetValue(spriteBase, out ObjectAnimation? bedAnim)
            ? bedAnim.Set
            : null,
        animationPlaying, intro: false);

    // room.cpp:1152-1156: almohada de la celda (ROOM30, o29 == 2).
    RoomLocationSprites.AddJailPillow(
        queue, roomId,
        objectCache.TryGetValue(spriteBase, out ObjectAnimation? jailAnim)
            ? jailAnim.Set
            : null,
        state.ObjectVar(29));

    // room.cpp:1148-1151: pantalla de acceso (ROOM56, o187 == 1).
    RoomLocationSprites.AddArchivesScreen(
        queue, roomId,
        objectCache.TryGetValue(spriteBase, out ObjectAnimation? archivesAnim)
            ? archivesAnim.Set
            : null,
        state.ObjectVar(187));

    // room.cpp:1144-1147: barrotes abiertos de la celda (ROOM59, o190 > 1).
    RoomLocationSprites.AddCellOpenBars(
        queue, roomId,
        objectCache.TryGetValue(spriteBase, out ObjectAnimation? cellAnim)
            ? cellAnim.Set
            : null,
        state.ObjectVar(190));

    // room.cpp:1255-1258: hueco de la roca (ROOM62, o25 != 0).
    RoomLocationSprites.AddCellarRockHole(
        queue, roomId,
        objectCache.TryGetValue(spriteBase, out ObjectAnimation? cellarAnim)
            ? cellarAnim.Set
            : null,
        state.ObjectVar(25));

    // darkseed.cpp:2427-2430: sargento en la celda (ROOM30, rc53 1/2);
    // la CLI es estatica: frame 0 del set copcard.
    if (state.GetObjectRunningCode(53) is 1 or 2)
    {
        string copPath = Path.Combine(gameDir, "ROOM", "copcard.nsp");
        if (File.Exists(copPath))
        {
            RoomLocationSprites.AddJailSergeant(
                queue, roomId,
                ObjectAnimation.Load(Path.Combine(gameDir, "ROOM"), "copcard"),
                state.GetObjectRunningCode(53), 0);
        }
    }

    // room.cpp:1244-1250: plano cogido -> sprite 2 de ROOM9.NSP (mesa vacia).
    RoomLocationSprites.AddStudyDeskPatch(
        queue, roomId,
        objectCache.TryGetValue(spriteBase, out ObjectAnimation? studyAnim)
            ? studyAnim.Set
            : null,
        state.GetMoveObjectRoom(34));

    // room.cpp:1234-1243: sprites del coche en el garaje (ROOM33); la CLI
    // estatica no reproduce la animacion 25 de la puerta.
    RoomLocationSprites.AddGarageCarSprites(
        queue, roomId,
        objectCache.TryGetValue(spriteBase, out ObjectAnimation? carAnim)
            ? carAnim.Set
            : null,
        state.ObjectVar(101), false);

    // room.cpp:1224-1232: guantera/encendido en el interior (ROOM34).
    RoomLocationSprites.AddCarInteriorSprites(
        queue, roomId,
        objectCache.TryGetValue(spriteBase, out ObjectAnimation? carIntAnim)
            ? carIntAnim.Set
            : null,
        state.ObjectVar(86), state.ObjectVar(71));

    // room.cpp:1271-1274: palanca del observatorio en el pasillo (ROOM39).
    RoomLocationSprites.AddHallLeverSprite(
        queue, roomId,
        objectCache.TryGetValue(spriteBase, out ObjectAnimation? hallAnim)
            ? hallAnim.Set
            : null,
        state.ObjectVar(117));

    // room.cpp:1251-1254 / 1305-1308: espejo roto (sprite 8 de ROOM7.NSP) y
    // reflejo con o137 == 2 (sprite 12 del set del jugador).
    RoomLocationSprites.AddLivingRoomMirrorPatch(
        queue, roomId,
        objectCache.TryGetValue(spriteBase, out ObjectAnimation? mirrorAnim)
            ? mirrorAnim.Set
            : null,
        state.ObjectVar(137));
    RoomLocationSprites.AddLivingRoomReflection(
        queue, roomId, playerSet, state.ObjectVar(137));

    // room.cpp:1275-1304: armarios/horno/estante y goteo del grifo (ROOM8).
    RoomLocationSprites.AddKitchenSprites(
        queue, roomId,
        objectCache.TryGetValue(spriteBase, out ObjectAnimation? kitchenAnim)
            ? kitchenAnim.Set
            : null,
        state, ticks);

    // room.cpp:1259-1274: cartel de ROOM11 y escaparate de ROOM64 de noche.
    SpriteSet? streetSet = null;
    if (roomId is 11 or 64)
    {
        string streetPath = Path.Combine(gameDir, "ROOM", $"ROOM{roomId}.NSP");
        if (File.Exists(streetPath))
        {
            streetSet = SpriteSet.LoadFile(streetPath);
        }
    }
    RoomLocationSprites.AddStreetNightSprites(
        queue, roomId, streetSet, state.TimeInSeconds);

    // room.cpp:1196-1199: cuerda atada al poste del balcon de ROOM13.
    SpriteSet? ropeSet = null;
    if (roomId == 13)
    {
        string ropePath = Path.Combine(gameDir, "ROOM", "ROOM13.NSP");
        if (File.Exists(ropePath))
        {
            ropeSet = SpriteSet.LoadFile(ropePath);
        }
    }
    RoomLocationSprites.AddRopeBalcony(
        queue, roomId, ropeSet, state.ObjectVar(23));

    // room.cpp:1200-1226: sigilos del mausoleo y tomo de ROOM14. En la CLI
    // `--anim` equivale a la animacion tipo 23 y los frames 6..9 del OBT
    // (f6v5 f7v5 f8v5 f9v5) avanzan con `--ticks`.
    SpriteSet? tomeSet = null;
    if (roomId == 14)
    {
        string tomePath = Path.Combine(gameDir, "ROOM", "ROOM14.NSP");
        if (File.Exists(tomePath))
        {
            tomeSet = SpriteSet.LoadFile(tomePath);
        }
    }
    RoomLocationSprites.AddTuttleTome(
        queue, roomId, tomeSet,
        state.ObjectVar(66), state.ObjectVar(67), state.ObjectVar(68),
        state.ObjectVar(99),
        animationPlaying,
        () => 6 + (ticks / 5) % 4);

    // room.cpp:1187-1190: sprite fijo 21 de ROOM17 (27x125) en (69,91).
    int libraryForeground = RoomLocationSprites.AddLibraryForeground(
        queue, roomId,
        objectCache.TryGetValue(spriteBase, out ObjectAnimation? libraryAnim)
            ? libraryAnim.Set
            : null);

    // room.cpp:897-898 / 1353-1393: el baul movible de ROOM61 se dibuja a
    // mano con el sprite 0/1 de ROOM61.NSP (cerrado/abierto) y escala 211.
    int trunk = RoomTrunk.AddDraw(
        queue, roomId,
        objectCache.TryGetValue(spriteBase, out ObjectAnimation? trunkAnim)
            ? trunkAnim.Set
            : null,
        state.ObjectVar(22), state.ObjectVar(42));

    queue.Flush(screen);
    screen.SaveImage(output, RoomPalette(gameDir, roomId));

    List<ObjectPlacement.Entry> placed = placement.ForRoom(roomId).ToList();
    Console.WriteLine($"ROOM{roomId} objetos={objects} " +
                      $"conectores={connectors} " +
                      $"posiciones_nte={placed.Count} ticks={ticks} " +
                      $"escala={scaleX}" +
                      (moved > 0 ? $" movidos={moved}" : "") +
                      (trunk > 0 ? $" baul={trunk}" : "") +
                      (libraryForeground > 0 ? " biblioteca_fg=1" : "") +
                      (footboard > 0 ? " pie_cama=1" : "") +
                      (respectDraw ? " filtro=draw" : ""));
    foreach (ObjectPlacement.Entry entry in placed.Take(8))
    {
        Console.WriteLine($"  nte[{entry.Index}] ({entry.X},{entry.Y})");
    }
    Console.WriteLine($"wrote {output} fnv={screen.Checksum():x16}");
    return 0;
}

static int Clock(string[] args)
{
    _ = Arg(args, 1); // gameDir: se mantiene la convencion de la CLI.
    int room = 6;
    int day = 1;
    int time = 0x7E8E;
    int ticks = 1000;
    int o6 = 0;
    int o29 = 0;
    string? stateFile = null;
    string? saveFile = null;
    for (int i = 2; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--room" when i + 1 < args.Length:
                room = int.Parse(args[++i]);
                break;
            case "--day" when i + 1 < args.Length:
                day = int.Parse(args[++i]);
                break;
            case "--time" when i + 1 < args.Length:
                time = int.Parse(args[++i]);
                break;
            case "--ticks" when i + 1 < args.Length:
                ticks = int.Parse(args[++i]);
                break;
            case "--o6" when i + 1 < args.Length:
                o6 = int.Parse(args[++i]);
                break;
            case "--o29" when i + 1 < args.Length:
                o29 = int.Parse(args[++i]);
                break;
            case "--state" when i + 1 < args.Length:
                stateFile = args[++i];
                break;
            case "--save" when i + 1 < args.Length:
                saveFile = args[++i];
                break;
            default:
                return Fail($"clock: opcion desconocida {args[i]}");
        }
    }

    GameState state = LoadProbeState(stateFile);
    state.Day = day;
    state.TimeInSeconds = time;
    state.SetObjectVar(6, o6);
    state.SetObjectVar(29, o29);
    var clock = new GameClock();
    int doorbells = 0;
    int packages = 0;
    int chimes = 0;
    for (int tick = 0; tick < ticks; tick++)
    {
        foreach (GameClockEvent clockEvent in clock.Tick(state, room))
        {
            string stamp = TimeStamp(state.TimeInSeconds);
            switch (clockEvent.Kind)
            {
                case GameClockEventKind.Doorbell:
                    doorbells++;
                    Console.WriteLine(
                        $"timbre   t={stamp} t-36000={state.TimeInSeconds - 36000} " +
                        $"sfx={clockEvent.Sfx} sala={room}");
                    break;
                case GameClockEventKind.PackageLeft:
                    packages++;
                    Console.WriteLine(
                        $"paquete  t={stamp} objeto={state.Day + 30} " +
                        $"sala={state.GetMoveObjectRoom(state.Day + 30)} " +
                        $"pos={state.GetMoveObjectPosition(state.Day + 30)}");
                    break;
                case GameClockEventKind.HourChime:
                    chimes++;
                    Console.WriteLine(
                        $"campana  t={stamp} sfx={clockEvent.Sfx} sala={room}");
                    break;
            }
        }
    }

    int packageObj = state.Day + 30;
    Console.WriteLine(
        $"final dia={state.Day} hora={TimeStamp(state.TimeInSeconds)} " +
        $"ticks={ticks} o140={state.GetObjectRunningCode(140)} " +
        $"paquete={packageObj} sala={state.GetMoveObjectRoom(packageObj)} " +
        $"pos={state.GetMoveObjectPosition(packageObj)} " +
        $"eventos={doorbells}/{packages}/{chimes}");
    if (saveFile is not null)
    {
        state.Save(saveFile);
        Console.WriteLine($"guardado {saveFile}");
    }
    return 0;

    static string TimeStamp(int seconds) =>
        $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}";
}

static int Obt(string[] args)
{
    string gameDir = Arg(args, 1);
    string nsp = Arg(args, 2);
    int? slot = null;
    for (int i = 3; i < args.Length; i++)
    {
        if (args[i] == "--slot" && i + 1 < args.Length)
        {
            slot = int.Parse(args[++i]);
        }
    }

    var animation = ObjectAnimation.Load(Path.Combine(gameDir, "ROOM"), nsp);
    for (int s = 0; s < animation.RecordCount; s++)
    {
        if (slot is int only && s != only)
        {
            continue;
        }
        List<ObjectPath> points = animation.GetRecord(s);
        if (points.Count == 0)
        {
            continue;
        }
        Console.WriteLine($"slot {s}: " + string.Join(" ", points.Select(p =>
            $"({p.X},{p.Y})f{p.Frame}v{p.Speed}")));
    }
    return 0;
}

static int Objects(string[] args)
{
    string gameDir = Arg(args, 1);
    int? single = null;
    string? search = null;
    int? roomFilter = null;
    for (int i = 2; i < args.Length; i++)
    {
        if (args[i] == "--id" && i + 1 < args.Length)
        {
            single = int.Parse(args[++i]);
        }
        else if (args[i] == "--search" && i + 1 < args.Length)
        {
            search = args[++i];
        }
        else if (args[i] == "--room" && i + 1 < args.Length)
        {
            roomFilter = int.Parse(args[++i]);
        }
    }

    var catalog = ObjectCatalog.Load(ProjectPaths.Executable(gameDir));
    var texts = TextTable.LoadFile(Path.Combine(gameDir, "TOSTEXT.BIN"));

    if (single is int wanted)
    {
        int look = catalog.GetLookText(wanted);
        int hand = catalog.GetHandText(wanted);
        int rope = catalog.GetRopeText(wanted);
        int hammer = catalog.GetHammerText(wanted);
        Console.WriteLine($"id={wanted} name=\"{catalog.GetName(wanted)}\" " +
                          $"mirar={look} mano={hand} cuerda={rope} martillo={hammer}");
        if (look is > 0 and < ObjectCatalog.NoText)
        {
            Console.WriteLine($"  texto[{look}] {texts.GetString(look).TrimEnd()}");
        }
        return 0;
    }

    int shown = 0;
    foreach (int id in catalog.KnownIds)
    {
        string name = catalog.GetName(id);
        if (search is not null &&
            !name.Contains(search, StringComparison.OrdinalIgnoreCase))
        {
            continue;
        }
        int look = catalog.GetLookText(id);
        int hand = catalog.GetHandText(id);
        int rope = catalog.GetRopeText(id);
        int hammer = catalog.GetHammerText(id);
        string preview = "";
        foreach (int index in new[] { look, hand, rope, hammer })
        {
            if (index is > 0 and < ObjectCatalog.NoText && index < texts.Count)
            {
                preview = texts.GetString(index).TrimEnd();
                break;
            }
        }
        Console.WriteLine($"id={id,3} mirar={look,4} mano={hand,4} " +
                          $"cuerda={rope,4} martillo={hammer,4} {name,-22} {preview}");
        shown++;
    }
    Console.WriteLine($"objects={shown}");

    if (roomFilter is int room)
    {
        var placement = ObjectPlacement.Load(
            Path.Combine(gameDir, "ROOM"));
        List<ObjectPlacement.Entry> entries =
            placement.ForRoom(room).ToList();
        Console.WriteLine($"TOS1.NTE sala {room}: {entries.Count} objetos");
        foreach (ObjectPlacement.Entry entry in entries.Take(20))
        {
            (int x, int y) = placement.ToScreen(entry);
            Console.WriteLine($"  nte[{entry.Index,3}] fichero=({entry.X},{entry.Y}) " +
                             $"pantalla=({x},{y})");
        }
    }
    return 0;
}

static int Interact(string[] args)
{
    string gameDir = Arg(args, 1);
    int roomId = int.Parse(Arg(args, 2));
    string? render = null;
    int atX = -1, atY = -1;
    int? id = null;
    int line = 0;
    bool advance = false;
    string? stateFile = null;
    int itemId = -1;
    int posX = -1, posY = -1;
    int facing = -1;
    bool animate = false;
    int animTicks = 0;
    int playerX = -1, playerY = -1;

    for (int i = 3; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--render" when i + 1 < args.Length:
                render = args[++i];
                break;
            case "--state" when i + 1 < args.Length:
                stateFile = args[++i];
                break;
            case "--advance":
                advance = true;
                break;
            case "--line" when i + 1 < args.Length:
                line = int.Parse(args[++i]);
                break;
            case "--at" when i + 2 < args.Length:
                atX = int.Parse(args[++i]);
                atY = int.Parse(args[++i]);
                break;
            case "--inv" when i + 1 < args.Length:
                itemId = int.Parse(args[++i]);
                break;
            case "--pos" when i + 2 < args.Length:
                posX = int.Parse(args[++i]);
                posY = int.Parse(args[++i]);
                break;
            case "--dir" when i + 1 < args.Length:
                facing = int.Parse(args[++i]);
                break;
            case "--animate":
                animate = true;
                break;
            case "--anim-ticks" when i + 1 < args.Length:
                animTicks = int.Parse(args[++i]);
                break;
            case "--px" when i + 1 < args.Length:
                playerX = int.Parse(args[++i]);
                break;
            case "--py" when i + 1 < args.Length:
                playerY = int.Parse(args[++i]);
                break;
            default:
                if (int.TryParse(args[i], out int parsed))
                {
                    id = parsed;
                }
                break;
        }
    }

    var room = RoomDefinition.LoadFile(RoomPath(gameDir, roomId));
    var table = InteractionTable.LoadDefault();

    if (id is null && itemId < 0)
    {
        if (atX < 0)
        {
            return Fail("indica el id del objeto o --at <x> <y>");
        }
        for (int pass = 0; pass < 2 && id is null; pass++)
        {
            for (int i = 0; i < room.Connectors.Length; i++)
            {
                RoomConnector connector = room.Connectors[i];
                // 735f: primero los conectores de paseo (7220, tipos 1/3) y
                // despues los hotspots (708d, tipo 0). Antes solo se miraba
                // el tipo 0 y el periodico de ROOM10 (conn[0], tipo 1) no
                // aparecia aunque el juego si lo resuelve.
                bool walk = connector.Type is RoomConnector.TypeWalk
                                              or RoomConnector.TypeWalkAlias;
                if (pass == 0 ? !walk : connector.Type != RoomConnector.TypeHotspot)
                {
                    continue;
                }
                if (atX >= connector.X && atX < connector.X + connector.W &&
                    atY >= connector.Y && atY < connector.Y + connector.H)
                {
                    id = connector.Dest;
                    Console.WriteLine($"hotspot conn[{i}] type={connector.Type} " +
                                      $"dest={connector.Dest} " +
                                      $"box=({connector.X},{connector.Y}," +
                                      $"{connector.W},{connector.H})");
                    break;
                }
            }
        }
        if (id is null)
        {
            return Fail($"no hay hotspot tipo 0/1/3 en ({atX},{atY})");
        }
    }

    string exe = ProjectPaths.Executable(gameDir);
    bool hasExe = File.Exists(exe);
    ObjectCatalog? catalog = hasExe ? ObjectCatalog.Load(exe) : null;
    int objectId = id ?? -1;

    Interaction? interaction = objectId >= 0
        ? table.Find(roomId, objectId)
        : null;
    string name = interaction?.Name ?? string.Empty;
    if (name.Length == 0 && catalog is not null && objectId >= 0)
    {
        name = catalog.GetName(objectId);
    }
    int lookText = catalog is not null && objectId >= 0
        ? catalog.GetLookText(objectId)
        : 0;
    int handText = catalog is not null && objectId >= 0
        ? catalog.GetHandText(objectId)
        : 0;
    int ropeText = catalog is not null && objectId >= 0
        ? catalog.GetRopeText(objectId)
        : 0;
    int hammerText = catalog is not null && objectId >= 0
        ? catalog.GetHammerText(objectId)
        : 0;

    var state = stateFile is not null
        ? (File.Exists(stateFile)
            ? GameState.Load(stateFile)
            : catalog is not null ? GameState.FromCatalog(catalog) : new GameState())
        : new GameState();

    var script = RoomScript.LoadDefault();
    InteractionOutcome outcome = script.Evaluate(roomId, objectId, state,
                                                itemId, posX, posY, facing);

    var objectBox = new RoomArea(0, 0, 0, 0, 0, 0);
    foreach (RoomConnector connector in room.Connectors)
    {
        if (connector.Type == RoomConnector.TypeHotspot &&
            connector.Dest == objectId)
        {
            objectBox = new RoomArea(connector.X, connector.Y, connector.W,
                                     connector.H, 0, 0);
            break;
        }
    }
    if (objectBox.W == 0)
    {
        foreach (RoomArea area in room.Areas)
        {
            if (area.Room == objectId && area.W != 0)
            {
                objectBox = area;
                break;
            }
        }
    }

    Console.WriteLine($"ROOM{roomId} id={objectId} name=\"{name}\" " +
                      $"mirar={lookText} mano={handText} " +
                      $"cuerda={ropeText} martillo={hammerText}");
    if (outcome.Blocked)
    {
        Console.WriteLine("  interaccion desactivada: " +
                          string.Join("; ", outcome.Notes));
    }
    if (outcome.TextIndex is int ruleText)
    {
        Console.WriteLine(outcome.Fallback
            ? $"  texto por defecto: {ruleText} (nada aqui)"
            : $"  texto de sala: {ruleText}");
    }
    foreach ((string spriteSet, int animation, int slot) in outcome.Loads)
    {
        Console.WriteLine($"  carga {spriteSet} tipo={animation} slot={slot}");
    }

    var texts = TextTable.LoadFile(Path.Combine(gameDir, "TOSTEXT.BIN"));
    int start = interaction?.TextStart ?? -1;
    int end = interaction?.TextEnd ?? -1;
    if (start < 0)
    {
        if (interaction is null)
        {
            Console.WriteLine("  sin cadena de textos portada");
        }
        else
        {
            Console.WriteLine("  sin texto");
        }
        start = 0;
        end = -1;
    }
    if (advance && stateFile is not null)
    {
        if (state.TryTake(objectId, start, end, out int current))
        {
            start = current;
            end = current;
        }
        state.Save(stateFile);
    }

    var lines = new List<string>();
    for (int i = start; i <= end; i++)
    {
        if (i >= texts.Count)
        {
            break;
        }
        string text = texts.GetString(i).TrimEnd();
        lines.Add(text);
        Console.WriteLine($"  [{i}] {text}");
    }

    if (render is not null)
    {
        var frame = LoadFrame(gameDir, null, roomId);
        var picture = Picture.Load(PicturePath(gameDir, room.PictureName));
        var font = Font.LoadFile(Path.Combine(gameDir, "ROOM", "TOSFONT.NSP"));
        var screen = new Screen();
        screen.ComposeRoom(frame, picture);
        var queue = new DrawQueue();

        if (animate && outcome.Loads.Count > 0)
        {
            (string nspName, _, int slot) = outcome.Loads[0];
            var animation = ObjectAnimation.Load(
                Path.Combine(gameDir, "ROOM"), nspName);
            int frameIndex = animation.FrameAt(slot, animTicks);
            if (frameIndex >= 0 && frameIndex < animation.Set.Sprites.Length)
            {
                Sprite sprite = animation.Set.Sprites[frameIndex];
                int ax = atX >= 0 ? atX : objectBox.X + objectBox.W / 2;
                int ay = atY >= 0 ? atY : objectBox.Y + objectBox.H;
                queue.Add(ay, sprite, ax - sprite.Width / 2, ay - sprite.Height);
            }
        }

        if (playerX >= 0)
        {
            var playerSet = SpriteSet.LoadFile(
                Path.Combine(gameDir, "ROOM", WorldAssets.PlayerNsp(roomId)));
            var player = new Player(playerX, playerY);
            Sprite sprite = playerSet.Sprites[player.SpriteIndex];
            queue.Add(playerY, sprite, playerX - sprite.Width / 2,
                      playerY - sprite.Height, player.Mirrored);
        }

        queue.Flush(screen);

        string body = string.Join("\r\n", lines) + "\r\n";
        if (line > 0 && line < lines.Count)
        {
            body = lines[line] + "\r\n";
        }
        int lineCount = screen.DrawTextPage(font, 112, 313, 528, body, 0,
                                           out int pages);
        screen.SaveImage(render, RoomPalette(gameDir, roomId));
        Console.WriteLine($"wrote {render} lines={lineCount} pages={pages} " +
                          $"fnv={screen.Checksum():x16}");
    }
    return 0;
}

static bool FindDoorArea(RoomDefinition room, RoomConnector door, out RoomArea area)
{
    // 1e10:6777: la puerta se empareja con el area que cae estrictamente
    // dentro de la caja del objeto de salida (tipo 0) con su mismo Dest.
    area = default;
    foreach (RoomConnector hotspot in room.Connectors)
    {
        if (hotspot.Type != RoomConnector.TypeHotspot || hotspot.Dest != door.Dest)
        {
            continue;
        }
        if (room.TryFindAreaInsideConnector(hotspot, out area))
        {
            return true;
        }
    }
    return false;
}

static int Hotspots(string[] args)
{
    string gameDir = Arg(args, 1);
    int roomId = int.Parse(Arg(args, 2));
    string? overlay = null;
    string? stateFile = null;
    int probeX = -1;
    int probeY = -1;
    int modeValue = 0;
    int? cursorOverride = null;
    bool explain = false;
    for (int i = 3; i < args.Length; i++)
    {
        if (args[i] == "--overlay" && i + 1 < args.Length)
        {
            overlay = args[++i];
        }
        else if (args[i] == "--state" && i + 1 < args.Length)
        {
            stateFile = args[++i];
        }
        else if (args[i] == "--at" && i + 2 < args.Length)
        {
            probeX = int.Parse(args[++i]);
            probeY = int.Parse(args[++i]);
        }
        else if (args[i] == "--mode" && i + 1 < args.Length)
        {
            modeValue = int.Parse(args[++i]);
        }
        else if (args[i] == "--cursor" && i + 1 < args.Length)
        {
            cursorOverride = int.Parse(args[++i]);
        }
        else if (args[i] == "--explain")
        {
            explain = true;
        }
    }
    var room = RoomDefinition.LoadFile(RoomPath(gameDir, roomId));
    GameState state = LoadProbeState(stateFile);
    int movedConnectors = room.DisableConnectorsForMovedObjects(state);
    if (movedConnectors > 0)
    {
        Console.WriteLine($"conectores_desactivados={movedConnectors}");
    }
    // room.cpp:897-898: el baul de ROOM61 mueve sus dos hotspots con o22.
    RoomTrunk.UpdateHotspots(room, roomId, state.ObjectVar(22));
    RoomLocationSprites.UpdateJailHotspots(room, roomId, state);

    Console.WriteLine($"ROOM{roomId} picture={room.PictureName} " +
                      $"sprites={room.SpriteSetName} nodes={room.GetWalkNodes().Count}");
    for (int i = 0; i < room.Connectors.Length; i++)
    {
        RoomConnector connector = room.Connectors[i];
        if (connector.Type == RoomConnector.TypeEmpty ||
            connector.Type == RoomConnector.TypeConsumed)
        {
            continue;
        }
        string link = "";
        if (connector.Type == RoomConnector.TypeTransition &&
            FindDoorArea(room, connector, out RoomArea area))
        {
            link = $" -> ROOM{area.Room} area=({area.X},{area.Y})";
        }
        else if (connector.Type == RoomConnector.TypeHotspot)
        {
            link = $" id={connector.Id} flags={connector.Flags}";
        }
        Console.WriteLine($"  conn[{i}] type={connector.Type} " +
                          $"({TypeName(connector.Type)}) dest={connector.Dest} " +
                          $"box=({connector.X},{connector.Y}," +
                          $"{connector.W},{connector.H})" +
                          $" bytes12={connector.Flags} bytes13={connector.Id}{link}");
    }
    Console.WriteLine("areas:");
    for (int i = 0; i < room.Areas.Length; i++)
    {
        RoomArea area = room.Areas[i];
        if (area.Room == 0xFF && area.W == 0)
        {
            continue;
        }
        Console.WriteLine($"  area[{i}] box=({area.X},{area.Y},{area.W},{area.H}) " +
                          $"id={area.Room} flags={area.Flags}");
    }

    if (probeX >= 0 && probeY >= 0)
    {
        ProbeHotspot(gameDir, roomId, room, state, probeX, probeY,
                     (ActionMode)modeValue, cursorOverride, explain);
    }

    if (overlay is not null)
    {
        var frame = LoadFrame(gameDir, null, roomId);
        var picture = Picture.Load(PicturePath(gameDir, room.PictureName));
        var screen = new Screen();
        screen.ComposeRoom(frame, picture);
        for (int i = 0; i < room.Connectors.Length; i++)
        {
            RoomConnector connector = room.Connectors[i];
            if (connector.Type == RoomConnector.TypeEmpty ||
                connector.Type == RoomConnector.TypeConsumed)
            {
                continue;
            }
            byte color = connector.Type switch
            {
                RoomConnector.TypeHotspot => 15,
                RoomConnector.TypeTransition => 14,
                RoomConnector.TypeWalk => 10,
                _ => 7,
            };
            screen.DrawRect(connector.X, connector.Y, connector.W, connector.H, color);
        }
        for (int i = 0; i < room.Areas.Length; i++)
        {
            RoomArea area = room.Areas[i];
            if (area.Room == 0xFF && area.W == 0)
            {
                continue;
            }
            screen.DrawRect(area.X, area.Y, area.W, area.H, 11);
        }
        screen.SaveImage(overlay, RoomPalette(gameDir, roomId));
        Console.WriteLine($"wrote {overlay} fnv={screen.Checksum():x16}");
    }
    return 0;
}

/// <summary>
/// Estado de la sonda `hotspots --state`: acepta un fichero de estado o una
/// lista inline `clave=valor,...` (p.ej. `o86=1,o80=2`) para probar los gates
/// de 7220/708d sin crear un fichero. Las claves `oN` son objectVar[N]; el
/// resto son flags del port (`state.dat`, formato `F`).
/// </summary>
static GameState LoadProbeState(string? argument)
{
    if (string.IsNullOrWhiteSpace(argument))
    {
        return new GameState();
    }
    if (File.Exists(argument))
    {
        return GameState.Load(argument);
    }
    var state = new GameState();
    foreach (string pair in argument.Split(',', StringSplitOptions.RemoveEmptyEntries))
    {
        int equals = pair.IndexOf('=');
        if (equals <= 0 || equals == pair.Length - 1)
        {
            continue;
        }
        string key = GameState.CanonicalFlagName(pair[..equals].Trim());
        state.Flags[key] = int.Parse(pair[(equals + 1)..].Trim());
    }
    return state;
}

/// <summary>
/// Sonda de FUN_1e10_735f: resuelve el objeto bajo el cursor con las tres
/// pasadas (7220 -> 6f46 -> 708d) y, con --explain, muestra las cajas que
/// prueba cada pasada. La caja de los tipos 1/3 y de los objetos movidos sale
/// de CBASE/GBASE (0x8FCA/0x91C4); la del objeto 22, del NSP de la sala.
/// </summary>
static void ProbeHotspot(string gameDir, int roomId, RoomDefinition room,
                         GameState state, int x, int y, ActionMode mode,
                         int? cursorOverride, bool explain)
{
    SpriteSet baseSet = SpriteSet.LoadFile(
        Path.Combine(gameDir, "ROOM", WorldAssets.BaseNsp(roomId)));
    SpriteSet? roomSet = null;
    string roomNsp = Path.Combine(gameDir, "ROOM",
        RoomLocationNsp(roomId, state));
    if (File.Exists(roomNsp))
    {
        roomSet = SpriteSet.LoadFile(roomNsp);
    }
    int cursor = cursorOverride ?? mode switch
    {
        ActionMode.Look => HotspotResolver.LookCursorSprite,
        ActionMode.Hand => (int)CursorShape.Hand,
        ActionMode.Pointer => (int)CursorShape.Pointer,
        _ => (int)CursorShape.Hand,
    };
    (int cw, int ch) = SpriteSize(baseSet, cursor);
    Console.WriteLine($"probe ({x},{y}) modo={CursorModes.Name(mode)} " +
                      $"({(int)mode}) cursor={cursor} caja={cw}x{ch}");

    if (explain)
    {
        for (int i = 0; i < room.Connectors.Length; i++)
        {
            RoomConnector connector = room.Connectors[i];
            if (connector.Type is not RoomConnector.TypeWalk and
                not RoomConnector.TypeWalkAlias)
            {
                continue;
            }
            (int sw, int sh) = SpriteSize(baseSet, connector.Id);
            Console.WriteLine($"  7220 conn[{i}] dest={connector.Dest} " +
                              $"id={connector.Id} caja=({connector.X}," +
                              $"{connector.Y},{sw},{sh}) " +
                              $"solapa={Overlaps(x, y, cw, ch, connector.X, connector.Y, sw, sh)}");
        }
        for (int obj = HotspotResolver.FirstMovedObject;
             obj <= HotspotResolver.LastMovedObject; obj++)
        {
            if (state.GetMoveObjectRoom(obj) != roomId)
            {
                continue;
            }
            (int sw, int sh) = obj == HotspotResolver.LocationObject
                ? SpriteSize(roomSet, state.ObjectVar(5) != 0 ? 1 : 0)
                : SpriteSize(baseSet, obj);
            (int ox, int oy) = state.GetMoveObjectPosition(obj);
            (int dw, int dh) = RoomScaling.ScaledSize(roomId, oy, sw, sh);
            int left = ox + sw / 2 - dw / 2;
            int top = oy + sh - dh;
            Console.WriteLine($"  6f46 obj={obj} pos=({ox},{oy}) " +
                              $"caja=({left},{top},{dw},{dh}) " +
                              $"solapa={Overlaps(x, y, cw, ch, left, top, dw, dh)}");
        }
        for (int i = 0; i < room.Connectors.Length; i++)
        {
            RoomConnector connector = room.Connectors[i];
            if (connector.Type != RoomConnector.TypeHotspot)
            {
                continue;
            }
            Console.WriteLine($"  708d conn[{i}] dest={connector.Dest} " +
                              $"caja=({connector.X},{connector.Y}," +
                              $"{connector.W},{connector.H}) " +
                              $"solapa={Overlaps(x, y, cw, ch, connector.X, connector.Y, connector.W, connector.H)}");
        }
    }

    HotspotHit? hit = HotspotResolver.Resolve(
        room, roomId, state, x, y, cw, ch, mode,
        id => SpriteSize(roomSet, id),
        id => SpriteSize(baseSet, id),
        dest => state.Flags.TryGetValue($"x{dest}", out int gone) && gone != 0);
    if (hit is HotspotHit found)
    {
        Console.WriteLine($"  -> conn[{found.Index}] type={found.Type} " +
                          $"({TypeName(found.Type)}) objeto={found.ObjectNumber} " +
                          $"movido={found.Moved}" +
                          (found.Connector is RoomConnector box
                              ? $" rom=({box.X},{box.Y},{box.W},{box.H}) " +
                                $"id={box.Id}"
                              : ""));
    }
    else
    {
        Console.WriteLine("  -> sin objeto (735f devuelve 0xFF; sin gate 767a)");
    }
}

/// <summary>
/// NSP de los sprites de la sala (tabla 0x78A0/0x7CC0). `room.cpp:559-564`:
/// `room<n>.nsp`; 20 y 22 comparten el de 19 y la sala 10 usa el de 15 de dia
/// 3 pasadas las 11:00 o con objectVar[88].
/// </summary>
static string RoomLocationNsp(int roomId, GameState state)
{
    if (roomId is 20 or 22)
    {
        return "ROOM19.NSP";
    }
    if (roomId == 10 &&
        ((state.Day == 3 && state.TimeInSeconds > 39600) ||
         state.ObjectVar(88) != 0))
    {
        return "ROOM15.NSP";
    }
    return $"ROOM{roomId}.NSP";
}

static (int W, int H) SpriteSize(SpriteSet? set, int index) =>
    set is null || index < 0 || index >= set.Sprites.Length
        ? (0, 0)
        : (set.Sprites[index].Width, set.Sprites[index].Height);

/// <summary>AABB inclusivo de 7220/6f46/708d.</summary>
static bool Overlaps(int x, int y, int w, int h, int ox, int oy, int ow, int oh) =>
    ox <= x + w && x <= ox + ow && oy <= y + h && y <= oy + oh;

static int Probe(string[] args)
{    string gameDir = Arg(args, 1);
    int roomId = int.Parse(Arg(args, 2));
    int x = int.Parse(Arg(args, 3));
    int y = int.Parse(Arg(args, 4));

    var room = RoomDefinition.LoadFile(RoomPath(gameDir, roomId));
    Console.WriteLine($"ROOM{roomId} ({x},{y}) walkable={room.IsWalkable(x, y)} " +
                      $"nodes={room.GetWalkNodes().Count}");

    int hits = 0;
    for (int i = 0; i < room.Connectors.Length; i++)
    {
        RoomConnector connector = room.Connectors[i];
        if (x < connector.X || x >= connector.X + connector.W ||
            y < connector.Y || y >= connector.Y + connector.H)
        {
            continue;
        }
        hits++;
        Console.WriteLine($"  conn[{i}] type={connector.Type} " +
                          $"({TypeName(connector.Type)}) dest={connector.Dest} " +
                          $"box=({connector.X},{connector.Y}," +
                          $"{connector.W},{connector.H}) " +
                          $"flags={connector.Flags} id={connector.Id}");

        if (connector.Type == RoomConnector.TypeHotspot)
        {
            RoomConnector door = default;
            bool found = false;
            foreach (RoomConnector other in room.Connectors)
            {
                if (other.Type == RoomConnector.TypeTransition &&
                    other.Dest == connector.Dest)
                {
                    door = other;
                    found = true;
                    break;
                }
            }
            if (found)
            {
                Console.WriteLine($"    enlaza con puerta dest={door.Dest} " +
                                  $"({door.X},{door.Y})");
                if (FindDoorArea(room, door, out RoomArea area))
                {
                    Console.WriteLine($"    area=({area.X},{area.Y}) " +
                                      $"room={area.Room} flags={area.Flags}");
                }
            }
        }
        else if (connector.Type == RoomConnector.TypeTransition &&
                 FindDoorArea(room, connector, out RoomArea area))
        {
            Console.WriteLine($"    area=({area.X},{area.Y}) " +
                              $"destino=ROOM{area.Room} flags={area.Flags}");
        }
    }

    if (hits == 0)
    {
        Console.WriteLine("  sin conectores bajo el punto");
    }
    return 0;
}

static int Info(string[] args)
{
    string gameDir = Arg(args, 1);
    var room = RoomDefinition.LoadFile(RoomPath(gameDir, 0));
    var text = TextTable.LoadFile(Path.Combine(gameDir, "TOSTEXT.BIN"));
    var font = Font.LoadFile(Path.Combine(gameDir, "ROOM", "TOSFONT.NSP"));

    Console.WriteLine($"room0 sprite={room.SpriteSetName} pic={room.PictureName} " +
                      $"pal={room.PaletteName}");
    RoomArea a0 = room.Areas[0];
    Console.WriteLine($"area0 x={a0.X} y={a0.Y} w={a0.W} h={a0.H} " +
                      $"room={a0.Room} flags={a0.Flags}");
    Console.WriteLine($"walk(431,195)={room.IsWalkable(431, 195)} " +
                      $"walk(100,100)={room.IsWalkable(100, 100)}");
    Console.WriteLine($"text entries={text.Count} first=\"{text.GetString(0).TrimEnd()}\"");
    Console.WriteLine($"font a={font.Set.Sprites[0].Width}x{font.Set.Sprites[0].Height} " +
                      $"A={font.Set.Sprites[26].Width}x{font.Set.Sprites[26].Height} " +
                      $"0={font.Set.Sprites[59].Width}x{font.Set.Sprites[59].Height}");
    return 0;
}

static int Render(string[] args)
{
    string gameDir = Arg(args, 1);
    int roomId = int.Parse(Arg(args, 2));
    string output = Arg(args, 3);

    string? frameName = null;
    string? caption = null;
    for (int i = 4; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--frame" when i + 1 < args.Length:
                frameName = args[++i];
                break;
            case "--text" when i + 1 < args.Length:
                caption = args[++i];
                break;
        }
    }

    var room = RoomDefinition.LoadFile(RoomPath(gameDir, roomId));
    var frame = LoadFrame(gameDir, frameName, roomId);
    var picture = Picture.Load(PicturePath(gameDir, room.PictureName));
    var palette = RoomPalette(gameDir, roomId);

    var screen = new Screen();
    screen.ComposeRoom(frame, picture);
    if (caption is not null)
    {
        var font = Font.LoadFile(Path.Combine(gameDir, "ROOM", "TOSFONT.NSP"));
        screen.DrawTextWrapped(font, 112, 313, 528, caption);
    }

    screen.SaveImage(output, palette);
    Console.WriteLine($"wrote {output} {Screen.Width}x{Screen.Height} " +
                      $"fnv={screen.Checksum():x16}");
    return 0;
}

static int RenderAll(string[] args)
{
    string gameDir = Arg(args, 1);
    string outDir = Arg(args, 2);
    string? frameName = null;
    for (int i = 3; i < args.Length; i++)
    {
        if (args[i] == "--frame" && i + 1 < args.Length)
        {
            frameName = args[++i];
        }
    }
    Directory.CreateDirectory(outDir);

    int rendered = 0, skipped = 0;
    Palette previousPalette = Palette.FromColors(new Rgb[Palette.ColorCount]);
    var errors = new List<string>();
    for (int id = 0; id < 200; id++)
    {
        if (!File.Exists(RoomPath(gameDir, id)))
        {
            continue;
        }
        try
        {
            var room = RoomDefinition.LoadFile(RoomPath(gameDir, id));
            var frame = LoadFrame(gameDir, frameName, id);
            var picture = Picture.Load(PicturePath(gameDir, room.PictureName));
            string palettePath = PicturePath(gameDir,
                $"ROOM{RoomDefinition.FileRoomNumber(id)}.PAL");
            // FUN_1e10_0b01: si falta el .PAL se conserva la anterior.
            var palette = File.Exists(palettePath)
                ? Palette.LoadFile(palettePath)
                : previousPalette;
            previousPalette = palette;
            var screen = new Screen();
            screen.ComposeRoom(frame, picture);
            screen.SaveImage(Path.Combine(outDir, $"room{id}.ppm"), palette);
            rendered++;
        }
        catch (Exception ex)
        {
            skipped++;
            errors.Add($"ROOM{id}: {ex.Message}");
        }
    }

    Console.WriteLine($"rendered={rendered} skipped={skipped} " +
                      $"dir={outDir}");
    foreach (string error in errors)
    {
        Console.WriteLine($"  {error}");
    }
    return skipped == 0 ? 0 : 1;
}

static int Text(string[] args)
{
    string gameDir = Arg(args, 1);
    string output = Arg(args, 2);
    int? page = null;
    for (int i = 3; i < args.Length; i++)
    {
        if (args[i] == "--page" && i + 1 < args.Length)
        {
            page = int.Parse(args[++i]);
        }
    }

    var room = RoomDefinition.LoadFile(RoomPath(gameDir, 0));
    var frame = LoadFrame(gameDir, null, 0);
    var picture = Picture.Load(PicturePath(gameDir, room.PictureName));
    var font = Font.LoadFile(Path.Combine(gameDir, "ROOM", "TOSFONT.NSP"));

    var screen = new Screen();
    screen.ComposeRoom(frame, picture);
    int lineCount = 0;
    int pages = 0;
    if (page is int selected)
    {
        const string paged =
            "That sure was some nightmare.  It even left me with a monster headache.\r\n" +
            "This paragraph is measured word by word, exactly like FUN_1e10_0cfa. " +
            "It wraps only at spaces and plus signs, never in the middle of a word, " +
            "and each new line moves down exactly ten pixels.\r\n";
        lineCount = screen.DrawTextPage(font, 112, 313, 528, paged,
                                        selected, out pages);
    }
    else
    {
        screen.DrawText(font, 120, 260, "ABCDEFGHIJKLMNOPQRSTUVWXYZ");
        screen.DrawText(font, 120, 275, "abcdefghijklmnopqrstuvwxyz");
        screen.DrawText(font, 120, 290, "0123456789 .,!?'\"-():?");
        screen.DrawText(font, 120, 305, "The quick brown fox jumps over the lazy dog.");
        screen.DrawTextWrapped(font, 112, 28, 528,
            "This paragraph is measured word by word, exactly like FUN_1e10_0cfa. " +
            "It wraps only at spaces and plus signs, never in the middle of a word, " +
            "and each new line moves down exactly ten pixels.\r\n");
        int nextY = screen.DrawTextWrapped(font, 112, 313, 528,
            "That sure was some nightmare.  It even left me with a monster headache.\r\n");
        Console.WriteLine($"wrapped ends at y={nextY}");
    }

    screen.SaveImage(output, RoomPalette(gameDir, 0));
    Console.WriteLine($"wrote {output} {Screen.Width}x{Screen.Height} " +
                      $"fnv={screen.Checksum():x16}");
    if (page is int shown)
    {
        Console.WriteLine($"text lines={lineCount} pages={pages} page={shown}");
    }
    return 0;
}

/// <summary>
/// Consola de texto 1:1 (console.cpp): reparte el texto a 416 px, lo encola en
/// el anillo de 10 lineas y dibuja las 4 ultimas desde y=313 hacia arriba.
/// Uso: darkseed console &lt;gameDir&gt; [out.png] [indices]
/// </summary>
static int ConsoleText(string[] args)
{
    string gameDir = Arg(args, 1);
    string say = "";
    int sayArg = Array.IndexOf(args, "--say");
    if (sayArg > 0 && sayArg + 1 < args.Length)
    {
        say = args[sayArg + 1];
    }
    var positional = new List<string>();
    for (int i = 2; i < args.Length; i++)
    {
        if (args[i] == "--say")
        {
            i++;
            continue;
        }
        positional.Add(args[i]);
    }
    string output = positional.Count > 0 ? positional[0] : "";
    int[] indices = positional.Count > 1
        ? positional[1].Split(',', StringSplitOptions.RemoveEmptyEntries)
                      .Select(int.Parse).ToArray()
        : [8];

    var texts = TextTable.LoadFile(Path.Combine(gameDir, "TOSTEXT.BIN"));
    var font = Font.LoadFile(Path.Combine(gameDir, "ROOM", "TOSFONT.NSP"));
    var console = new ConsoleLog();
    if (say.Length > 0)
    {
        // Prueba de paginacion: TOSTEXT.BIN no pasa de 4 lineas, asi que el
        // unico modo de ejercitar la espera de FUN_14f2_566f es un texto
        // sintetico. Solo se dibuja la primera pagina (lo visible antes de la
        // tecla/clic), como hace el original.
        List<List<string>> pages = TextLayout.Paginate(font, say, ConsoleLog.Width);
        Console.WriteLine($"sintetico: {say.Length} chars, {pages.Count} paginas");
        for (int p = 0; p < pages.Count; p++)
        {
            Console.WriteLine($"  pagina {p + 1}: {pages[p].Count} lineas");
            foreach (string line in pages[p])
            {
                Console.WriteLine($"    \"{line}\"");
            }
        }
        if (pages.Count > 0)
        {
            foreach (string line in pages[0])
            {
                console.AddLine(line);
            }
        }
    }
    else
    {
        foreach (int index in indices)
        {
            string text = texts.GetString(index).TrimEnd();
            List<string> lines = TextLayout.Wrap(font, text, ConsoleLog.Width);
            Console.WriteLine($"texto {index}: {text.Length} chars, " +
                              $"{lines.Count} lineas");
            foreach (string line in lines)
            {
                Console.WriteLine($"  \"{line}\"");
            }
            console.AddTextLine(font, text);
        }
    }

    Console.WriteLine($"consola: visibles={console.Visible().Count} " +
                      $"area=({ConsoleLog.AreaX},{ConsoleLog.AreaY}," +
                      $"{ConsoleLog.Width}x{ConsoleLog.Height}) " +
                      $"lineas={ConsoleLog.VisibleLines} alto={ConsoleLog.LineHeight} " +
                      $"primeraY={ConsoleLog.FirstLineY}");
    int y = ConsoleLog.FirstLineY;
    foreach (string line in console.Visible())
    {
        Console.WriteLine($"  y={y} \"{line}\"");
        y -= ConsoleLog.LineHeight;
    }

    if (output.Length > 0)
    {
        var room = RoomDefinition.LoadFile(RoomPath(gameDir, 0));
        var frame = LoadFrame(gameDir, null, 0);
        var picture = Picture.Load(PicturePath(gameDir, room.PictureName));
        var screen = new Screen();
        screen.ComposeRoom(frame, picture);
        console.Draw(screen, font);
        screen.SaveImage(output, RoomPalette(gameDir, 0));
        Console.WriteLine($"wrote {output}");
    }
    return 0;
}

static int Walk(string[] args)
{
    string gameDir = Arg(args, 1);
    int roomId = int.Parse(Arg(args, 2));
    int x = int.Parse(Arg(args, 3));
    int y = int.Parse(Arg(args, 4));
    int targetX = int.Parse(Arg(args, 5));
    int targetY = int.Parse(Arg(args, 6));
    string output = Arg(args, 7);
    int maxTicks = args.Length > 8 && int.TryParse(args[8], out int parsed)
        ? parsed : 2000;
    bool direct = args.Contains("--direct");
    int stop = int.MaxValue;
    for (int i = 0; i < args.Length; i++)
    {
        if (args[i] == "--stop" && i + 1 < args.Length)
        {
            stop = int.Parse(args[++i]);
        }
    }

    var room = RoomDefinition.LoadFile(RoomPath(gameDir, roomId));
    if (!room.IsWalkable(targetX, targetY))
    {
        (targetX, targetY) = room.FindFloor(targetX, targetY);
    }
    var frame = LoadFrame(gameDir, null, roomId);
    var picture = Picture.Load(PicturePath(gameDir, room.PictureName));
    var playerSet = SpriteSet.LoadFile(
        Path.Combine(gameDir, "ROOM", WorldAssets.PlayerNsp(roomId)));
    // 0x8FCA/0x91C4: FUN_1e10_0f85 carga CBASE/GBASE al cambiar de mundo
    // (1e10:28bf). La caja de los conectores tipo 1/3 sale de esta tabla.
    var baseSet = SpriteSet.LoadFile(
        Path.Combine(gameDir, "ROOM", WorldAssets.BaseNsp(roomId)));
    var palette = RoomPalette(gameDir, roomId);

    var player = new Player(x, y, roomId);
    int cells = 0;
    string pathKind = "direct";
    if (direct)
    {
        player.SetTarget(targetX, targetY);
    }
    else
    {
        var path = FindPath(roomId, room, x, y, targetX, targetY, out pathKind);
        cells = path.Count;
        player.SetPath(path);
    }

    int ticks = 0;
    while (ticks < maxTicks && ticks < stop && player.Update(room))
    {
        ticks++;
    }

    var screen = new Screen();
    screen.ComposeRoom(frame, picture);
    player.Draw(screen, playerSet);
    screen.SaveImage(output, palette);

    Sprite sprite = playerSet.Sprites[player.SpriteIndex];
    int trigger = room.TriggerAt(player.X, player.Y, sprite.Width,
                                 sprite.Height, baseSet);
    string triggerText = trigger >= 0
        ? $"conn[{trigger}] type={room.Connectors[trigger].Type} " +
          $"dest={room.Connectors[trigger].Dest}"
        : "none";

    Console.WriteLine($"player ({x},{y}) -> ({player.X},{player.Y}) " +
                      $"target=({targetX},{targetY}) ticks={ticks} " +
                      $"pathCells={cells} path={pathKind} direct={direct} " +
                      $"moving={player.Moving} sprite={player.SpriteIndex} " +
                      $"mirror={player.Mirrored} trigger={triggerText}");
    Console.WriteLine($"wrote {output} {Screen.Width}x{Screen.Height} " +
                      $"fnv={screen.Checksum():x16}");
    return 0;
}

static int Travel(string[] args)
{
    string gameDir = Arg(args, 1);
    int fromRoom = int.Parse(Arg(args, 2));
    int toRoom = int.Parse(Arg(args, 3));
    string output = Arg(args, 4);
    int startX = args.Length > 5 ? int.Parse(args[5]) : 223;
    int startY = args.Length > 6 ? int.Parse(args[6]) : 190;

    var source = RoomDefinition.LoadFile(RoomPath(gameDir, fromRoom));
    if (!source.TryFindDoor(toRoom, out RoomConnector door, out RoomArea doorArea))
    {
        var targets = new List<int>();
        foreach (RoomArea area in source.Areas)
        {
            if (area.Room != 0xFF && area.W != 0 &&
                source.TryFindDoor(area.Room, out _, out _))
            {
                targets.Add(area.Room);
            }
        }
        return Fail($"ROOM{fromRoom} no tiene puerta a ROOM{toRoom}; " +
                    $"destinos={string.Join(",", targets)}");
    }

    var doorPoint = source.FindFloor(door.X, door.Y);
    var path = FindPath(fromRoom, source, startX, startY, doorPoint.X, doorPoint.Y,
                        out string pathKind);
    if (path.Count == 0)
    {
        return Fail($"sin ruta de ({startX},{startY}) a " +
                    $"puerta {doorPoint.X},{doorPoint.Y}");
    }

    var player = new Player(startX, startY);
    player.SetPath(path);
    int ticks = 0;
    while (ticks < 4000 && player.Update(source))
    {
        ticks++;
    }
    if (player.Moving)
    {
        return Fail($"no llego a la puerta en {ticks} ticks " +
                    $"({player.X},{player.Y})");
    }

    var spriteSet = SpriteSet.LoadFile(
        Path.Combine(gameDir, "ROOM", WorldAssets.PlayerNsp(fromRoom)));
    var baseSet = SpriteSet.LoadFile(
        Path.Combine(gameDir, "ROOM", WorldAssets.BaseNsp(fromRoom)));
    Sprite arrival = spriteSet.Sprites[player.SpriteIndex];
    int trigger = source.TriggerAt(player.X, player.Y,
                                   arrival.Width, arrival.Height, baseSet);
    string triggerText = trigger >= 0
        ? $"conn[{trigger}] type={source.Connectors[trigger].Type} " +
          $"dest={source.Connectors[trigger].Dest}"
        : "none";

    var destination = RoomDefinition.LoadFile(RoomPath(gameDir, toRoom));
    var arrivalSet = SpriteSet.LoadFile(
        Path.Combine(gameDir, "ROOM", WorldAssets.PlayerNsp(toRoom)));
    (int X, int Y, Direction Facing, RoomArea? Entrance, RoomArrival? Arrival) entry =
        EntrySpawn(destination, toRoom, fromRoom, player.X, player.Y,
                   player.Facing, arrivalSet);
    int spawnX = entry.X;
    int spawnY = entry.Y;
    Direction facing = entry.Facing;
    bool hasEntrance = entry.Entrance is not null;

    player = new Player(spawnX, spawnY);
    player.Face(facing);

    var frame = LoadFrame(gameDir, null, toRoom);
    var picture = Picture.Load(PicturePath(gameDir, destination.PictureName));
    var screen = new Screen();
    screen.ComposeRoom(frame, picture);
    player.Draw(screen, arrivalSet);
    screen.SaveImage(output, RoomPalette(gameDir, toRoom));

    Console.WriteLine($"travel ROOM{fromRoom} -> ROOM{toRoom} " +
                      $"door id={door.Dest} ({door.X},{door.Y}) " +
                      $"doorArea=({doorArea.X},{doorArea.Y}) " +
                      $"ticks={ticks} pathCells={path.Count} path={pathKind} " +
                      $"trigger={triggerText}");
    if (entry.Arrival is RoomArrival anim)
    {
        Console.WriteLine($"spawn=({spawnX},{spawnY}) animacion=" +
                          $"{(anim.SpriteSet.Length > 0 ? anim.SpriteSet : "-")} " +
                          $"tipo={anim.Type} hueco={anim.Slot} " +
                          $"facing={facing} (setup de la animacion puede " +
                          $"recolocar al jugador)");
    }
    else
    {
        Console.WriteLine(hasEntrance
            ? $"spawn=({spawnX},{spawnY}) entrance=({entry.Entrance!.Value.X}," +
              $"{entry.Entrance.Value.Y}) flags={entry.Entrance.Value.Flags} " +
              $"facing={facing}"
            : $"spawn=({spawnX},{spawnY}) sin area de entrada para ROOM{fromRoom}");
    }
    Console.WriteLine($"wrote {output} {Screen.Width}x{Screen.Height} " +
                      $"fnv={screen.Checksum():x16}");
    return 0;
}

/// <summary>
/// Colocacion al entrar en una sala: primero las animaciones de llegada de
/// `changeToRoom` (darkseed.cpp:1137-1187) y, si no hay, la tabla de areas
/// (darkseed.cpp:1188-1198) con el ajuste de
/// `Player::updatePlayerPositionAfterRoomChange` (player.cpp:237-302).
/// </summary>
static (int X, int Y, Direction Facing, RoomArea? Entrance, RoomArrival? Arrival)
    EntrySpawn(RoomDefinition destination, int room, int previous, int x, int y,
               Direction facing, SpriteSet spriteSet)
{
    RoomArrival? arrival = RoomEntry.Find(room, previous, new GameState());
    bool hasEntrance = destination.TryFindEntrance(previous, out RoomArea entrance);
    int spawnX = x;
    int spawnY = y;
    Direction face = facing;
    bool adjust = false;

    if (arrival is RoomArrival entry)
    {
        if (entry.X is int ax && entry.Y is int ay)
        {
            spawnX = ax;
            spawnY = ay;
        }
        else if (RoomEntry.UsesRawDirection(room, previous) && hasEntrance)
        {
            spawnX = entrance.X + entrance.W / 2;
            spawnY = Math.Min((int)entrance.Y, 233);
            face = Player.FromCode(entrance.Flags);
            adjust = true;
        }
    }
    else if (hasEntrance)
    {
        spawnX = entrance.X + entrance.W / 2;
        spawnY = Math.Min((int)entrance.Y, 233);
        face = Player.FromCode(entrance.Flags ^ 2);
        adjust = true;
    }

    if (adjust)
    {
        var probe = new Player(spawnX, spawnY);
        probe.Face(face);
        Sprite idle = spriteSet.Sprites[probe.SpriteIndex];
        probe.UpdatePositionAfterRoomChange(destination, room, previous,
                                            idle.Width, idle.Height);
        spawnX = probe.X;
        spawnY = probe.Y;
    }
    return (spawnX, spawnY, face, hasEntrance ? entrance : null, arrival);
}

static Dictionary<int, List<(int To, RoomConnector Door)>> BuildGraph(string gameDir)
{
    var graph = new Dictionary<int, List<(int To, RoomConnector Door)>>();
    for (int id = 0; id < 200; id++)
    {
        if (!File.Exists(RoomPath(gameDir, id)))
        {
            continue;
        }
        var room = RoomDefinition.LoadFile(RoomPath(gameDir, id));
        var edges = new List<(int To, RoomConnector Door)>();
        foreach (RoomConnector connector in room.Connectors)
        {
            if (connector.Type != RoomConnector.TypeTransition ||
                !FindDoorArea(room, connector, out RoomArea area) ||
                area.Room == 0xFF ||
                edges.Any(edge => edge.To == area.Room))
            {
                continue;
            }
            edges.Add((area.Room, connector));
        }
        graph[id] = edges;
    }
    return graph;
}

static int Tour(string[] args)
{
    string gameDir = Arg(args, 1);
    int fromRoom = int.Parse(Arg(args, 2));
    int toRoom = int.Parse(Arg(args, 3));
    string output = Arg(args, 4);

    var graph = BuildGraph(gameDir);
    var previous = new Dictionary<int, int>();
    var doorUsed = new Dictionary<(int From, int To), RoomConnector>();
    var queue = new Queue<int>();
    previous[fromRoom] = fromRoom;
    queue.Enqueue(fromRoom);

    while (queue.Count > 0 && !previous.ContainsKey(toRoom))
    {
        int current = queue.Dequeue();
        foreach ((int next, RoomConnector door) in graph.GetValueOrDefault(current, []))
        {
            if (previous.ContainsKey(next))
            {
                continue;
            }
            previous[next] = current;
            doorUsed[(current, next)] = door;
            queue.Enqueue(next);
        }
    }

    if (!previous.ContainsKey(toRoom))
    {
        return Fail($"ROOM{fromRoom} no alcanza ROOM{toRoom} " +
                    $"(alcanzables={previous.Count})");
    }

    var route = new List<int> { toRoom };
    while (route[^1] != fromRoom)
    {
        route.Add(previous[route[^1]]);
    }
    route.Reverse();

    int x = 223, y = 190;
    int totalTicks = 0;
    var player = new Player(x, y, fromRoom);
    for (int i = 0; i < route.Count - 1; i++)
    {
        int current = route[i];
        int next = route[i + 1];
        RoomConnector door = doorUsed[(current, next)];
        var room = RoomDefinition.LoadFile(RoomPath(gameDir, current));
        var (doorX, doorY) = room.FindFloor(door.X, door.Y);
        var path = FindPath(current, room, x, y, doorX, doorY, out string kind);
        if (path.Count == 0)
        {
            return Fail($"sin ruta en ROOM{current} hacia " +
                        $"({doorX},{doorY})");
        }
        player = new Player(x, y, current);
        player.SetPath(path);
        int ticks = 0;
        while (ticks < 4000 && player.Update(room))
        {
            ticks++;
        }
        if (player.Moving)
        {
            return Fail($"atascado en ROOM{current} ({player.X},{player.Y})");
        }
        totalTicks += ticks;

        var destination = RoomDefinition.LoadFile(RoomPath(gameDir, next));
        var tourSet = SpriteSet.LoadFile(
            Path.Combine(gameDir, "ROOM", WorldAssets.PlayerNsp(next)));
        (int X, int Y, Direction Facing, RoomArea? Entrance, RoomArrival? Arrival)
            entry = EntrySpawn(destination, next, current, x, y,
                               player.Facing, tourSet);
        x = entry.X;
        y = entry.Y;
        player = new Player(x, y, next);
        player.Face(entry.Facing);
        string how = entry.Arrival is RoomArrival arrival
            ? $"animacion={arrival.SpriteSet}:{arrival.Type}:{arrival.Slot}"
            : entry.Entrance is not null
                ? $"area={entry.Entrance.Value.Room}"
                : "sin area";
        Console.WriteLine($"  ROOM{current} -> ROOM{next} via door {door.Dest} " +
                          $"ticks={ticks} path={kind} spawn=({x},{y}) " +
                          $"facing={entry.Facing} {how}");
    }

    var finalRoom = RoomDefinition.LoadFile(RoomPath(gameDir, toRoom));
    var frame = LoadFrame(gameDir, null, toRoom);
    var picture = Picture.Load(PicturePath(gameDir, finalRoom.PictureName));
    var spriteSet = SpriteSet.LoadFile(
        Path.Combine(gameDir, "ROOM", WorldAssets.PlayerNsp(toRoom)));
    var screen = new Screen();
    screen.ComposeRoom(frame, picture);
    player.Draw(screen, spriteSet);
    screen.SaveImage(output, RoomPalette(gameDir, toRoom));

    Console.WriteLine($"tour {string.Join(" -> ", route)} " +
                      $"rooms={route.Count - 1} ticks={totalTicks}");
    Console.WriteLine($"wrote {output} {Screen.Width}x{Screen.Height} " +
                      $"fnv={screen.Checksum():x16}");
    return 0;
}

static int Texts(string[] args)
{
    string gameDir = Arg(args, 1);
    var table = TextTable.LoadFile(Path.Combine(gameDir, "TOSTEXT.BIN"));
    string? search = null;
    int limit = 20;
    int? single = null;

    for (int i = 2; i < args.Length; i++)
    {
        if (args[i] == "--search" && i + 1 < args.Length)
        {
            search = args[++i];
        }
        else if (args[i] == "--limit" && i + 1 < args.Length)
        {
            limit = int.Parse(args[++i]);
        }
        else if (int.TryParse(args[i], out int index))
        {
            single = index;
        }
    }

    if (single is int wanted)
    {
        if (wanted < 0 || wanted >= table.Count)
        {
            return Fail($"indice fuera de rango: {wanted} (0..{table.Count - 1})");
        }
        Console.WriteLine($"[{wanted}] {table.GetString(wanted).TrimEnd()}");
        return 0;
    }

    int shown = 0;
    for (int i = 0; i < table.Count && shown < limit; i++)
    {
        string text = table.GetString(i).TrimEnd();
        if (search is not null &&
            !text.Contains(search, StringComparison.OrdinalIgnoreCase))
        {
            continue;
        }
        Console.WriteLine($"[{i}] {text}");
        shown++;
    }
    Console.WriteLine($"entries={table.Count} shown={shown}");
    return 0;
}

static int Stats(string[] args)
{
    string gameDir = Arg(args, 1);
    var types = new SortedDictionary<ushort, int>();
    int rooms = 0, areas = 0, activeAreas = 0, walkable = 0, errors = 0;
    var roomIds = new SortedSet<int>();

    for (int id = 0; id < 200; id++)
    {
        string path = RoomPath(gameDir, id);
        if (!File.Exists(path))
        {
            continue;
        }

        try
        {
            var room = RoomDefinition.LoadFile(path);
            rooms++;
            roomIds.Add(id);
            foreach (var area in room.Areas)
            {
                areas++;
                if (area.Room != 0xFF)
                {
                    activeAreas++;
                }
            }
            foreach (var connector in room.Connectors)
            {
                types[connector.Type] = types.GetValueOrDefault(connector.Type) + 1;
            }
            for (int y = RoomDefinition.RoomY;
                 y < RoomDefinition.RoomY + RoomDefinition.RoomH; y += 5)
            {
                for (int x = RoomDefinition.RoomX;
                     x < RoomDefinition.RoomX + RoomDefinition.RoomW; x += 5)
                {
                    if (room.IsWalkable(x, y))
                    {
                        walkable++;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            errors++;
            Console.Error.WriteLine($"ROOM{id}: {ex.Message}");
        }
    }

    Console.WriteLine($"rooms={rooms} errors={errors} " +
                      $"ids={roomIds.Min}..{roomIds.Max}");
    Console.WriteLine($"areas={areas} activeAreas={activeAreas} " +
                      $"walkableCells={walkable}");
    Console.WriteLine("connector types: " +
                      string.Join(", ", types.Select(kv => $"{kv.Key}={kv.Value}")));
    return errors == 0 ? 0 : 1;
}

static int UsecodeCmd(string[] args)
{
    string gameDir = Arg(args, 1);
    int room = int.Parse(Arg(args, 2));
    int obj = int.Parse(Arg(args, 3));
    string action = args.Length > 4 && !args[4].StartsWith("--")
        ? args[4].ToLowerInvariant()
        : "hand";

    var texts = TextTable.LoadFile(Path.Combine(gameDir, "TOSTEXT.BIN"));
    var catalog = ObjectCatalog.Load(ProjectPaths.Executable(gameDir));
    var usecode = new Usecode(catalog, texts, ObjectResponses.LoadDefault());

    int stateArg = Array.IndexOf(args, "--state");
    bool writeState = stateArg > 0 && stateArg + 1 < args.Length;
    string statePath = writeState
        ? Path.GetFullPath(args[stateArg + 1])
        : Path.Combine(ProjectPaths.Temp(gameDir), "state.dat");
    GameState state = File.Exists(statePath)
        ? GameState.Load(statePath)
        : new GameState();

    // 74b9:8436-84AA: en modo accion una salida (conector tipo 0, 4 o >= 10)
    // con obj <= 5 y sin mover no llega a despachar usecode. `usecode` simula
    // la misma seleccion para no inventar recogidas sobre puertas (p. ej. la
    // mano sobre los objetos 1/2/3 de ROOM05); `--raw` fuerza el sondeo.
    bool raw = Array.IndexOf(args, "--raw") >= 0;
    if (!raw && action is "hand" or "look")
    {
        var roomDefinition = RoomDefinition.LoadFile(RoomPath(gameDir, room));
        bool exitConnector = roomDefinition.Connectors.Any(connector =>
            connector.Dest == obj &&
            (connector.Type is RoomConnector.TypeHotspot
                                or RoomConnector.TypeTransition
                                or >= 10));
        if (exitConnector && obj <= 5 && state.GetMoveObjectRoom(obj) != room)
        {
            Console.WriteLine($"sala={room} objeto={obj} accion={action}");
            Console.WriteLine("sin despacho: salida con objeto <= 5 en modo " +
                              "accion (74b9:8436-84AA)");
            return 0;
        }
    }

    UsecodeResult result = action switch
    {
        "look" => usecode.Look(obj, state, false, false),
        "hand" => usecode.Hand(obj, state, room, false, true),
        _ when action.StartsWith("use:", StringComparison.Ordinal) =>
            usecode.UseItem(int.Parse(action[4..]), obj, false, state, room),
        _ when action.StartsWith("over:", StringComparison.Ordinal) =>
            usecode.UseItem(int.Parse(action[5..]), obj, true, state, room),
        _ => throw new ArgumentException($"accion desconocida: {action}"),
    };

    // El motor aplica el resultado al estado antes de dibujar la barra: aqui
    // se replica para que la prueba deje el inventario como quedaria en juego.
    foreach (int added in result.InventoryAdd)
    {
        if (!state.Inventory.Contains(added))
        {
            state.Inventory.Add(added);
        }
    }
    foreach (int removed in result.InventoryRemove)
    {
        state.Inventory.Remove(removed);
    }

    Console.WriteLine($"sala={room} objeto={obj} accion={action}");
    Console.WriteLine($"texto=\"{result.Message}\"");
    foreach (int added in result.InventoryAdd)
    {
        Console.WriteLine($"inventario +{added}");
    }
    foreach (int removed in result.InventoryRemove)
    {
        Console.WriteLine($"inventario -{removed}");
    }
    if (result.Consumed is int consumed)
    {
        Console.WriteLine($"retirado de la sala={consumed}");
        // room.cpp:1315-1327: la recogida retira el objeto en el acto. Si
        // estaba en la sala como objeto movido (paquete 31/32/33) se hace
        // setMoveObjectRoom(253); si era un conector/roomObj, el `x<obj>`
        // que consulta `scene` lo oculta igual que en el juego.
        state.Flags[$"x{consumed}"] = 1;
        if (state.GetMoveObjectRoom(consumed) == room)
        {
            state.SetMoveObjectRoom(consumed, 253);
        }
    }
    if (result.FullscreenPicture is string picture)
    {
        Console.WriteLine($"pantalla completa={picture}");
    }
    if (result.Sound is int sound)
    {
        Console.WriteLine($"sfx={sound}");
    }
    if (result.NewRoom is int newRoom)
    {
        Console.WriteLine($"nueva sala={newRoom}");
    }
    foreach (string pending in result.Pending)
    {
        Console.WriteLine($"pendiente {pending}");
    }
    Console.WriteLine($"estado: o7={state.ObjectVar(7)} o25={state.ObjectVar(25)} " +
                      $"o28={state.ObjectVar(28)} o113={state.ObjectVar(113)} " +
                      $"inventario={state.Inventory.Count} movidos={state.MovedObjects.Count}");
    if (writeState)
    {
        state.Save(statePath);
    }
    return 0;
}

static int ImgCmd(string[] args)
{
    string gameDir = Arg(args, 1);
    string name = Arg(args, 2);
    string output = Arg(args, 3);
    string? paletteName = null;
    int mode = 0;
    for (int i = 4; i < args.Length; i++)
    {
        if (args[i] == "--pal" && i + 1 < args.Length)
        {
            paletteName = args[++i];
        }
        else if (args[i] == "--mode" && i + 1 < args.Length)
        {
            mode = int.Parse(args[++i]);
        }
    }

    string artDir = Path.Combine(gameDir, "ART");
    if (!name.Contains('.'))
    {
        name += ".IMG";
    }
    ImageFile image = ImageFile.Load(Path.Combine(artDir, name));
    var screen = new Screen();
    screen.Clear(0);
    image.Draw(screen, mode);

    string palPath = Path.Combine(artDir, (paletteName ?? "ship.pal"));
    if (!palPath.Contains('.'))
    {
        palPath += ".pal";
    }
    Palette palette = File.Exists(palPath)
        ? Palette.LoadFile(palPath)
        : Palette.FromColors(new Rgb[Palette.ColorCount]);
    screen.SaveImage(output, palette);
    Console.WriteLine($"img={name} pos=({image.X},{image.Y}) " +
                      $"tam={image.Width}x{image.Height} modo=0x{image.Mode:x2} " +
                      $"pal={Path.GetFileName(palPath)} -> {output}");
    return 0;
}

/// <summary>
/// Reproduce una cutscene de cambio de dia sin ventana y vuelca fotogramas
/// PPM cada <c>--every</c> ms (por defecto 500) hasta <c>--total</c>.
/// </summary>
static int AnmCmd(string[] args)
{
    string gameDir = Arg(args, 1);
    string name = Arg(args, 2);
    string? outDir = args.Length > 3 && !args[3].StartsWith("--") ? args[3] : null;
    int delta = 0;
    string paletteName = "ship.pal";
    for (int i = 3; i < args.Length; i++)
    {
        if (args[i] == "--delta" && i + 1 < args.Length)
        {
            delta = int.Parse(args[++i]);
        }
        else if (args[i] == "--pal" && i + 1 < args.Length)
        {
            paletteName = args[++i];
        }
    }

    string artDir = Path.Combine(gameDir, "ART");
    if (!name.Contains('.'))
    {
        name += ".ANM";
    }
    AnimFile animation = AnimFile.Load(Path.Combine(artDir, name), delta);
    string palPath = Path.Combine(artDir, paletteName);
    Palette palette = File.Exists(palPath)
        ? Palette.LoadFile(palPath)
        : Palette.FromColors(new Rgb[Palette.ColorCount]);
    if (outDir is not null)
    {
        Directory.CreateDirectory(outDir);
    }
    Console.WriteLine($"anm={name} frames={animation.Count} delta={delta}");
    for (int i = 0; i < animation.Count; i++)
    {
        ImageFile frame = animation.GetImage(i);
        Console.WriteLine($"  {i}: pos=({frame.X},{frame.Y}) " +
                          $"tam={frame.Width}x{frame.Height} modo=0x{frame.Mode:x2}");
        if (outDir is not null)
        {
            var screen = new Screen();
            frame.Draw(screen, 0);
            screen.SaveImage(Path.Combine(outDir, $"anm_{i:00}.png"), palette);
        }
    }
    return 0;
}

static int CutsceneCmd(string[] args)
{
    string gameDir = Arg(args, 1);
    char id = char.ToUpperInvariant(Arg(args, 2)[0]);
    string outDir = Arg(args, 3);
    int every = 500;
    int total = 20000;
    bool png = false;
    for (int i = 4; i < args.Length; i++)
    {
        if (args[i] == "--every" && i + 1 < args.Length)
        {
            every = int.Parse(args[++i]);
        }
        else if (args[i] == "--total" && i + 1 < args.Length)
        {
            total = int.Parse(args[++i]);
        }
        else if (args[i] == "--png")
        {
            png = true;
        }
    }

    Directory.CreateDirectory(outDir);
    var player = new CutscenePlayer(gameDir, id)
    {
        Log = message => Console.WriteLine(message),
    };
    string extension = png ? "png" : "ppm";
    int saved = 0;
    int nextSave = 0;
    for (int now = 0; now <= total && player.IsPlaying; now += 16)
    {
        player.Update(now);
        if (now < nextSave)
        {
            continue;
        }
        nextSave = now + every;
        Rgb[] colors = new Rgb[Palette.ColorCount];
        for (int c = 0; c < colors.Length; c++)
        {
            colors[c] = player.Color(c);
        }
        string file = Path.Combine(outDir, $"cut_{now:00000}.{extension}");
        player.Frame.SaveImage(file, Palette.FromColors(colors));
        int nonZero = 0;
        byte maxIndex = 0;
        foreach (byte pixel in player.Frame.Pixels)
        {
            if (pixel != 0)
            {
                nonZero++;
                maxIndex = Math.Max(maxIndex, pixel);
            }
        }
        Console.WriteLine($"  t={now} pixeles={nonZero} maxIdx={maxIndex} " +
                          $"pal0={colors[0]} pal5={colors[5]}");
        saved++;
    }
    Console.WriteLine($"cutscene {id}: {saved} fotogramas, " +
                      $"terminada={player.Finished}");
    return 0;
}

static int SfxCmd(string[] args)
{
    string gameDir = Arg(args, 1);
    string what = Arg(args, 2);
    string path;
    int id = 0;
    if (int.TryParse(what, out int parsed))
    {
        id = parsed;
        path = SfxCatalog.PathFor(gameDir, id) ?? "";
        if (path.Length == 0)
        {
            Console.Error.WriteLine($"sfx {id}: sin fichero en SOUND/");
            return 1;
        }
    }
    else
    {
        string name = what.Contains('.') ? what : what + ".sfx";
        path = Path.Combine(gameDir, "SOUND", name.ToUpperInvariant());
        if (!File.Exists(path))
        {
            path = Path.Combine(gameDir, "SOUND", name);
        }
        if (!File.Exists(path))
        {
            Console.Error.WriteLine($"no existe {path}");
            return 1;
        }
    }

    SfxFile sfx = SfxFile.Load(path);
    string bits = sfx.IsSixteenBit ? "16" : "8";
    Console.WriteLine($"sfx={Path.GetFileName(path)} id={id} " +
                      $"tam={sfx.Pcm.Length} pcm={bits}bits " +
                      $"rate={sfx.SampleRate} codec={sfx.Codec} " +
                      $"duracion={sfx.DurationMs}ms");
    if (args.Length > 3 && !args[3].StartsWith("--"))
    {
        File.WriteAllBytes(args[3], sfx.ToWave16());
        Console.WriteLine($"wav -> {args[3]}");
    }
    return 0;
}

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 2;
}
