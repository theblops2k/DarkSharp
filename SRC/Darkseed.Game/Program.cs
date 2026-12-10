using Darkseed.Core;

namespace Darkseed.Game;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Cualquier fallo queda en <carpeta del exe>\LogError.txt con la sala,
        // el estado del juego y los ultimos eventos (el exe es WinExe: no hay
        // consola donde verlo).
        ErrorLog.Install();
        // Instancia unica: si ya hay un Dark Seed en marcha, este proceso trae
        // su ventana al frente y sale sin abrir otra. --multi se salta el
        // control (pruebas que necesitan dos procesos a la vez).
        bool singleInstance = Array.IndexOf(args, "--multi") < 0;
        using Mutex? instance = singleInstance ? SingleInstance.Acquire() : null;
        if (singleInstance && instance is null)
        {
            bool activated = SingleInstance.ActivateExisting();
            LogToRay($"instancia unica: ya hay otra en marcha " +
                     $"ventana_al_frente={activated}");
            return;
        }
        try
        {
            Run(args);
        }
        catch (FileNotFoundException ex)
        {
            string message = $"falta fichero: {ex.FileName}";
            Console.Error.WriteLine(message);
            LogToRay(message);
            ErrorLog.Write("falta un fichero del juego", ex, message);
            Environment.ExitCode = 2;
            if (args.Length == 0)
            {
                NativeDialog.Error("Dark Seed (port C#)",
                    $"{message}\n\nDetalles en:\n{ErrorLog.FilePath}");
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"error inesperado: {ex}");
            if (!ErrorLog.WasLogged(ex))
            {
                ErrorLog.Write("error no controlado", ex);
            }
            Environment.ExitCode = 1;
            if (args.Length == 0)
            {
                NativeDialog.Error("Dark Seed (port C#)",
                    "Se ha producido un error inesperado. El juego se cerrara.\n\n" +
                    $"Detalles en:\n{ErrorLog.FilePath}\n\n" +
                    $"{ex.GetType().Name}: {ex.Message}");
            }
        }
    }

    private static void LogToRay(string message)
    {
        try
        {
            File.AppendAllText(
                Path.Combine(ProjectPaths.Temp(AppContext.BaseDirectory), "ray.log"),
                message + Environment.NewLine);
        }
        catch (IOException)
        {
            // El log es diagnostico: si no se puede escribir, no importa.
        }
    }

    [STAThread]
    private static void Run(string[] args)
    {
        // Sin argumentos (doble clic en darkseed.exe) los datos del juego se
        // buscan a partir de la carpeta del ejecutable: la base es la carpeta
        // padre de la primera ROOM que aparezca (ahi cuelgan TOS.EXE,
        // TOSTEXT.BIN, ART, PICTURE, SOUND, SPEECH...). Si no hay ninguna, se
        // mantiene el respaldo historico <carpeta del exe>\DarkseedOriginal.
        // Si se pasa una ruta, se usa esa (util para las herramientas y las
        // pruebas).
        string? explicitDir = args.Length > 0 && !args[0].StartsWith("--")
            ? args[0]
            : null;
        string defaultDir = Path.Combine(AppContext.BaseDirectory, "DarkseedOriginal");
        string? detectedDir = explicitDir is null
            ? ProjectPaths.FindGameDir(AppContext.BaseDirectory)
            : null;
        string gameDir = explicitDir ?? detectedDir ?? defaultDir;
        gameDir = Path.GetFullPath(gameDir);
        if (!Directory.Exists(gameDir))
        {
            string message = explicitDir is not null
                ? "No existe la carpeta del juego indicada:\n\n" + gameDir
                : "No se encuentra la copia del juego.\n\n" +
                  "Copie su contenido en una carpeta nueva dentro de esta ruta:\n\n" +
                  AppContext.BaseDirectory + "\n\n" +
                  "Al arrancar, el port localizará esa carpeta automáticamente.";
            Console.Error.WriteLine($"no existe el directorio del juego: {gameDir}");
            ErrorLog.Write("no existe el directorio del juego", $"ruta: {gameDir}");
            NativeDialog.Error("Dark Seed (port C#)", message);
            return;
        }
        if (explicitDir is null)
        {
            Console.WriteLine($"gameDir={gameDir}");
        }

        int room = explicitDir is not null && args.Length > 1 &&
                   int.TryParse(args[1], out int parsedRoom)
            ? parsedRoom
            : 0;
        int debugSfx = -1;
        int sfxArg = Array.IndexOf(args, "--sfx");
        if (sfxArg > 0 && sfxArg + 1 < args.Length)
        {
            debugSfx = int.Parse(args[sfxArg + 1]);
        }
        double debugFade = -1;
        int fadeArg = Array.IndexOf(args, "--fade");
        if (fadeArg > 0 && fadeArg + 1 < args.Length)
        {
            debugFade = double.Parse(args[fadeArg + 1],
                System.Globalization.CultureInfo.InvariantCulture);
        }
        int debugMusic = -1;
        int musicArg = Array.IndexOf(args, "--music");
        if (musicArg > 0 && musicArg + 1 < args.Length)
        {
            debugMusic = int.Parse(args[musicArg + 1]);
        }
        int debugText = -1;
        int textArg = Array.IndexOf(args, "--text");
        if (textArg > 0 && textArg + 1 < args.Length)
        {
            debugText = int.Parse(args[textArg + 1]);
        }
        string debugSequence = "";
        int seqArg = Array.IndexOf(args, "--seq");
        if (seqArg > 0 && seqArg + 1 < args.Length)
        {
            debugSequence = args[seqArg + 1];
        }
        char debugCutscene = '\0';
        int cutArg = Array.IndexOf(args, "--cutscene");
        if (cutArg > 0 && cutArg + 1 < args.Length && args[cutArg + 1].Length > 0)
        {
            debugCutscene = args[cutArg + 1][0];
        }
        bool debugIntro = Array.IndexOf(args, "--intro") >= 0;
        int[] debugTexts = [];
        int textsArg = Array.IndexOf(args, "--texts");
        if (textsArg > 0 && textsArg + 1 < args.Length)
        {
            debugTexts = args[textsArg + 1]
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToArray();
        }
        string debugSay = "";
        int sayArg = Array.IndexOf(args, "--say");
        if (sayArg > 0 && sayArg + 1 < args.Length)
        {
            debugSay = args[sayArg + 1];
        }
        int debugChangeRoom = -1;
        int changeArg = Array.IndexOf(args, "--change");
        if (changeArg > 0 && changeArg + 1 < args.Length)
        {
            debugChangeRoom = int.Parse(args[changeArg + 1]);
        }
        int debugTime = -1;
        int timeArg = Array.IndexOf(args, "--time");
        if (timeArg > 0 && timeArg + 1 < args.Length)
        {
            debugTime = int.Parse(args[timeArg + 1]);
        }
        int debugDay = -1;
        int dayArg = Array.IndexOf(args, "--day");
        if (dayArg > 0 && dayArg + 1 < args.Length)
        {
            debugDay = int.Parse(args[dayArg + 1]);
        }
        (int X, int Y)? debugPos = null;
        int posArg = Array.IndexOf(args, "--pos");
        if (posArg > 0 && posArg + 1 < args.Length)
        {
            string[] parts = args[posArg + 1].Split(',');
            if (parts.Length == 2 &&
                int.TryParse(parts[0], out int px) &&
                int.TryParse(parts[1], out int py))
            {
                debugPos = (px, py);
            }
        }
        var debugClicks = new List<(int X, int Y)>();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] != "--click")
            {
                continue;
            }
            string[] parts = args[i + 1].Split(',');
            if (parts.Length == 2 &&
                int.TryParse(parts[0], out int cx) &&
                int.TryParse(parts[1], out int cy))
            {
                debugClicks.Add((cx, cy));
            }
        }
        int[] debugShots = [];
        int shotsArg = Array.IndexOf(args, "--shots");
        if (shotsArg > 0 && shotsArg + 1 < args.Length)
        {
            debugShots = args[shotsArg + 1]
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToArray();
        }
        string debugSavSave = "";
        int savSaveArg = Array.IndexOf(args, "--sav-save");
        if (savSaveArg > 0 && savSaveArg + 1 < args.Length)
        {
            debugSavSave = args[savSaveArg + 1];
        }
        string debugSavLoad = "";
        int savLoadArg = Array.IndexOf(args, "--sav-load");
        if (savLoadArg > 0 && savLoadArg + 1 < args.Length)
        {
            debugSavLoad = args[savLoadArg + 1];
        }
        double debugExitMs = 0;
        int exitArg = Array.IndexOf(args, "--exit-ms");
        if (exitArg > 0 && exitArg + 1 < args.Length)
        {
            debugExitMs = double.Parse(args[exitArg + 1],
                System.Globalization.CultureInfo.InvariantCulture);
        }
        int debugMode = -1;
        int modeArg = Array.IndexOf(args, "--mode");
        if (modeArg > 0 && modeArg + 1 < args.Length)
        {
            debugMode = int.Parse(args[modeArg + 1]);
        }
        // --actions "modo:x,y;modo:x,y;..." para secuencias de acciones con
        // cambio de modo (mirar/mano) sobre el mismo objeto.
        var debugActions = new List<(int Mode, int X, int Y)>();
        int actionsArg = Array.IndexOf(args, "--actions");
        if (actionsArg > 0 && actionsArg + 1 < args.Length)
        {
            foreach (string entry in args[actionsArg + 1]
                         .Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] modeAndPoint = entry.Split(':');
                if (modeAndPoint.Length != 2)
                {
                    continue;
                }
                string[] point = modeAndPoint[1].Split(',');
                if (point.Length == 2 &&
                    int.TryParse(modeAndPoint[0], out int actionMode) &&
                    int.TryParse(point[0], out int actionX) &&
                    int.TryParse(point[1], out int actionY))
                {
                    debugActions.Add((actionMode, actionX, actionY));
                }
            }
        }
        // --save-exit: vuelca TMP/state.dat al cerrar (pruebas por tandas).
        bool debugSaveExit = Array.IndexOf(args, "--save-exit") >= 0;
        // --type "NOMBRE": teclea el nombre en el dialogo de guardar y pulsa
        // Enter; `--type` solo (o sin valor) pulsa Enter con el nombre vacio.
        // --confirm pulsa S/Y en la confirmacion de sobrescritura. Solo para
        // pruebas del menu.
        bool debugTypeSet = false;
        string debugType = "";
        int typeArg = Array.IndexOf(args, "--type");
        if (typeArg > 0)
        {
            debugTypeSet = true;
            if (typeArg + 1 < args.Length && !args[typeArg + 1].StartsWith("--"))
            {
                debugType = args[typeArg + 1];
            }
        }
        bool debugConfirm = Array.IndexOf(args, "--confirm") >= 0;
        // --play <fichero>: guion `modo x y` para encadenar acciones en una sola
        // sesion de pruebas; --fresh arranca partida nueva sin la intro.
        string debugPlay = "";
        int playArg = Array.IndexOf(args, "--play");
        if (playArg > 0 && playArg + 1 < args.Length)
        {
            debugPlay = args[playArg + 1];
        }
        bool debugFresh = Array.IndexOf(args, "--fresh") >= 0;
        // config.cfg (junto al .exe) fija Fullscreen y DebugRoom; las banderas
        // de CLI mandan sobre el archivo para que las pruebas sean estables.
        GameConfig config = GameConfig.Load();
        if (Array.IndexOf(args, "--windowed") >= 0)
        {
            config.Fullscreen = false;
        }
        if (Array.IndexOf(args, "--fullscreen") >= 0)
        {
            config.Fullscreen = true;
        }
        if (Array.IndexOf(args, "--debugroom") >= 0)
        {
            config.DebugRoom = true;
        }
        if (Array.IndexOf(args, "--nodebugroom") >= 0)
        {
            config.DebugRoom = false;
        }
        // Aspecto de pantalla completa: 4:3 (monitor original) o 640:350.
        if (Array.IndexOf(args, "--aspect43") >= 0)
        {
            config.CrtAspect = true;
        }
        if (Array.IndexOf(args, "--aspectpixel") >= 0)
        {
            config.CrtAspect = false;
        }
        Console.WriteLine($"config: fullscreen={config.Fullscreen} " +
                          $"debugRoom={config.DebugRoom} " +
                          $"aspect={(config.CrtAspect ? "4:3" : "640:350")} " +
                          $"newSaveStyle={config.NewSaveStyle}");
        // Si falta un dato del CD (20/21/22, 23/29/47/52) o revienta algo, lo
        // anota `Main` en LogError.txt y sale con codigo 2 (falta dato) o 1.
        new Game(gameDir, room, debugSfx, debugFade, debugMusic, debugText,
                 debugSequence, debugCutscene, debugIntro, debugTexts,
                 debugChangeRoom, debugClicks, debugPos, debugShots,
                 debugSavSave, debugSavLoad, debugExitMs, debugSay,
                 debugMode, debugActions, debugSaveExit, debugPlay,
                 debugFresh, config.Fullscreen, config.DebugRoom,
                 config.CrtAspect, debugType, debugTypeSet, debugConfirm,
                 config.NewSaveStyle, debugTime, debugDay).Run();
    }
}
