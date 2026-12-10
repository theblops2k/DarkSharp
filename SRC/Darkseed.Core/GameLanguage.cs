namespace Darkseed.Core;

/// <summary>
/// Idioma de la version de los datos. El marcador fiable es el ancho de la
/// tabla de nombres de DGROUP dentro de `TOS.EXE`: 21 B en la inglesa y 34 B
/// en la espanola (`ObjectCatalog.DetectNameStride`, comprobado con
/// `TMP/tools/verify_dgroup_layout.py`). El disco solo trae EN y ES.
/// </summary>
public static class GameLanguage
{
    /// <summary>True si los datos son de la version espanola (TOSTEXT/TOS.EXE).</summary>
    public static bool IsSpanish(string gameDir)
    {
        try
        {
            string exe = ProjectPaths.Executable(gameDir);
            return File.Exists(exe) &&
                   ObjectCatalog.Load(exe).NameStride > ObjectCatalog.BaseNameStride;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            return false;
        }
    }
}
