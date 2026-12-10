namespace Darkseed.Core;

/// <summary>
/// Modo de accion del cursor (original: `DAT_2e47_7da2`). Solo hay tres
/// modos seleccionables con el boton derecho; 19 y 27 son objetos de
/// inventario en la mano (palo y martillo). Ver `darkseed.h` de ScummVM
/// (`enum ActionMode`).
/// </summary>
public enum ActionMode : byte
{
    Pointer = 0,
    Hand = 2,
    Look = 3,
    UseStick = 19,
    UseHammer = 27,
}

/// <summary>
/// Sprites del cursor dentro de CBASE.NSP (Giger: GBASE.NSP). Coinciden con
/// `enum CursorType` de ScummVM y con los indices cargados por
/// `Cursor::setCursorType` (`_baseSprites.getSpriteAt(tipo)`).
/// </summary>
public enum CursorShape : byte
{
    Pointer = 0,
    Hand = 2,
    Look = 3,
    Hourglass = 91,
    Entrance = 92,
    PointingHand = 93,
    Exclamation = 94,
}

/// <summary>
/// Ciclo del boton derecho y realimentacion del cursor. El original
/// (`74b9`, lineas 674-685 de ScummVM) hace Look -> Pointer -> Hand -> Look;
/// el otro caso (modos de inventario o desconocidos) vuelve a Pointer.
/// </summary>
public static class CursorModes
{
    public static ActionMode Next(ActionMode mode) => mode switch
    {
        ActionMode.Look => ActionMode.Pointer,
        ActionMode.Pointer => ActionMode.Hand,
        ActionMode.Hand => ActionMode.Look,
        _ => ActionMode.Pointer,
    };

    /// <summary>Forma base del cursor para el modo (sin realimentacion).</summary>
    public static CursorShape BaseShape(ActionMode mode) => mode switch
    {
        ActionMode.Hand => CursorShape.Hand,
        ActionMode.Look => CursorShape.Look,
        _ => CursorShape.Pointer,
    };

    public static string Name(ActionMode mode) => mode switch
    {
        ActionMode.Pointer => "puntero",
        ActionMode.Hand => "mano",
        ActionMode.Look => "mirar",
        ActionMode.UseStick => "palo",
        ActionMode.UseHammer => "martillo",
        _ => $"modo{mode}",
    };

    /// <summary>Nombre de la forma para las trazas (`cursor forma=...`).</summary>
    public static string ShapeName(CursorShape shape) => shape switch
    {
        CursorShape.Pointer => "puntero",
        CursorShape.Hand => "mano",
        CursorShape.Look => "lupa",
        CursorShape.Hourglass => "reloj",
        CursorShape.Entrance => "entrada",
        CursorShape.PointingHand => "mano-senalando",
        CursorShape.Exclamation => "exclamacion",
        _ => $"forma{shape}",
    };
}
