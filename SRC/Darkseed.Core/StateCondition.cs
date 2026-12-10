namespace Darkseed.Core;

/// <summary>
/// Valores de ejecucion del original que no forman parte del estado guardado:
/// la posicion del raton (77F6/77F8, copiada a 6F18/6F1A) y el modo de accion
/// (7DA2). Se pasan a <see cref="StateCondition.Holds"/> cuando la regla los
/// necesita (p. ej. el destino de caminata del id 35 en ROOM61).
/// </summary>
public readonly record struct RuleRuntime(
    int CursorX, int CursorY, ActionMode Mode, bool AutoWalkingToBed = false);

/// <summary>
/// Condicion de estado de una regla: flag, operador y valor. Los flags
/// especiales "story" (reloj de 32 bits 73D2/73D4 > 0xFD20 = 64800 s, o sea
/// despues de las 18:00: texto 936) y "intro" (5C22 != 0) se resuelven aqui.
///
/// Los demas flags aceptan dos formas:
///   - `oNN` = `_objectVar[NN]` (base real DS:0x7DC4);
///   - direccion DS de la variable (`7DF0` = o22, `7E60` = o78...), que se
///     traduce con <see cref="GameState.CanonicalFlagName"/>;
///   - valores de ejecucion: `7DA2` (modo de accion), `77F6`/`77F8` (raton)
///     y `autoBed` (`_player->_isAutoWalkingToBed`, darkseed.cpp:754).
/// </summary>
public static class StateCondition
{
    public static bool Holds(string? flag, string? op, int? value, GameState state,
                             RuleRuntime runtime = default)
    {
        if (flag is null || op is null)
        {
            return true;
        }

        int actual = flag.ToLowerInvariant() switch
        {
            // 74b9:368: (73D4 != 0 || 73D2 > 0xFD20), el reloj de 32 bits en
            // segundos. 0xFD20 = 64800 s = 18:00 (texto 936: "cierra a las seis").
            "story" => state.TimeInSeconds > 64800 ? 1 : 0,
            "intro" => state.IntroPending ? 1 : 0,
            // 74b9:7a2f/7a6e (modo 0x13/0x1b) y 74b9:7944-7957 (reloj de
            // ROOM61): 7DA2 es el modo de accion y 77F6/77F8 el raton.
            "7da2" => (int)runtime.Mode,
            "77f6" => runtime.CursorX,
            "77f8" => runtime.CursorY,
            // darkseed.cpp:754: la animacion de bajar las escaleras de ROOM10
            // solo se reproduce si el jugador NO camina solo hacia la cama.
            "autobed" => runtime.AutoWalkingToBed ? 1 : 0,
            _ => state.Flags.GetValueOrDefault(GameState.CanonicalFlagName(flag)),
        };
        int expected = value ?? 0;

        return op switch
        {
            "=" => actual == expected,
            "!=" => actual != expected,
            "<" => actual < expected,
            ">" => actual > expected,
            "<=" => actual <= expected,
            ">=" => actual >= expected,
            _ => true,
        };
    }
}
