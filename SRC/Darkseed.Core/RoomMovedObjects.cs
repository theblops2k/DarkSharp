namespace Darkseed.Core;

/// <summary>
/// Dibujo de los objetos movidos (`Room::runRoomObjects`, room.cpp:1135-1142).
/// Los objetos 0..41 con `moveObjectRoom[obj]` igual a la sala se pintan con el
/// sprite `obj` de CBASE/GBASE (`_baseSprites`), en la posicion
/// `moveObjectXY[obj]`, con tamano NATIVO y profundidad 255 (detras de todo).
///
/// La X se centra con el ancho ESCALADO por la Y del borde inferior:
///   escala = 51CC(ancho, alto, pos.y + alto)
///   x      = pos.x + ancho/2 - anchoEscalado/2
///   y      = pos.y
///
/// Es el mismo calculo que usa `FUN_1e10_6f46` para la caja del cursor
/// (`HotspotResolver`), pero alli se devuelve la caja y aqui solo se dibuja.
/// El caso real de ROOM06/ROOM10 son los paquetes 31..33 que deja
/// `leavePackage()`.
/// </summary>
public static class RoomMovedObjects
{
    /// <summary>`Objects::MAX_MOVED_OBJECTS`.</summary>
    public const int MaxMovedObjects = 42;

    /// <summary>
    /// Anade a la cola los objetos movidos de la sala. Devuelve cuantos se han
    /// encolado (los que no tienen sprite en CBASE/GBASE se saltan).
    /// </summary>
    public static int Add(
        DrawQueue queue, int roomId, GameState state, CursorSprites baseSet,
        int threshold = RoomScaling.SpriteYScalingThreshold)
    {
        int added = 0;
        for (int obj = 0; obj < MaxMovedObjects; obj++)
        {
            if (state.GetMoveObjectRoom(obj) != roomId || !baseSet.Has(obj))
            {
                continue;
            }
            Sprite sprite = baseSet.Get(obj);
            (int ox, int oy) = state.GetMoveObjectPosition(obj);
            (int scaledW, _) = RoomScaling.ScaledSize(
                roomId, oy + sprite.Height, sprite.Width, sprite.Height,
                threshold);
            int x = ox + sprite.Width / 2 - scaledW / 2;
            // Profundidad 255: detras de todos los objetos y del jugador.
            queue.Add(240 - 255, sprite, x, oy);
            added++;
        }
        return added;
    }
}
