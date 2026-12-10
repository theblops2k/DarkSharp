namespace Darkseed.Core;

/// <summary>
/// Tabla de efectos de sonido de la version CD (sound.cpp: sfxCDFilenameTbl).
/// El indice es el valor que llevan los scripts en <c>playSfx(id)</c>.
/// Los indices 43 (tick) y 44 (tock) son solo de la version floppy y el motor
/// original no los reproduce en la version CD.
/// </summary>
public static class SfxCatalog
{
    private static readonly string[] Names =
    [
        "",                  // 0: no usado
        "opendoor.sfx",      // 1
        "showers2.sfx",      // 2
        "razzsysb.sfx",      // 3
        "medicine.sfx",      // 4
        "pop.sfx",           // 5
        "pickupit.sfx",      // 6
        "rockener.sfx",      // 7
        "pullleve.sfx",      // 8
        "starship.sfx",      // 9
        "podwrith.sfx",      // 10
        "starterc.sfx",      // 11
        "sigils.sfx",        // 12
        "tombdoor.sfx",      // 13
        "digging.sfx",       // 14
        "opendoor.sfx",      // 15
        "carstart.sfx",      // 16
        "makehamm.sfx",      // 17
        "picklock.sfx",      // 18
        "impaled.sfx",       // 19
        "evilbeas.sfx",      // 20
        "laser.sfx",         // 21
        "knock.sfx",         // 22
        "bubblesi.sfx",      // 23
        "phone.sfx",         // 24
        "softphon.sfx",      // 25
        "pulsar.sfx",        // 26
        "doorbell.sfx",      // 27
        "mirrorsm.sfx",      // 28
        "softdoor.sfx",      // 29
        "electroc.sfx",      // 30
        "medicine.sfx",      // 31
        "pourings.sfx",      // 32
        "tuneinra.sfx",      // 33
        "opendoor.sfx",      // 34
        "showers1.sfx",      // 35
        "yo.sfx",            // 36
        "showers2.sfx",      // 37
        "popii.sfx",         // 38
        "carhorn.sfx",       // 39
        "yo.sfx",            // 40
        "secretdo.sfx",      // 41
        "opendoor.sfx",      // 42
        "tick.sfx",          // 43: solo floppy
        "tock.sfx",          // 44: solo floppy
        "chime.sfx",         // 45
        "softchim.sfx",      // 46
        "shakeurn.sfx",      // 47
        "beaming.sfx",       // 48
    ];

    public static int Count => Names.Length;

    /// <summary>Nombre del fichero .SFX (vacio si el id no es valido).</summary>
    public static string Name(int id) =>
        id > 0 && id < Names.Length ? Names[id] : "";

    /// <summary>
    /// Sound::playSfx de la version CD: solo id 1..48 salvo 43/44, y si ya
    /// suena un efecto no se solapa (isPlayingSfx).
    /// </summary>
    public static bool IsPlayableOnCd(int id) =>
        id > 0 && id < 49 && id != 43 && id != 44;

    /// <summary>Ruta completa del .SFX dentro del directorio del juego.</summary>
    public static string? PathFor(string gameDir, int id)
    {
        string name = Name(id);
        if (name.Length == 0)
        {
            return null;
        }
        string path = Path.Combine(gameDir, "SOUND", name.ToUpperInvariant());
        if (!File.Exists(path))
        {
            path = Path.Combine(gameDir, "SOUND", name);
        }
        return File.Exists(path) ? path : null;
    }
}
