namespace Darkseed.Core;

/// <summary>
/// Baul movible de ROOM61 (atico). No esta en la tabla de objetos del ROM como
/// type 2: el original lo dibuja a mano en `Room::drawTrunk`
/// (room.cpp:1353-1393) con el sprite **0** (cerrado) o **1** (abierto) de
/// `ROOM61.NSP`, y mueve sus dos hotspots con `updateRoomObj`:
///
///   objeto 42 = cerradura del baul  -> (x+20, y+34, 6, 8)
///   objeto 22 = asa del baul        -> (x+60, y+46, 12, 8)
///
/// La posicion depende de `objectVar[22]` (empujones con la animacion 18):
///
///   o22 0 -> (460,132)   1 -> (458,127)   2 -> (451,117)   >=3 -> (410,98)
///
/// El sprite abierto se elige con `objectVar[42]` 1..3 (room.cpp:1372-1376).
/// Se escala con umbral 211 (no el 240 de la velocidad de caminata) y se dibuja
/// con prioridad 254: detras del jugador, por delante de los sprites 255.
/// </summary>
public static class RoomTrunk
{
    public const int RoomId = 0x3D;
    public const int Priority = 254;
    public const int ScalingThreshold = 211;

    /// <summary>Posicion (esquina superior izquierda) del baul segun `o22`.</summary>
    public static (int X, int Y) Position(int objectVar22) => objectVar22 switch
    {
        0 => (460, 132),
        1 => (458, 127),
        2 => (451, 117),
        _ => (410, 98),
    };

    /// <summary>`spriteIdx = o42 in 1..3 ? 1 : 0` (room.cpp:1372-1376).</summary>
    public static int SpriteIndex(int objectVar42) =>
        objectVar42 is 1 or 2 or 3 ? 1 : 0;

    /// <summary>
    /// Encola el baul escalado. Devuelve 0 si la sala no es la 61, no hay NSP
    /// o el sprite no existe.
    /// </summary>
    public static int AddDraw(
        DrawQueue queue, int roomId, SpriteSet? set,
        int objectVar22, int objectVar42)
    {
        if (roomId != RoomId || set is null)
        {
            return 0;
        }
        int index = SpriteIndex(objectVar42);
        if (index < 0 || index >= set.Sprites.Length)
        {
            return 0;
        }
        Sprite sprite = set.Sprites[index];
        if (sprite.Width <= 0 || sprite.Height <= 0)
        {
            return 0;
        }
        (int x, int y) = Position(objectVar22);
        // room.cpp:1379-1381: umbral 211 mientras se calcula el tamano del
        // baul; despues se restaura 240.
        (int width, int height) = RoomScaling.ScaledSize(
            roomId, y + sprite.Height, sprite.Width, sprite.Height,
            ScalingThreshold);
        int drawY = y + sprite.Height - height;
        queue.AddSized(240 - Priority, sprite, x, drawY, width, height);
        return 1;
    }

    /// <summary>
    /// `Room::updateRoomObj` para los dos hotspots del baul (room.cpp:1329-1351
    /// y 1382-1383): busca el conector type 0 con ese `objNum`; si no existe,
    /// reutiliza el primer hueco (`type > 10`, es decir 1000) de la tabla.
    /// Se llama en cada frame como `drawTrunk`, asi que sigue al baul cuando
    /// lo empujan (o22 cambia).
    /// </summary>
    public static void UpdateHotspots(RoomDefinition room, int roomId,
                                      int objectVar22)
    {
        if (roomId != RoomId)
        {
            return;
        }
        (int x, int y) = Position(objectVar22);
        Update(room, 42, x + 20, y + 34, 6, 8);
        Update(room, 22, x + 60, y + 46, 12, 8);
    }

    private static void Update(RoomDefinition room, int objNum,
                               int x, int y, int width, int height)
    {
        for (int i = 0; i < room.Connectors.Length; i++)
        {
            RoomConnector connector = room.Connectors[i];
            if (connector.Type == RoomConnector.TypeHotspot &&
                connector.Dest == objNum)
            {
                room.Connectors[i] = connector with
                {
                    X = (ushort)x, Y = (ushort)y,
                    W = (ushort)width, H = (ushort)height,
                };
                return;
            }
        }
        for (int i = 0; i < room.Connectors.Length; i++)
        {
            RoomConnector connector = room.Connectors[i];
            if (connector.Type > 10)
            {
                room.Connectors[i] = connector with
                {
                    Type = RoomConnector.TypeHotspot,
                    Dest = (ushort)objNum,
                    X = (ushort)x, Y = (ushort)y,
                    W = (ushort)width, H = (ushort)height,
                };
                return;
            }
        }
    }
}
