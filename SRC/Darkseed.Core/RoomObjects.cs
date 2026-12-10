namespace Darkseed.Core;

/// <summary>
/// Objeto animado de sala (room.cpp:900-1134, `Room::_roomObj`). Sale de la
/// tabla de 30 entradas del propio ROOMnn.ROM, no de las reglas de carga.
/// </summary>
public sealed class RoomObject
{
    public required string SpriteSet { get; init; }

    /// <summary>`spriteNum`: registro del .OBT de ROOMnn.NSP.</summary>
    public required int Slot { get; init; }

    /// <summary>`objNum`: id de objeto para `updateRoomObj`.</summary>
    public required int ObjNum { get; init; }

    /// <summary>Esquina superior izquierda del sprite (`xOffset`, `yOffset`).</summary>
    public required int X { get; init; }
    public required int Y { get; init; }

    /// <summary>Caja de interaccion (`width`, `height` del ROM).</summary>
    public required int Width { get; init; }
    public required int Height { get; init; }

    public required ObjectMotion Motion { get; init; }
}

/// <summary>
/// Profundidad de los objetos de sala tipo 2 (room.cpp:1066-1117). El motor
/// original usa `240 - (yPos + alto)` solo en las salas de la lista; en el
/// resto los dibuja con 255 (detras del jugador y del resto de objetos).
/// La sala 25 y las escaleras de la 5 (tipo 7) van con 1 (delante de todo).
/// </summary>
public static class RoomDepths
{
    private static readonly HashSet<int> BottomDepthRooms =
    [
        5, 6, 7, 25, 26, 28, 32, 37, 38, 39, 44,
        57, 60, 63, 64, 65, 66, 67,
    ];

    /// <summary>Profundidad de un objeto tipo 2 cuyo borde inferior es `bottom`.</summary>
    public static int Type2(int roomId, int bottom, int slot = 0)
    {
        if (roomId == 25)
        {
            return 1;
        }
        if (roomId == 53)
        {
            return 255;
        }
        // room.cpp:1031-1041: la sala 58 usa borde inferior aunque no este en
        // la lista; room.cpp:1019-1030: en la 57 los sprites < 6 van a 255.
        if (roomId == 58)
        {
            return 240 - bottom;
        }
        if (roomId == 57 && slot < 6)
        {
            return 255;
        }
        // room.cpp:1005-1013: la sala 15 usa borde inferior (solo si o28==2).
        if (roomId == 15)
        {
            return 240 - bottom;
        }
        return BottomDepthRooms.Contains(roomId) ? 240 - bottom : 255;
    }

    /// <summary>
    /// Condicion de dibujado de room.cpp:1082-1102: los objetos de un solo
    /// frame solo se dibujan cuando el jugador se solapa en X (son oclusores
    /// delante del jugador; el resto del dibujo ya esta en el .PIC).
    /// </summary>
    public static bool ShouldDraw(
        int roomId, RoomObject obj, int spriteWidth,
        int playerX, int playerWidth, bool animationPlaying,
        int objectVar141, int objectVar79, int timeInSeconds,
        int objectVar28, int objectVar48, int previousRoom)
    {
        if (roomId == 25)
        {
            return true;
        }
        // room.cpp:1005-1013: sala 15 solo con objectVar[28] == 2.
        if (roomId == 15)
        {
            return objectVar28 == 2;
        }
        // room.cpp:1019-1030: sala 57, sprites < 6 solo al venir de la 54.
        if (roomId == 57 && obj.Slot < 6)
        {
            return previousRoom == 54;
        }
        // room.cpp:1031-1042: sala 58 solo con objectVar[48] == 0.
        if (roomId == 58)
        {
            return objectVar48 == 0;
        }
        if (roomId == 53 && objectVar79 == 3)
        {
            return false;
        }
        if (roomId == 64 && timeInSeconds >= 64801 &&
            obj.Slot != 3 && obj.Slot <= 13)
        {
            return false;
        }
        if (animationPlaying ||
            obj.Motion.Animation.NumFrames(obj.Slot) > 1)
        {
            return true;
        }

        int left = playerX - playerWidth / 2;
        int right = playerX + playerWidth / 2;
        if (roomId == 63)
        {
            left = playerX - 4;
            right = playerX + 4;
        }
        if (left <= obj.X + spriteWidth && obj.X <= right &&
            playerX <= obj.X + spriteWidth)
        {
            return true;
        }
        return objectVar141 is 6 or 12;
    }
}

/// <summary>
/// Construye los objetos animados de una sala desde la tabla de 30 entradas
/// del ROOMnn.ROM (`Room::load`, room.cpp:187-225). Los sprites son los de
/// `ROOMnn.NSP` (room.cpp:257) y el registro .OBT es `spriteNum`.
///
/// Importante: las reglas `load nsp:tipo:hueco` de FUN_1e10_74b9 **no** son
/// objetos de sala; son animaciones del jugador (mirror.nsp tipo 27,
/// stairs.nsp tipos 6/7, beamer.nsp tipo 57...). Meterlas aqui dibujaba, por
/// ejemplo, un segundo espejo estatico en la sala 7.
/// </summary>
public static class RoomObjects
{
    public static List<RoomObject> Build(
        int roomId, RoomDefinition room, string roomDirectory,
        IDictionary<string, ObjectAnimation> cache,
        string? baseName = null, int scaleX = 1000, int scaleY = 0)
    {
        var result = new List<RoomObject>();
        // room.cpp:559-564 (getRoomFilenameBase): 20 y 22 comparten room19.
        string stem = baseName ??
            (roomId is 20 or 22 ? "room19" : $"room{roomId}");
        string nsp = stem + ".NSP";
        if (!File.Exists(Path.Combine(roomDirectory, nsp)))
        {
            return result;
        }
        if (!cache.TryGetValue(stem, out ObjectAnimation? animation))
        {
            animation = ObjectAnimation.Load(roomDirectory, stem);
            cache[stem] = animation;
        }

        foreach (RoomConnector entry in room.Connectors)
        {
            // type 2 = sprite animado de la sala; 0 = hotspot, 1 = punto de
            // caminata, 4 = puerta, 0xFF = consumido, 1000 = vacio.
            if (entry.Type != RoomConnector.TypeObject)
            {
                continue;
            }
            // spriteNum es el registro del .OBT (20 ranuras). Un valor fuera
            // de rango no se puede animar: se ignora en vez de romper la sala.
            if (entry.Id < 0 || entry.Id >= animation.TotalAnims)
            {
                continue;
            }
            result.Add(new RoomObject
            {
                SpriteSet = nsp,
                Slot = entry.Id,
                ObjNum = entry.Dest,
                X = entry.X,
                Y = entry.Y,
                Width = entry.W,
                Height = entry.H,
                // 1e10_6e0b: el paso del path se escala con la tabla 0x3145
                // de la sala (escalaY = 0 en todas: paths horizontales).
                Motion = new ObjectMotion(
                    animation, entry.Id, entry.X, entry.Y, scaleX, scaleY),
            });
        }
        return result;
    }
}
