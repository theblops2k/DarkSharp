using System.Reflection;
using System.Text;

namespace Darkseed.Game;

/// <summary>
/// Log de errores junto al ejecutable (`&lt;carpeta del exe&gt;\LogError.txt`).
/// `darkseed.exe` es WinExe (sin consola), así que hasta ahora una excepción se
/// perdía: solo `LogError.txt` la deja por escrito para que el jugador pueda
/// mandarla. Se instala al principio de `Program.Main` y cubre:
/// <list type="bullet">
/// <item>el `catch` de `Main` (falta un fichero del juego, error inesperado);</item>
/// <item>`AppDomain.CurrentDomain.UnhandledException` y
///   `TaskScheduler.UnobservedTaskException`;</item>
/// <item>los fallos de guardado/carga de partidas y de `state.dat`.</item>
/// </list>
/// No se escribe nada si la sesión termina bien. Si la carpeta del exe es de
/// solo lectura se usa `%TEMP%\DarkseedLogError.txt` como respaldo.
/// </summary>
internal static class ErrorLog
{
    /// <summary>Nombre del fichero (en la carpeta del ejecutable).</summary>
    public const string FileName = "LogError.txt";

    private const long MaxBytes = 1024 * 1024;
    private static readonly object Sync = new();
    private static string _path = Path.Combine(AppContext.BaseDirectory, FileName);
    private static Exception? _lastLogged;

    /// <summary>
    /// Foto del estado del juego (sala, jugador, modo, día, últimos eventos…)
    /// que se escribe en cada entrada. La instala `Game`; nunca debe lanzar.
    /// </summary>
    public static Func<string?>? Context { get; set; }

    /// <summary>Ruta real del log (puede ser la de respaldo en %TEMP%).</summary>
    public static string FilePath
    {
        get
        {
            lock (Sync)
            {
                return _path;
            }
        }
    }

    /// <summary>¿Ya se anotó esta misma excepción? (evita entradas duplicadas).</summary>
    public static bool WasLogged(Exception? error) =>
        error is not null && ReferenceEquals(_lastLogged, error);

    /// <summary>Engancha las excepciones que no pasan por el `catch` de `Main`.</summary>
    public static void Install()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Write("excepción no controlada", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Write("excepción en una tarea no observada", e.Exception);
            e.SetObserved();
        };
    }

    /// <summary>
    /// Anota una excepción con su contexto y la pila completa. `detail` es una
    /// línea extra (por ejemplo, la ruta del fichero que falta).
    /// </summary>
    public static void Write(string context, Exception? error, string? detail = null)
    {
        var text = new StringBuilder();
        text.AppendLine(new string('=', 76));
        text.AppendLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  ERROR");
        text.AppendLine($"contexto: {context}");
        if (!string.IsNullOrEmpty(detail))
        {
            text.AppendLine($"detalle: {detail}");
        }
        text.AppendLine($"ejecutable: {Environment.ProcessPath}");
        text.AppendLine($"version: {Version()}");
        text.AppendLine($"sistema: {Environment.OSVersion} ({Environment.Version})");
        string[] command = Environment.GetCommandLineArgs();
        text.AppendLine("argumentos: " +
            (command.Length > 1 ? string.Join(' ', command.Skip(1)) : "(ninguno)"));
        string? contextText = null;
        try
        {
            contextText = Context?.Invoke();
        }
        catch (Exception snapshotError)
        {
            contextText = $"estado del juego no disponible: {snapshotError.Message}";
        }
        if (!string.IsNullOrWhiteSpace(contextText))
        {
            text.AppendLine("estado del juego:");
            text.AppendLine(contextText);
        }
        if (error is not null)
        {
            text.AppendLine(error.ToString());
        }
        lock (Sync)
        {
            _lastLogged = error;
        }
        Append(text.ToString());
    }

    /// <summary>Anota un error sin excepción (por ejemplo, una ruta que no existe).</summary>
    public static void Write(string context, string message) =>
        Write(context, null, message);

    private static void Append(string text)
    {
        lock (Sync)
        {
            if (AppendTo(_path, text))
            {
                return;
            }
            // Carpeta del exe de solo lectura: se usa %TEMP%.
            string fallback = Path.Combine(Path.GetTempPath(),
                                           "DarkseedLogError.txt");
            if (fallback != _path && AppendTo(fallback, text))
            {
                _path = fallback;
            }
        }
    }

    private static bool AppendTo(string path, string text)
    {
        try
        {
            Rotate(path);
            bool exists = File.Exists(path) && new FileInfo(path).Length > 0;
            File.AppendAllText(path, (exists ? Environment.NewLine : "") + text);
            return true;
        }
        catch (Exception error) when (
            error is IOException or UnauthorizedAccessException or
            NotSupportedException or System.Security.SecurityException or
            ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Si el log crece demasiado se conserva una copia y se empieza otro.</summary>
    private static void Rotate(string path)
    {
        if (!File.Exists(path) || new FileInfo(path).Length < MaxBytes)
        {
            return;
        }
        string old = path + ".old";
        File.Move(path, old, overwrite: true);
    }

    private static string Version()
    {
        Assembly? assembly = Assembly.GetEntryAssembly();
        string version = assembly?.GetName().Version?.ToString() ?? "?";
        return $"{assembly?.GetName().Name ?? "darkseed"} {version}";
    }
}
