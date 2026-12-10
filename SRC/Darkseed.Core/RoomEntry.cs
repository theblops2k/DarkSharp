namespace Darkseed.Core;

/// <summary>
/// Animacion de llegada a una sala (`changeToRoom`, darkseed.cpp:1137-1187).
/// Si existe, sustituye a la tabla de areas: el original coloca al jugador en
/// las coordenadas fijas de la rama y arranca
/// `_player->loadAnimations(nsp)` + `setupOtherNspAnimation(hueco, tipo)`.
/// </summary>
public readonly record struct RoomArrival(
    string SpriteSet,
    int Type,
    int Slot,
    int? X = null,
    int? Y = null,
    int? RunCodeObject = null,
    int? RunCodeValue = null,
    int? Text = null,
    char Cutscene = '\0');

/// <summary>
/// Tabla de llegada por animacion de `DarkseedEngine::changeToRoom`
/// (darkseed.cpp:1137-1187). Es el `else if` que va justo antes de la rama
/// general de la tabla de areas (`darkseed.cpp:1188`), asi que cuando una
/// entrada coincide la tabla **no** se usa.
/// </summary>
public static class RoomEntry
{
    /// <summary>
    /// Devuelve la animacion de llegada para `room` viniendo de `previous`, o
    /// null si la sala se coloca con la tabla de areas. Las condiciones de
    /// estado (objectVar 57, 47, 51) se evaluan aqui.
    /// </summary>
    public static RoomArrival? Find(int room, int previous, GameState state)
    {
        if (room == 5 && previous == 6)
        {
            // Escaleras arriba (0x174,0x100).
            return new RoomArrival("stairs.nsp", 6, 2, 0x174, 0x100);
        }
        if (room == 6 && previous == 5)
        {
            // Escaleras abajo (0x19F,0x8C).
            return new RoomArrival("stairs.nsp", 7, 0, 0x19F, 0x8C);
        }
        if (room == 32 && previous == 13)
        {
            // Tobogan.
            return new RoomArrival("slide.nsp", 16, 0);
        }
        if (room == 10 && previous == 6)
        {
            // Bajar las escaleras de delante de la casa.
            return new RoomArrival("rm10strs.nsp", 54, 1);
        }
        if (room == 11 && previous == 15)
        {
            return new RoomArrival("rm11strs.nsp", 56, 1);
        }
        if (room == 46 && previous == 60 && state.ObjectVar(57) == 1)
        {
            // darkseed.cpp:1156-1160: texto 62 + cutscene 'E'.
            return new RoomArrival("", 0, 0, Text: 62, Cutscene: 'E');
        }
        if (room == 7 && previous == 38)
        {
            // Salir del espejo al mundo normal.
            bool armCode = state.ObjectVar(47) == 0 && state.Day == 3 &&
                           state.ObjectVar(51) == 1;
            return new RoomArrival("mirror.nsp", 28, 1,
                                   RunCodeObject: armCode ? 47 : null,
                                   RunCodeValue: armCode ? 2 : null);
        }
        if (room == 38 && previous == 7)
        {
            // Entrar en el espejo (mundo de Giger).
            return new RoomArrival("darkout.nsp", 42, 1);
        }
        if (room == 3 && previous == 2)
        {
            return new RoomArrival("rtladder.nsp", 13, 1);
        }
        if (room == 5 && previous == 61)
        {
            return new RoomArrival("ltladder.nsp", 11, 1);
        }
        if ((previous == 41 && room == 44) || (previous == 44 && room == 41))
        {
            // El beamer si usa la tabla de areas, pero sin el XOR 2 de la
            // direccion (darkseed.cpp:1176-1187).
            return new RoomArrival("beamer.nsp", 58, 1);
        }
        return null;
    }

    /// <summary>
    /// `darkseed.cpp:1176-1187`: el beamer coloca con la tabla pero usa
    /// `exit.direction` tal cual (las demas salas hacen `^ 2`).
    /// </summary>
    public static bool UsesRawDirection(int room, int previous) =>
        (previous == 41 && room == 44) || (previous == 44 && room == 41);
}
