namespace Darkseed.Core;

/// <summary>Musica de fondo de una sala (sound.h: MusicId).</summary>
public enum MusicId
{
    None = 0,
    Lab,
    Victory,
    Cemetery,
    Leech,
    Ext,
    Quiet,
    Package,
    Dth,
    Library,
    Radio,
    Outdoor,
    Town,
}

/// <summary>Musica de una secuencia concreta (sound.h: StartMusicId).</summary>
public enum StartMusicId
{
    Credits = 0,
    Alien,
    Implant,
    Launch,
    Night2,
    Night3,
    Book,
    Doll,
}

/// <summary>
/// Tablas de musica de SOUND/ (sound.cpp). La version CD usa ficheros .MID
/// estandar (SMF); la de disquete usaba .SBR/.SIT del motor AdLib, que aqui no
/// se reproduce porque el port trabaja sobre el CD.
/// </summary>
public static class MusicCatalog
{
    /// <summary>musicDosCDFilenameTbl: indice = MusicId - 1.</summary>
    private static readonly string[] CdNames =
    [
        "lab.mid",        // Lab
        "victory.mid",    // Victory
        "cemetery.mid",   // Cemetery
        "leech.mid",      // Leech
        "exterior.mid",   // Ext
        "passtime.mid",   // Quiet
        "mirrorst.mid",   // Package
        "dth.mid",        // Dth
        "lib_moz.mid",    // Library
        "carradio.mid",   // Radio
        "greenwal.mid",   // Outdoor
        "walktown.mid",   // Town
    ];

    /// <summary>musicDosFloppyFilenameTbl (sin extension .sbr).</summary>
    private static readonly string[] FloppyNames =
    [
        "lab1", "victory1", "cemetry1", "leech1", "ext1", "quiet",
        "package", "dth", "library", "radio", "outdoor", "town",
    ];

    /// <summary>startMusicDosCDFilenameTbl.</summary>
    private static readonly string[] StartCdNames =
    [
        "openingt.mid",   // Credits
        "alienmou.mid",   // Alien
        "mindfuck.mid",   // Implant
        "spaceshi.mid",   // Launch
        "mindfuck.mid",   // Night2
        "zombie.mid",     // Night3
        "booktran.mid",   // Book
        "babydoll.mid",   // Doll
    ];

    /// <summary>startMusicDosFloppyFilenameTbl (sin extension).</summary>
    private static readonly string[] StartFloppyNames =
    [
        "credits", "alien", "implant", "launch",
        "night2", "night3", "book", "doll",
    ];

    /// <summary>roomMusicIdTbl de room.cpp (salas 0..68).</summary>
    private static readonly MusicId[] RoomMusic =
    [
        MusicId.Quiet,   MusicId.Quiet,   MusicId.Quiet,   MusicId.Quiet,
        MusicId.Quiet,   MusicId.Quiet,   MusicId.Quiet,   MusicId.Quiet,
        MusicId.Quiet,   MusicId.Quiet,   MusicId.Outdoor, MusicId.Town,
        MusicId.Town,    MusicId.Quiet,   MusicId.Cemetery, MusicId.Town,
        MusicId.Radio,   MusicId.Library, MusicId.Library, MusicId.Library,
        MusicId.Library, MusicId.Library, MusicId.Library, MusicId.None,
        MusicId.Cemetery, MusicId.Cemetery, MusicId.Cemetery, MusicId.Cemetery,
        MusicId.Library, MusicId.None,    MusicId.Town,    MusicId.Outdoor,
        MusicId.Outdoor, MusicId.Outdoor, MusicId.None,    MusicId.Cemetery,
        MusicId.Cemetery, MusicId.Cemetery, MusicId.Lab,   MusicId.Lab,
        MusicId.Lab,     MusicId.Lab,     MusicId.Lab,     MusicId.Lab,
        MusicId.Lab,     MusicId.Lab,     MusicId.Ext,     MusicId.None,
        MusicId.Ext,     MusicId.Leech,   MusicId.Leech,   MusicId.Leech,
        MusicId.None,    MusicId.Ext,     MusicId.Ext,     MusicId.Ext,
        MusicId.Leech,   MusicId.Lab,     MusicId.Lab,     MusicId.Lab,
        MusicId.Lab,     MusicId.Quiet,   MusicId.Quiet,   MusicId.Outdoor,
        MusicId.Town,    MusicId.Outdoor, MusicId.Ext,     MusicId.Ext,
        MusicId.Ext,
    ];

    /// <summary>Room::getMusicIdForRoom.</summary>
    public static MusicId RoomMusicFor(int roomNumber) =>
        roomNumber >= 0 && roomNumber < RoomMusic.Length
            ? RoomMusic[roomNumber]
            : MusicId.None;

    /// <summary>Nombre de fichero .MID de una musica de sala (CD).</summary>
    public static string? CdName(MusicId music)
    {
        int index = (int)music - 1;
        return index >= 0 && index < CdNames.Length ? CdNames[index] : null;
    }

    /// <summary>Nombre de fichero .SBR de una musica de sala (disquete).</summary>
    public static string? FloppyName(MusicId music)
    {
        int index = (int)music - 1;
        return index >= 0 && index < FloppyNames.Length
            ? FloppyNames[index] + ".sbr"
            : null;
    }

    /// <summary>Nombre de fichero .MID de una musica de secuencia (CD).</summary>
    public static string? CdName(StartMusicId music) =>
        StartCdNames[(int)music];

    /// <summary>Nombre de fichero .SBR de una musica de secuencia (disquete).</summary>
    public static string? FloppyName(StartMusicId music) =>
        StartFloppyNames[(int)music] + ".sbr";

    /// <summary>
    /// Sound::playMusic(MusicId, loop = true): la musica de sala suena en
    /// bucle; la de las secuencias (StartMusicId) solo una vez.
    /// </summary>
    public static bool Loops(MusicId music) => true;

    public static bool Loops(StartMusicId music) => false;

    /// <summary>Ruta del .MID dentro de SOUND/ (mayusculas del CD).</summary>
    public static string? PathFor(string gameDir, MusicId music) =>
        PathForName(gameDir, CdName(music));

    public static string? PathFor(string gameDir, StartMusicId music) =>
        PathForName(gameDir, CdName(music));

    private static string? PathForName(string gameDir, string? name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }
        string upper = Path.Combine(gameDir, "SOUND", name.ToUpperInvariant());
        if (File.Exists(upper))
        {
            return upper;
        }
        string lower = Path.Combine(gameDir, "SOUND", name);
        return File.Exists(lower) ? lower : null;
    }
}
