namespace Darkseed.Core;

/// <summary>
/// Rutas del proyecto: la carpeta del juego (Original/cd/DARKSEED) y la raiz
/// del repositorio (la que contiene TMP/ y DOCUMENTS/).
/// </summary>
public static class ProjectPaths
{
    /// <summary>Localiza la raiz del repositorio subiendo desde una carpeta.</summary>
    public static string? FindRoot(string start)
    {
        var dir = new DirectoryInfo(Path.GetFullPath(start));
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "TMP")) &&
                Directory.Exists(Path.Combine(dir.FullName, "DOCUMENTS")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        return null;
    }

    /// <summary>
    /// Busca la carpeta de datos del juego a partir de <paramref name="start"/>
    /// (normalmente la carpeta del ejecutable del port). Recorre en anchura esa
    /// carpeta y sus subdirectorios hasta encontrar una carpeta <c>ROOM</c>; la
    /// base del juego es la carpeta **padre** de <c>ROOM</c>, donde cuelgan
    /// <c>TOS.EXE</c>, <c>TOSTEXT.BIN</c>, <c>ART</c>, <c>PICTURE</c>,
    /// <c>SOUND</c>, <c>SPEECH</c>... Si hay varias candidatas en el mismo
    /// nivel, gana la que ademas tenga <c>TOS.EXE</c>. Devuelve <c>null</c> si
    /// no aparece ninguna.
    /// </summary>
    public static string? FindGameDir(string start)
    {
        string root = Path.GetFullPath(start);
        if (!Directory.Exists(root))
        {
            return null;
        }

        const int maxDepth = 6;
        var level = new List<string> { root };
        for (int depth = 0; depth <= maxDepth && level.Count > 0; depth++)
        {
            string? fallback = null;
            var next = new List<string>();
            foreach (string dir in level)
            {
                if (Directory.Exists(Path.Combine(dir, "ROOM")))
                {
                    if (File.Exists(Path.Combine(dir, "TOS.EXE")))
                    {
                        return dir;
                    }
                    fallback ??= dir;
                }
                if (depth == maxDepth)
                {
                    continue;
                }
                try
                {
                    foreach (string child in Directory.EnumerateDirectories(dir))
                    {
                        var info = new DirectoryInfo(child);
                        if ((info.Attributes & FileAttributes.ReparsePoint) != 0 ||
                            info.Name.Equals("System Volume Information",
                                StringComparison.OrdinalIgnoreCase) ||
                            info.Name.Equals("$RECYCLE.BIN",
                                StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        next.Add(info.FullName);
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Carpetas ilegibles (permisos, enlaces rotos): se ignoran.
                }
            }
            if (fallback is not null)
            {
                return fallback;
            }
            level = next;
        }
        return null;
    }

    /// <summary>
    /// TOS.EXE del original. Se lee **siempre** de la carpeta de datos del
    /// juego (`Original\cd\DARKSEED` en desarrollo, `DarkseedOriginal` en la
    /// publicacion), que es donde esta en el CD. No se busca fuera de ella:
    /// el ejecutable no se ejecuta, solo se leen sus tablas.
    /// </summary>
    public static string Executable(string gameDir) =>
        Path.Combine(gameDir, "TOS.EXE");

    /// <summary>Carpeta TMP del proyecto (temporales y guardados).</summary>
    public static string Temp(string gameDir)
    {
        string? root = FindRoot(gameDir);
        return root is null
            ? Path.Combine(gameDir, "..", "..", "TMP")
            : Path.Combine(root, "TMP");
    }
}
