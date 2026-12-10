namespace Darkseed.Core;

/// <summary>
/// Resultado de `FUN_1e10_735f`. `Index` es el indice devuelto por el motor
/// (indice de conector, salvo en los objetos movidos, donde es el numero de
/// objeto). `ObjectNumber` es el valor que se pasa a `FUN_14F2_4FD9`: el
/// campo `Dest` del conector o, si el objeto vino de `6f46`, el indice.
/// </summary>
public readonly record struct HotspotHit(
    int Index, RoomConnector? Connector, int ObjectNumber, ushort Type, bool Moved);

/// <summary>
/// Objeto bajo el cursor (FUN_1e10_735f = 7220 -> 6f46 -> 708d). Se resuelve
/// siempre en ese orden y gana la primera pasada que encuentra algo:
///
///   1. `FUN_1e10_7220`  conectores tipo 1/3 (`walk`): la caja es (X,Y) con el
///      tamaño real del sprite `Id` en la tabla runtime 0x8FCA/0x91C4, que es
///      la de **CBASE/GBASE** (no el NSP de la sala; ver `TriggerAt`).
///   2. `FUN_1e10_6f46`  objetos movidos: 5..41 con `moveObjectRoom[obj]` igual
///      a la sala; caja centrada en `moveObjectX` y apoyada en
///      `moveObjectY + alto`, escalada por 51CC (objeto 22 usa los sprites 0/1
///      de la sala segun objectVar[5]).
///   3. `FUN_1e10_708d`  conectores tipo 0 (hotspots) con su caja W/H.
///
/// En las tres, la caja del cursor no es un punto: ocupa (x,y) a
/// (x+anchoCursor, y+altoCursor). El sprite del cursor es el que se esta
/// dibujando; en modo mirar siempre es el 0x5E (94).
///
/// `767A` (¿hay conector activo?) queda representado por devolver `null`: el
/// motor pone `767A = 0` al principio de cada pasada y solo sigue con la
/// siguiente pasada si no encontro nada. Las condiciones que lo anulan se
/// traducen a `continue`.
/// </summary>
public static class HotspotResolver
{
    /// <summary>Sprite del cursor en modo mirar (`5CEC` se sustituye por 0x5E).</summary>
    public const int LookCursorSprite = 0x5E;

    /// <summary>Primer y ultimo objeto de la tabla de movidos (6f46).</summary>
    public const int FirstMovedObject = 5;
    public const int LastMovedObject = 0x29;

    /// <summary>Objeto 22 (22): sus sprites salen de los dos primeros de la sala.</summary>
    public const int LocationObject = 0x16;

    // Ids de objeto con condiciones propias (7220/708d).
    public const int ObjectGloves = 0x0E;   // 14
    public const int ObjectKey = 0x19;      // 25
    public const int ObjectDoorA = 0x3B;    // 59
    public const int ObjectDoorB = 0x4E;    // 78
    public const int ObjectHammerSpot = 0x74; // 116

    /// <summary>Variable de objeto (`objectVar[i]`, base DS:0x7DC4).</summary>
    private static int Var(GameState state, int i) => state.ObjectVar(i);

    /// <summary>
    /// Resuelve el objeto bajo el cursor. `cursor` es el indice de sprite del
    /// cursor que se esta dibujando; en modo mirar se ignora y se usa
    /// <see cref="LookCursorSprite"/> como hace 7220/708d.
    /// </summary>
    /// <param name="roomSpriteSize">
    /// Tamaño del sprite `i` del NSP de la sala (0x78A0/0x7CC0); solo lo usa el
    /// objeto 22 de `6f46`.
    /// </param>
    /// <param name="baseSpriteSize">
    /// Tamaño del sprite `i` de CBASE/GBASE (0x8FCA/0x91C4): caja de los tipos
    /// 1/3 y de los objetos movidos.
    /// </param>
    /// <param name="isRemoved">
    /// Objetos ya retirados de la sala (`x<obj>`): guarda del port para el
    /// objeto cogido en la misma sesion de sala. `735f` no la tiene; el
    /// original desactiva el conector al recargar (`FUN_14f2_166e`).
    /// </param>
    public static HotspotHit? Resolve(
        RoomDefinition room, int roomId, GameState state,
        int cursorX, int cursorY, int cursorWidth, int cursorHeight,
        ActionMode mode,
        Func<int, (int W, int H)>? roomSpriteSize = null,
        Func<int, (int W, int H)>? baseSpriteSize = null,
        Func<int, bool>? isRemoved = null,
        bool includeMovedObjects = true)
    {
        // ---- 1) FUN_1e10_7220: conectores tipo 1/3 ------------------------
        for (int i = 0; i < room.Connectors.Length; i++)
        {
            RoomConnector connector = room.Connectors[i];
            if (connector.Type is not RoomConnector.TypeWalk and
                not RoomConnector.TypeWalkAlias)
            {
                continue;
            }
            // 7220:23-32: la caja del objeto sale de 0x8FCA/0x91C4[id], la
            // tabla de CBASE/GBASE (no el NSP de la sala).
            (int sw, int sh) = baseSpriteSize?.Invoke(connector.Id) ?? (0, 0);
            if (!Overlaps(cursorX, cursorY, cursorWidth, cursorHeight,
                          connector.X, connector.Y, sw, sh))
            {
                continue;
            }
            // 7220:36-43: las llaves (25) solo se cogen con o80 >= 3.
            if (connector.Dest == ObjectKey && Var(state, 80) < 3)
            {
                continue;
            }
            // 7220:44-47: los guantes (14) no se devuelven con el guantero
            // cerrado.
            if (connector.Dest == ObjectGloves && cursorY > 0x28 &&
                Var(state, 86) == 0)
            {
                continue;
            }
            return new HotspotHit(i, connector, connector.Dest,
                                  connector.Type, false);
        }

        // ---- 2) FUN_1e10_6f46: objetos movidos ---------------------------
        if (includeMovedObjects)
        {
            for (int obj = FirstMovedObject; obj <= LastMovedObject; obj++)
            {
                if (state.GetMoveObjectRoom(obj) != roomId)
                {
                    continue;
                }
                (int W, int H) size = obj == LocationObject
                    // 6f46:31-35: el objeto 22 usa locationSprites[o5 != 0].
                    ? roomSpriteSize?.Invoke(Var(state, 5) != 0 ? 1 : 0) ?? (0, 0)
                    : baseSpriteSize?.Invoke(obj) ?? (0, 0);
                int sw = size.W;
                int sh = size.H;
                if (sw <= 0 || sh <= 0)
                {
                    continue;
                }
                (int ox, int oy) = state.GetMoveObjectPosition(obj);
                (int dw, int dh) = RoomScaling.ScaledSize(roomId, oy, sw, sh);
                int left = ox + sw / 2 - dw / 2;
                int top = oy + sh - dh;
                if (Overlaps(cursorX, cursorY, cursorWidth, cursorHeight,
                             left, top, dw, dh))
                {
                    return new HotspotHit(obj, null, obj,
                                          RoomConnector.TypeObject, true);
                }
            }
        }

        // ---- 3) FUN_1e10_708d: conectores tipo 0 (hotspots) --------------
        return ResolveStatic(room, state, cursorX, cursorY, cursorWidth,
                             cursorHeight, mode, isRemoved);
    }

    /// <summary>
    /// Solo la pasada de `FUN_1e10_708d` (conectores tipo 0), sin 7220 ni
    /// 6f46. La usa `FUN_1e10_0611` para decidir el sprite del cursor: el
    /// original llama a 708d, no a 735f, asi que un conector de paseo o un
    /// objeto movido bajo el cursor no tapan la salida (0611:6d9).
    /// </summary>
    public static HotspotHit? ResolveStatic(
        RoomDefinition room, GameState state,
        int cursorX, int cursorY, int cursorWidth, int cursorHeight,
        ActionMode mode, Func<int, bool>? isRemoved = null)
    {
        for (int i = 0; i < room.Connectors.Length; i++)
        {
            RoomConnector connector = room.Connectors[i];
            if (connector.Type != RoomConnector.TypeHotspot)
            {
                continue;
            }
            if (!Overlaps(cursorX, cursorY, cursorWidth, cursorHeight,
                          connector.X, connector.Y, connector.W, connector.H))
            {
                continue;
            }
            if (isRemoved?.Invoke(connector.Dest) == true)
            {
                continue;
            }

            // 708d:32-37: en modo puntero solo las salidas (obj < 6); con un
            // modo de accion, solo los objetos (obj > 5).
            bool hit = mode == ActionMode.Pointer
                ? connector.Dest < 6
                : connector.Dest > 5;

            // 708d:38-46: las dos puertas de la casa exigen o34 == 1.
            if (connector.Dest is ObjectDoorA or ObjectDoorB)
            {
                hit = Var(state, 34) == 1;
            }
            // 708d:47-54: la llave (25) con o80 >= 2.
            if (hit && connector.Dest == ObjectKey)
            {
                hit = Var(state, 80) >= 2;
            }
            // 708d:55-58: el sitio del martillo (0x74) solo en modo 0x13.
            if (hit && connector.Dest == ObjectHammerSpot)
            {
                hit = (int)mode == 0x13;
            }
            if (hit)
            {
                return new HotspotHit(i, connector, connector.Dest,
                                      connector.Type, false);
            }
        }
        return null;
    }

    /// <summary>
    /// Solape de la caja del cursor con la del objeto, tal como lo prueban
    /// 7220:23-32 y 708d:22-31 (`X <= cursor + tamañoCursor` y
    /// `cursor <= X + tamañoObjeto`).
    /// </summary>
    private static bool Overlaps(int cursorX, int cursorY, int cursorWidth,
                                 int cursorHeight, int x, int y, int w, int h) =>
        x <= cursorX + cursorWidth && cursorX <= x + w &&
        y <= cursorY + cursorHeight && cursorY <= y + h;
}
