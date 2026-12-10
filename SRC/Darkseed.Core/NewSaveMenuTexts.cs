namespace Darkseed.Core;

/// <summary>
/// Textos del menú alternativo de guardar/cargar (`NewSaveGameDialog`,
/// activado con `NewSaveGameStyle=T`). Solo usa caracteres presentes en
/// TOSFONT.NSP (A-Z, 0-9, espacio, '.', ':', '?'), por eso no lleva tildes ni
/// signos de apertura. La versión se deduce del catálogo, igual que el menú
/// clásico.
/// </summary>
public sealed class NewSaveMenuTexts
{
    public string Brand { get; private init; } = "";
    public string Load { get; private init; } = "";
    public string Save { get; private init; } = "";
    public string Resume { get; private init; } = "";
    public string Quit { get; private init; } = "";
    public string SoundOn { get; private init; } = "";
    public string SoundOff { get; private init; } = "";
    public string LoadTitle { get; private init; } = "";
    public string SaveTitle { get; private init; } = "";
    public string Slot { get; private init; } = "";
    public string Empty { get; private init; } = "";
    public string NoSaves { get; private init; } = "";
    public string OverwriteTitle { get; private init; } = "";
    public string OverwriteBody { get; private init; } = "";
    public string QuitTitle { get; private init; } = "";
    public string QuitBody { get; private init; } = "";
    public string Yes { get; private init; } = "";
    public string No { get; private init; } = "";
    public string Saved { get; private init; } = "";
    public string SaveFailed { get; private init; } = "";
    public string LoadFailed { get; private init; } = "";
    public string Previous { get; private init; } = "";
    public string Next { get; private init; } = "";
    public string Page { get; private init; } = "";
    public string Of { get; private init; } = "";
    public string Hint { get; private init; } = "";
    public string Day { get; private init; } = "";
    public string Game { get; private init; } = "";
    public string Real { get; private init; } = "";
    public string Saves { get; private init; } = "";
    public string Slots { get; private init; } = "";
    public string EmptyHint { get; private init; } = "";

    public static NewSaveMenuTexts English { get; } = new()
    {
        Brand = "DARK SEED",
        Load = "LOAD",
        Save = "SAVE",
        Resume = "RESUME",
        Quit = "QUIT",
        SoundOn = "SOUND: ON",
        SoundOff = "SOUND: OFF",
        LoadTitle = "LOAD GAME",
        SaveTitle = "SAVE GAME",
        Slot = "SLOT",
        Empty = "EMPTY",
        NoSaves = "NO SAVED GAMES",
        OverwriteTitle = "OVERWRITE SAVE?",
        OverwriteBody = "THIS SLOT ALREADY HAS A GAME.",
        QuitTitle = "QUIT GAME?",
        QuitBody = "RETURN TO DESKTOP?",
        Yes = "YES",
        No = "NO",
        Saved = "GAME SAVED",
        SaveFailed = "COULD NOT SAVE",
        LoadFailed = "COULD NOT LOAD",
        Previous = "PREVIOUS",
        Next = "NEXT",
        Page = "PAGE",
        Of = "OF",
        Hint = "CLICK: CHOOSE  ESC: BACK",
        Day = "DAY",
        Game = "GAME",
        Real = "REAL",
        Saves = "SAVES",
        Slots = "SLOTS",
        EmptyHint = "CLICK TO SAVE",
    };

    public static NewSaveMenuTexts Spanish { get; } = new()
    {
        Brand = "DARK SEED",
        Load = "CARGAR",
        Save = "GUARDAR",
        Resume = "SEGUIR",
        Quit = "SALIR",
        SoundOn = "SONIDO: SI",
        SoundOff = "SONIDO: NO",
        LoadTitle = "CARGAR PARTIDA",
        SaveTitle = "GUARDAR PARTIDA",
        Slot = "RANURA",
        Empty = "VACIA",
        NoSaves = "NO HAY PARTIDAS GUARDADAS",
        OverwriteTitle = "SOBRESCRIBIR PARTIDA?",
        OverwriteBody = "LA RANURA YA TIENE UNA PARTIDA.",
        QuitTitle = "SALIR DEL JUEGO?",
        QuitBody = "VOLVER AL ESCRITORIO?",
        Yes = "SI",
        No = "NO",
        Saved = "PARTIDA GUARDADA",
        SaveFailed = "NO SE PUDO GUARDAR",
        LoadFailed = "NO SE PUDO CARGAR",
        Previous = "ANTERIOR",
        Next = "SIGUIENTE",
        Page = "PAGINA",
        Of = "DE",
        Hint = "CLIC: ELEGIR  ESC: VOLVER",
        Day = "DIA",
        Game = "JUEGO",
        Real = "REAL",
        Saves = "PARTIDAS",
        Slots = "RANURAS",
        EmptyHint = "CLIC PARA GUARDAR",
    };

    public static NewSaveMenuTexts For(bool spanish) => spanish ? Spanish : English;
}
