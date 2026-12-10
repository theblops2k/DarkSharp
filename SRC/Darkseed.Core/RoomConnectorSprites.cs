namespace Darkseed.Core;

/// <summary>
/// Dibujo de los conectores tipo 1/3 (`Room::runRoomObjects`, room.cpp:905-939).
///
/// No son objetos del NSP de la sala: el sprite sale de `_baseSprites`
/// (CBASE.NSP en el mundo humano, GBASE.NSP en el de Giger) y su indice es
/// `connector.Id`. El ROM guarda en `X`/`Y` el punto de apoyo inferior
/// izquierdo de la caja de activacion, no la esquina del sprite:
///
///   escala  = si la sala es 15/16, tamano nativo; si no,
///             calculateScaledSpriteDimensions(w, h, y + h)  (room.cpp:833-841)
///   xPos    = w/2 + X - scaledW/2   (salvo los sprites 7 y 36..40)
///   yPos    = (Y + h) - scaledH
///
/// y se dibuja con el tamano NATIVO del sprite (255 de profundidad; detras de
/// todo), no con el escalado: el original usa `_scaledSpriteWidth/Height` solo
/// para colocar el sprite. La excepcion son los guantes (sprite 14), que se
/// dibujan escalados y solo con `objectVar[86] != 0`.
///
/// El caso real de ROOM02 es la cuerda: `conn[7] type=1 dest=23 id=23
/// box=(227,174,73,21)` con CBASE 23 (73x21). Con la escala de la sala 2 en
/// y=195 (785) queda en (235,179) con el tamano nativo 73x21.
/// </summary>
public static class RoomConnectorSprites
{
    /// <summary>Sprites que NO se centran con el ancho escalado (room.cpp:915).</summary>
    private static readonly HashSet<int> NotCentered = [7, 36, 37, 38, 39, 40];

    private const int GlovesSprite = 14;
    /// <summary>`addSpriteToDrawList(..., 255, ...)`: detras de todo.</summary>
    private const int StaticDepth = 255;

    /// <summary>
    /// Anade a la cola los conectores tipo 1/3 de la sala. Devuelve cuantos
    /// sprites se han encolado (los guantes sin `objectVar[86]` no cuentan).
    /// </summary>
    public static int Add(
        DrawQueue queue, int roomId, RoomDefinition room,
        CursorSprites baseSet, int objectVar86,
        int threshold = RoomScaling.SpriteYScalingThreshold)
    {
        int added = 0;
        foreach (RoomConnector connector in room.Connectors)
        {
            if (connector.Type != RoomConnector.TypeWalk &&
                connector.Type != RoomConnector.TypeWalkAlias)
            {
                continue;
            }
            int index = connector.Id;
            if (!baseSet.Has(index))
            {
                continue;
            }
            Sprite sprite = baseSet.Get(index);
            int scaledW, scaledH;
            if (roomId is 15 or 16)
            {
                // room.cpp:909-911: estas dos salas no escalan el sprite.
                scaledW = sprite.Width;
                scaledH = sprite.Height;
            }
            else
            {
                (scaledW, scaledH) = RoomScaling.ScaledSize(
                    roomId, connector.Y + sprite.Height,
                    sprite.Width, sprite.Height, threshold);
            }
            int x = NotCentered.Contains(index)
                ? connector.X
                : sprite.Width / 2 + connector.X - scaledW / 2;
            int y = connector.Y + sprite.Height - scaledH;
            if (index == GlovesSprite)
            {
                // room.cpp:918-928: los guantes solo con objectVar[86] y con la
                // profundidad por borde inferior (se ordenan con el jugador).
                // El original pasa la profundidad `240 - (Y + alto)`; la clave
                // de la cola es `240 - profundidad`, asi que aqui vale `Y+alto`
                // (igual que la Y del jugador, con la que se ordenan).
                if (objectVar86 == 0)
                {
                    continue;
                }
                queue.AddSized(
                    connector.Y + sprite.Height, sprite, x, y,
                    scaledW, scaledH);
            }
            else
            {
                queue.Add(240 - StaticDepth, sprite, x, y);
            }
            added++;
        }
        return added;
    }
}
