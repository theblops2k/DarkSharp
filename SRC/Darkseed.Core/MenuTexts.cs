namespace Darkseed.Core;

/// <summary>
/// Textos del menu del icono 4 (`FUN_14f2_59c5`). No salen de TOSTEXT.BIN: el
/// original los lleva en el segmento de datos de TOS.EXE (0x40db..0x4180 en la
/// version inglesa y 0x4aca..0x4b77 en la espanola). Se conservan tal cual,
/// incluido el typo "SEQUIR" de la version espanola. "Save cancelled." no se
/// tradujo en el original.
/// </summary>
public sealed class MenuTexts
{
    public string Load { get; private init; } = "";
    public string Save { get; private init; } = "";
    public string Sounds { get; private init; } = "";
    public string Silent { get; private init; } = "";
    public string Resume { get; private init; } = "";
    public string Quit { get; private init; } = "";
    public string More { get; private init; } = "";
    public string Exit { get; private init; } = "";
    public string NoFiles { get; private init; } = "";
    public string NowLoading { get; private init; } = "";
    public string NowSaving { get; private init; } = "";
    public string SaveCancelled { get; private init; } = "";

    public static MenuTexts English { get; } = new()
    {
        Load = "Load",
        Save = "Save",
        Sounds = "Sounds",
        Silent = "Silent",
        Resume = "Resume",
        Quit = "Quit",
        More = "More",
        Exit = "Exit",
        NoFiles = "No files",
        NowLoading = "Now loading ",
        NowSaving = "Now saving ",
        SaveCancelled = "Save cancelled.",
    };

    public static MenuTexts Spanish { get; } = new()
    {
        Load = "CARGAR",
        Save = "GRABAR",
        Sounds = "SONIDO",
        Silent = "SIN SON",
        Resume = "SEQUIR",
        Quit = "SALIR",
        More = "Mas",
        Exit = "Salir",
        NoFiles = "NO HAY FICHEROS",
        NowLoading = "CARGANDO ",
        NowSaving = "GRABANDO ",
        SaveCancelled = "Save cancelled.",
    };

    public static MenuTexts For(bool spanish) => spanish ? Spanish : English;
}
