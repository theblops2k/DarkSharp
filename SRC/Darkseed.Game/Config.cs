namespace Darkseed.Game;

/// <summary>
/// Opciones de arranque de <c>config.cfg</c> (junto al ejecutable). El archivo
/// se crea con los valores por defecto si no existe; las claves son
/// <c>Fullscreen</c>, <c>DebugRoom</c> y <c>Aspect</c>. Las dos primeras
/// aceptan T/F (también true/false, yes/no y 1/0); <c>Aspect</c> acepta
/// <c>4:3</c> o <c>640:350</c>. Sin distinguir mayúsculas.
/// </summary>
internal sealed class GameConfig
{
    public const string FileName = "config.cfg";

    /// <summary>T = arrancar a pantalla completa; F = modo ventana.</summary>
    public bool Fullscreen { get; set; } = true;

    /// <summary>T = mostrar ROOMXX arriba a la izquierda; F = ocultarlo.</summary>
    public bool DebugRoom { get; set; }

    /// <summary>
    /// T = pantalla completa con la relación de aspecto del monitor original
    /// (640x350 en un 4:3, píxel no cuadrado, bandas a los lados);
    /// F = píxel cuadrado (640:350, se ve achatada respecto al original).
    /// </summary>
    public bool CrtAspect { get; set; } = true;

    /// <summary>
    /// F = menú guardar/cargar clásico del original (por defecto);
    /// T = menú alternativo por ranuras, sin teclear el nombre.
    /// </summary>
    public bool NewSaveStyle { get; set; }

    public static GameConfig Load(string? baseDir = null)
    {
        var config = new GameConfig();
        string path = Path.Combine(baseDir ?? AppContext.BaseDirectory, FileName);
        try
        {
            if (!File.Exists(path))
            {
                config.WriteDefault(path);
                return config;
            }
            bool sawNewStyle = false;
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] is '#' or ';')
                {
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }
                string key = line[..eq].Trim();
                string rawValue = line[(eq + 1)..].Trim();
                bool isNewStyle = key.Equals("NewSaveGameStyle",
                                             StringComparison.OrdinalIgnoreCase);
                if (isNewStyle)
                {
                    sawNewStyle = true;
                }
                if (key.Equals("Aspect", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseAspect(rawValue, out bool crt))
                    {
                        config.CrtAspect = crt;
                    }
                    continue;
                }
                if (!TryParseFlag(rawValue, out bool value))
                {
                    continue;
                }
                if (key.Equals("Fullscreen", StringComparison.OrdinalIgnoreCase))
                {
                    config.Fullscreen = value;
                }
                else if (key.Equals("DebugRoom", StringComparison.OrdinalIgnoreCase))
                {
                    config.DebugRoom = value;
                }
                else if (isNewStyle)
                {
                    config.NewSaveStyle = value;
                }
            }
            if (!sawNewStyle)
            {
                AppendKey(path, NewSaveStyleBlock);
            }
        }
        catch (Exception ex)
        {
            // Un config.cfg ilegible no debe impedir jugar: se usan los valores
            // por defecto y queda la traza en el log de errores.
            Console.Error.WriteLine($"config.cfg: {ex.Message}");
            ErrorLog.Write("config.cfg ilegible", ex.ToString());
        }
        return config;
    }

    /// <summary>
    /// Añade al final de un `config.cfg` ya existente las claves nuevas que
    /// falten, sin reescribir ni reordenar lo que haya puesto el usuario.
    /// </summary>
    private static void AppendKey(string path, string block)
    {
        try
        {
            File.AppendAllText(path, Environment.NewLine + block);
            Console.WriteLine("config.cfg: añadida NewSaveGameStyle=F");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(
                $"config.cfg: no se pudo añadir NewSaveGameStyle ({ex.Message})");
        }
    }

    private void WriteDefault(string path)
    {
        try
        {
            File.WriteAllText(path, DefaultText);
            Console.WriteLine($"config.cfg creado: {path}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"config.cfg: no se pudo crear ({ex.Message})");
        }
    }

    public const string DefaultText = """
# Dark Seed (port C#) - configuracion
# Valores: T = si, F = no (tambien true/false, yes/no, 1/0)

# Fullscreen=T (T/F)
#   T = arranca con la pantalla full screen
#   F = arranca en modo ventana
Fullscreen=T

# DebugRoom=F (T/F)
#   T = muestra el texto ROOMXX en la parte superior izquierda
#   F = oculta el texto ROOMXX arriba a la izquierda
DebugRoom=F

# Aspect=4:3 (4:3 / 640:350)
#   El original era 640x350 en un monitor 4:3: el pixel no era cuadrado y la
#   imagen se estiraba 1,371 en vertical. En un monitor 16:9 eso deja bandas
#   negras a los lados.
#   4:3     = como el monitor original (recomendado)
#   640:350 = pixel cuadrado, la imagen se ve achatada respecto al original
Aspect=4:3

# NewSaveGameStyle=F (T/F)
#   F = menu guardar/cargar clasico del original (por defecto)
#   T = menu alternativo por ranuras, sin escribir el nombre del guardado
NewSaveGameStyle=F
""";

    /// <summary>Bloque que se añade a un `config.cfg` antiguo sin la clave.</summary>
    public const string NewSaveStyleBlock = """
# NewSaveGameStyle=F (T/F)
#   F = menu guardar/cargar clasico del original (por defecto)
#   T = menu alternativo por ranuras, sin escribir el nombre del guardado
NewSaveGameStyle=F
""";

    /// <summary>
    /// <c>Aspect</c>: <c>4:3</c> (monitor original, píxel no cuadrado) o
    /// <c>640:350</c> (píxel cuadrado). También acepta T/F.
    /// </summary>
    private static bool TryParseAspect(string text, out bool crt)
    {
        switch (text.ToUpperInvariant().Replace(" ", ""))
        {
            case "4:3":
            case "4X3":
            case "4/3":
            case "43":
            case "CRT":
            case "T":
            case "TRUE":
            case "YES":
            case "1":
                crt = true;
                return true;
            case "640:350":
            case "640X350":
            case "PIXEL":
            case "SQUARE":
            case "F":
            case "FALSE":
            case "NO":
            case "0":
                crt = false;
                return true;
            default:
                crt = true;
                return false;
        }
    }

    private static bool TryParseFlag(string text, out bool value)
    {
        switch (text.ToUpperInvariant())
        {
            case "T":
            case "TRUE":
            case "YES":
            case "1":
                value = true;
                return true;
            case "F":
            case "FALSE":
            case "NO":
            case "0":
                value = false;
                return true;
            default:
                value = false;
                return false;
        }
    }
}
