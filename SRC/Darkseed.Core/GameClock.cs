namespace Darkseed.Core;

/// <summary>Tipo de evento producido por un tick del reloj del juego.</summary>
public enum GameClockEventKind
{
    /// <summary>Campanada de hora en punto (`darkseed.cpp:278-287`).</summary>
    HourChime,

    /// <summary>Timbre de la puerta del paquete (`darkseed.cpp:2512-2531`).</summary>
    Doorbell,

    /// <summary>`leavePackage()`: el paquete ya esta en el porche.</summary>
    PackageLeft,
}

/// <summary>Evento del reloj; `Sfx` es 0 cuando no hay sonido asociado.</summary>
public readonly record struct GameClockEvent(GameClockEventKind Kind, int Sfx);

/// <summary>
/// Reloj del juego (`darkseed.cpp:238-249`). `_fttime` va en medios segundos y
/// avanza +4 en el mundo humano y +9 en Giger por cada bloque de 10.4 Hz;
/// despues `_currentTimeInSeconds = _fttime / 2`. El original reajusta
/// `_fttime` a `_currentTimeInSeconds * 2` cuando no coinciden, lo que descarta
/// la fraccion de medio segundo del mundo Giger: se replica tal cual.
///
/// En el mismo bloque se activa el paquete de las 10:00 (`o140`) y se procesa
/// su timbre/entrega (`darkseed.cpp:226-232`, `2512-2540`, `2576-2585`). La
/// campanada de cada hora solo suena en las salas 0..9, 61 y 62; en la 7 usa
/// el sfx 45 y en el resto el 46.
/// </summary>
public sealed class GameClock
{
    /// <summary>`_fttime` (medios segundos).</summary>
    public int Fttime { get; set; }

    /// <summary>Hora (segundos) del tick anterior, para diagnosticos.</summary>
    public int PreviousTime { get; private set; }

    /// <summary>
    /// Avanza un bloque de logica y devuelve los eventos que el motor debe
    /// presentar (mensajes/sonidos). No toca nada fuera de <paramref name="state"/>.
    /// </summary>
    public List<GameClockEvent> Tick(GameState state, int roomId)
    {
        var events = new List<GameClockEvent>(2);
        PreviousTime = state.TimeInSeconds;

        // darkseed.cpp:238-249.
        if (state.TimeInSeconds * 2 != Fttime)
        {
            Fttime = state.TimeInSeconds * 2;
        }
        Fttime += WorldAssets.IsGiger(roomId) ? 9 : 4;
        state.TimeInSeconds = Fttime / 2;

        // darkseed.cpp:227-231: paquete de las 10:00 (dias 1, 2 con o6 y 3
        // con o29). El original lo comprueba antes de avanzar; como el reloj
        // cae exacto en 36000, comprobarlo despues da el mismo resultado.
        if (state.TimeInSeconds is > 35999 and < 36005 &&
            (state.Day == 1 ||
             (state.Day == 2 && state.ObjectVar(6) != 0) ||
             (state.Day == 3 && state.ObjectVar(29) != 0)))
        {
            state.SetObjectRunningCode(140, 1);
        }

        // darkseed.cpp:250-252: a las 11:00 del dia 2 se limpia o62 salvo en
        // la sala 34 (parte del mismo bloque horario).
        if ((state.TimeInSeconds == 46800 || state.TimeInSeconds == 46801) &&
            state.Day == 2 && roomId != 34)
        {
            state.SetObjectVar(62, 0);
        }

        // darkseed.cpp:256-258: a las 18:00 del dia 1 desaparece el whisky de
        // la tienda (objeto 7 a la sala 253).
        if (state.Day == 1 && state.TimeInSeconds == 64800 && roomId != 16)
        {
            state.SetMoveObjectRoom(7, 253);
        }

        // darkseed.cpp:2512-2542 (handleInput): timbre y entrega del paquete.
        if (state.GetObjectRunningCode(140) != 0)
        {
            if (roomId < 10 || roomId is 61 or 62)
            {
                switch (state.TimeInSeconds - 36000)
                {
                    case 120:
                    case 121:
                    case 420:
                    case 421:
                    case 720:
                    case 721:
                        events.Add(new GameClockEvent(
                            GameClockEventKind.Doorbell, roomId == 6 ? 27 : 29));
                        break;
                    case 900:
                    case 901:
                        LeavePackage(state, roomId);
                        events.Add(new GameClockEvent(GameClockEventKind.PackageLeft, 0));
                        break;
                }
            }
            if (state.TimeInSeconds - 36000 > 901 &&
                state.GetObjectRunningCode(140) != 0)
            {
                LeavePackage(state, roomId);
                events.Add(new GameClockEvent(GameClockEventKind.PackageLeft, 0));
            }
        }

        // darkseed.cpp:278-287: campanada en punto (salvo en Giger).
        if ((roomId < 10 || roomId is 61 or 62) &&
            state.TimeInSeconds % 3600 == 0)
        {
            events.Add(new GameClockEvent(
                GameClockEventKind.HourChime, roomId == 7 ? 45 : 46));
        }

        return events;
    }

    /// <summary>`DarkseedEngine::leavePackage` (darkseed.cpp:2576-2588).</summary>
    private static void LeavePackage(GameState state, int roomId)
    {
        int packageObjNum = state.Day + 30;
        int xPos = state.Day * 10 + 299;
        state.SetMoveObjectPosition(packageObjNum, xPos, 191);
        state.SetMoveObjectRoom(packageObjNum, roomId == 10 ? 99 : 10);
        state.SetObjectRunningCode(140, 0);
    }
}
