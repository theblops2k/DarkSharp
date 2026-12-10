namespace Darkseed.Core;

/// <summary>
/// Mundo visual (humano o Giger). `FUN_1e10_2798` (1e10:2798) devuelve 1 para
/// las salas Giger y 0 para las humanas:
///   - humano: 0..37 y 61..65
///   - Giger:  38..60 y 66..
/// `FUN_1e10_28bf` (1e10:28bf) carga, solo cuando cambia el estado `0x5930`
/// (1 = humano, 2 = Giger), el trio completo:
///   Giger:  gframe.pic / gplayer.nsp / gbase.nsp
///   humano: cframe.pic / cplayer.nsp / cbase.nsp
/// Cadenas en 2e47:4666, 4672, 467f y 468a, 4696, 46a3.
/// </summary>
public static class WorldAssets
{
    /// <summary>`FUN_1e10_2798`: 1 = Giger, 0 = humano.</summary>
    public static bool IsGiger(int room) =>
        (room >= 0x26 && room <= 0x3C) || room > 0x41;

    /// <summary>Juego de sprites del jugador (`cplayer.nsp`/`gplayer.nsp`).</summary>
    public static string PlayerNsp(int room) =>
        IsGiger(room) ? "GPLAYER.NSP" : "CPLAYER.NSP";

    /// <summary>Juego de sprites del cursor e inventario (`cbase.nsp`/`gbase.nsp`).</summary>
    public static string BaseNsp(int room) =>
        IsGiger(room) ? "GBASE.NSP" : "CBASE.NSP";

    /// <summary>Marco de pantalla completa (`cframe.pic`/`gframe.pic`).</summary>
    public static string FramePic(int room) =>
        IsGiger(room) ? "GFRAME.PIC" : "CFRAME.PIC";
}
