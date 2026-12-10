using System.Text;

namespace Darkseed.Core;

public readonly record struct RoomArea(
    ushort X, ushort Y, ushort W, ushort H, ushort Room, byte Flags);

/// <summary>
/// Conector de ROOMnn.ROM (14 B). `Dest` es el enlace/objeto; `Flags` se
/// parsea pero el motor original no lo lee en ningun sitio (en las puertas
/// suele repetir `Dest`; ROOM6[10] y ROOM64[4] son las excepciones con
/// Flags=0); `Id` es el indice de sprite/objeto (tablas 0x8FCA/0x91C4) o el
/// slot animado en type 2.
/// </summary>
public readonly record struct RoomConnector(
    ushort Type, ushort Dest, ushort X, ushort Y, ushort W, ushort H,
    byte Flags, byte Id)
{
    public const ushort TypeHotspot = 0;
    public const ushort TypeWalk = 1;
    public const ushort TypeObject = 2;
    /// <summary>Tipo 3: alias de TypeWalk en FUN_1e10_7220; no aparece en los ROM.</summary>
    public const ushort TypeWalkAlias = 3;
    public const ushort TypeTransition = 4;
    public const ushort TypeEmpty = 1000;
    public const ushort TypeConsumed = 0xFF;
    /// <summary>Id maximo de la tabla de sprites/objetos (0x29).</summary>
    public const int MaxSpriteId = 0x29;
}

/// <summary>ROOMnn.ROM: 1187 bytes (3 nombres 8.3, 8 areas, mapa 640, 30 conectores).</summary>
public sealed class RoomDefinition
{
    public const int Size = 1187;
    public const int RoomX = 69;
    public const int RoomY = 40;
    public const int RoomW = 501;
    public const int RoomH = 200;

    public string SpriteSetName { get; private init; } = "";
    public string PictureName { get; private init; } = "";
    public string PaletteName { get; private init; } = "";
    public RoomArea[] Areas { get; } = new RoomArea[8];
    public byte[] Map { get; } = new byte[16 * 40];
    public RoomConnector[] Connectors { get; } = new RoomConnector[30];

    /// <summary>
    /// Nodos de paseo extraidos de los conectores tipo 1 con dest 0 durante el
    /// parseo (FUN_1e10_1f41 lineas 122-140). El original los guarda aparte en
    /// 0x5CFC/0x5D14 y marca el conector como 0xFF.
    /// </summary>
    public List<(int X, int Y)> WalkNodes { get; } = new();

    private RoomDefinition()
    {
    }

    public static RoomDefinition Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < Size)
        {
            throw new InvalidDataException($"ROM truncado: {data.Length} < {Size}");
        }

        var room = new RoomDefinition
        {
            SpriteSetName = Name(data.Slice(0, 13)),
            PictureName = Name(data.Slice(13, 13)),
            PaletteName = Name(data.Slice(26, 13)),
        };

        int o = 39;
        for (int i = 0; i < 8; i++)
        {
            // room.cpp:173 / 1e10_1f41:51-53: la Y de un area nunca pasa de
            // 233 (0xE9), aunque el ROM la guarde mas alta.
            int areaY = Be16(data, o + 2);
            if (areaY > 0xE9)
            {
                areaY = 0xE9;
            }
            room.Areas[i] = new RoomArea(
                Be16(data, o), (ushort)areaY, Be16(data, o + 4),
                Be16(data, o + 6), Be16(data, o + 8), data[o + 10]);
            o += 11;
        }

        data.Slice(o, 640).CopyTo(room.Map);
        o += 640;

        for (int i = 0; i < 30; i++)
        {
            ushort type = Be16(data, o);
            ushort dest = Be16(data, o + 2);
            ushort x = Be16(data, o + 4);
            ushort y = Be16(data, o + 6);
            ushort w = Be16(data, o + 8);
            ushort h = Be16(data, o + 10);
            byte flags = data[o + 12];
            byte id = data[o + 13];

            // FUN_1e10_1f41 lineas 115-121: si el id no cabe en la tabla de
            // sprites/objetos (0x8FCA/0x91C4), el conector se degrada a un
            // hotspot fijo de 20x20. Afecta a ROOM0[1], ROOM55[0] y ROOM57[0].
            if (id > RoomConnector.MaxSpriteId &&
                type is not RoomConnector.TypeHotspot and not RoomConnector.TypeEmpty)
            {
                type = RoomConnector.TypeHotspot;
                w = 0x14;
                h = 0x14;
            }

            // FUN_1e10_1f41 lineas 122-140: type 1 + dest 0 es un nodo de
            // paseo, no un conector activo. Se guarda aparte (x 0x4B..0x235,
            // y 0x2D..0xEB) y el conector pasa a 0xFF.
            if (type == RoomConnector.TypeWalk && dest == 0 &&
                room.WalkNodes.Count < MaxWalkConnectors)
            {
                room.WalkNodes.Add((
                    Math.Clamp((int)x, 0x4B, 0x235),
                    Math.Clamp((int)y, 0x2D, 0xEB)));
                type = RoomConnector.TypeConsumed;
            }

            room.Connectors[i] = new RoomConnector(
                type, dest, x, y, w, h, flags, id);
            o += 14;
        }

        if (o != Size)
        {
            throw new InvalidDataException("layout ROM inesperado");
        }
        return room;
    }

    public static RoomDefinition LoadFile(string path) =>
        Parse(File.ReadAllBytes(path));

    /// <summary>
    /// Numero de sala cuyo fichero se carga de verdad (`FUN_1e10_1eb3` en
    /// TOS.EXE): las salas 19, 20 y 22 usan la base `room19` (ROM, PIC por
    /// cabecera y PAL `ROOM19.PAL`); el resto usa su propio numero. Los
    /// `ROOM20.ROM`/`ROOM22.ROM` del CD son restos del editor que el EXE
    /// nunca abre (`room.cpp:559-564` `getRoomFilenameBase`).
    /// </summary>
    public static int FileRoomNumber(int roomId) =>
        roomId is 19 or 20 or 22 ? 19 : roomId;

    /// <summary>
    /// `FUN_14f2_166e` con `0x75C4 == 0`, llamado al final de
    /// `FUN_1e10_1f41`: si un objeto ya se ha movido de su sitio
    /// (`moveObjectRoom[obj] != 0xFF`), los conectores que apuntan a el se
    /// desactivan (`type=0xFF`, `dest=0x3E7`). Se aplica al cargar la sala,
    /// antes de construir los objetos tipo 2. Devuelve cuantos desactivo.
    /// </summary>
    public int DisableConnectorsForMovedObjects(GameState state)
    {
        int disabled = 0;
        for (int i = 0; i < Connectors.Length; i++)
        {
            int dest = Connectors[i].Dest;
            if (dest >= 0x2A || state.GetMoveObjectRoom(dest) == 0xFF)
            {
                continue;
            }
            for (int j = 0; j < Connectors.Length; j++)
            {
                if (Connectors[j].Dest != dest)
                {
                    continue;
                }
                Connectors[j] = Connectors[j] with
                {
                    Type = RoomConnector.TypeConsumed,
                    Dest = 0x3E7,
                };
                disabled++;
                break;
            }
        }
        return disabled;
    }

    /// <summary>
    /// `Room::removeObjectFromRoom` (room.cpp) con `_collisionType == 0`: el
    /// primer conector/objeto de sala con ese `objNum` pasa a `type=0xFF` y
    /// `objNum=999`, asi que deja de responder en el acto (la persistencia la
    /// lleva `moveObjectRoom`). Devuelve `true` si desactivo alguno.
    /// </summary>
    public bool RemoveObjectFromRoom(int obj)
    {
        for (int i = 0; i < Connectors.Length; i++)
        {
            if (Connectors[i].Dest != obj)
            {
                continue;
            }
            Connectors[i] = Connectors[i] with
            {
                Type = RoomConnector.TypeConsumed,
                Dest = 0x3E7,
            };
            return true;
        }
        return false;
    }

    /// <summary>
    /// `Room::loadRoom61AWalkableLocations` (room.cpp:485-501): sustituye solo
    /// el mapa de transitabilidad de 640 bytes por el de ROOM61A.ROM. La
    /// imagen, los sprites, las areas y los conectores siguen siendo los de
    /// ROOM61.ROM. Se usa al cargar la sala 61 con objectVar[22] &gt; 2 y al
    /// empujar el baul hasta ese valor (animation.cpp:425).
    /// </summary>
    public void LoadWalkableMap(string path)
    {
        RoomDefinition alternate = LoadFile(path);
        alternate.Map.CopyTo(Map, 0);
    }

    /// <summary>Consulta de transitabilidad original FUN_14f2_8ea3.</summary>
    public bool IsWalkable(int x, int y)
    {
        // 14f2:8eb0-8ec4 (asm, FUN_14f2_8ea3):
        //   cmp si,0x45 ; jl  -> x < 69 invalida
        //   cmp si,0x23a; jg  -> x > 570 invalida  (x=570 VALIDO)
        //   cmp di,0x28 ; jl  -> y < 40 invalida
        //   cmp di,0xef ; jle -> y <= 239 VALIDO    (y=239 VALIDO)
        // Los limites son INCLUSIVOS: el original acepta x=570 e y=239.
        // ScummVM (room.cpp:567) usa `x >= 570 || y >= 239`, un pixel mas
        // estrecho; aqui manda el binario original.
        if (x < RoomX || x > RoomX + RoomW ||
            y < RoomY || y > RoomY + RoomH - 1)
        {
            return false;
        }

        int cellX = (x - RoomX) / 5;
        int cellY = (y - RoomY) / 5;
        if (cellX is < 0 or > 100 || cellY is < 0 or >= 40)
        {
            return false;
        }

        byte bits = Map[(cellX / 8) * 40 + cellY];
        return ((bits >> (7 - (cellX % 8))) & 1) != 0;
    }

    /// <summary>
    /// BFS sobre celdas de 5x5 px. No es el sistema original (que usa rutas
    /// precalculadas por objeto), pero permite validar el mapa y el movimiento.
    /// Devuelve centros de celda; el ultimo punto es el destino exacto.
    /// </summary>
    public List<(int X, int Y)> FindPath(int fromX, int fromY, int toX, int toY)
    {
        int startX = (fromX - RoomX) / 5;
        int startY = (fromY - RoomY) / 5;
        int goalX = (toX - RoomX) / 5;
        int goalY = (toY - RoomY) / 5;

        if (!Inside(startX, startY) || !Inside(goalX, goalY) ||
            !IsWalkable(toX, toY))
        {
            return [];
        }

        const int width = 100;
        const int height = 40;
        var previous = new int[width * height];
        Array.Fill(previous, -1);
        var queue = new Queue<int>();
        int start = startY * width + startX;
        int goal = goalY * width + goalX;
        previous[start] = start;
        queue.Enqueue(start);

        int[] dx = { 0, -1, 0, 1 };
        int[] dy = { -1, 0, 1, 0 };
        bool found = false;

        while (queue.Count > 0 && !found)
        {
            int cell = queue.Dequeue();
            int cx = cell % width;
            int cy = cell / width;
            for (int i = 0; i < 4; i++)
            {
                int nx = cx + dx[i];
                int ny = cy + dy[i];
                if (!Inside(nx, ny))
                {
                    continue;
                }
                int next = ny * width + nx;
                if (previous[next] != -1 ||
                    !IsWalkable(RoomX + nx * 5 + 2, RoomY + ny * 5 + 2))
                {
                    continue;
                }
                previous[next] = cell;
                if (next == goal)
                {
                    found = true;
                    break;
                }
                queue.Enqueue(next);
            }
        }

        if (!found)
        {
            return [];
        }

        var path = new List<(int X, int Y)>();
        for (int cell = goal; cell != start; cell = previous[cell])
        {
            int cx = cell % width;
            int cy = cell / width;
            path.Add((RoomX + cx * 5 + 2, RoomY + cy * 5 + 2));
        }
        path.Reverse();
        if (path.Count > 0)
        {
            path[^1] = (toX, toY);
        }
        return path;
    }

    /// <summary>
    /// Empareja cada area de entrada con la puerta (conector tipo 4) que tiene
    /// encima. El area guarda la sala de origen y su posicion es el punto de
    /// aparicion; la puerta es el destino al que hay que caminar.
    /// </summary>
    public bool TryFindDoor(int targetRoom, out RoomConnector door, out RoomArea area)
    {
        door = default;
        area = default;
        int best = int.MaxValue;
        bool found = false;

        foreach (RoomArea candidate in Areas)
        {
            if (candidate.Room == 0xFF || candidate.Room != targetRoom ||
                candidate.W == 0 || candidate.H == 0)
            {
                continue;
            }

            int areaCenter = candidate.X + candidate.W / 2;
            foreach (RoomConnector connector in Connectors)
            {
                if (connector.Type != RoomConnector.TypeTransition ||
                    connector.Y < candidate.Y)
                {
                    continue;
                }

                int distance = Math.Abs(connector.X + connector.W / 2 - areaCenter);
                if (distance < best)
                {
                    best = distance;
                    door = connector;
                    area = candidate;
                    found = true;
                }
            }
        }

        return found;
    }

    /// <summary>
    /// FUN_1e10_66c1: primer conector tipo 0 con Dest &lt; 6 cuya caja contiene
    /// el cursor expandido por el tamano del sprite del cursor (8FCA/91C4).
    /// Devuelve el indice del conector (-1 si no hay) y su Dest en
    /// <paramref name="objectNumber"/> (0 si no hay). El original guarda ese
    /// indice en 0x79A4 y lo usa despues FUN_1e10_6777.
    /// </summary>
    public int ObjectIndexAtCursor(int x, int y, int cursorWidth, int cursorHeight,
                                   out int objectNumber)
    {
        objectNumber = 0;
        for (int i = 0; i < Connectors.Length; i++)
        {
            RoomConnector candidate = Connectors[i];
            if (candidate.Type != RoomConnector.TypeHotspot || candidate.Dest >= 6)
            {
                continue;
            }
            if (candidate.X <= x + cursorWidth &&
                x <= candidate.X + candidate.W &&
                candidate.Y <= y + cursorHeight &&
                y <= candidate.Y + candidate.H)
            {
                objectNumber = candidate.Dest;
                return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// FUN_1e10_6777: objeto tipo 4 (puerta) con el mismo Dest que el objeto
    /// bajo el cursor. Su (X,Y) es el punto al que camina el jugador.
    /// </summary>
    public bool TryFindDoorForObject(int objectNumber, out RoomConnector door)
    {
        foreach (RoomConnector candidate in Connectors)
        {
            if (candidate.Type == RoomConnector.TypeTransition &&
                candidate.Dest == objectNumber)
            {
                door = candidate;
                return true;
            }
        }
        door = default;
        return false;
    }

    /// <summary>
    /// FUN_1e10_6777: area cuya coordenada (X,Y) cae estrictamente dentro de
    /// la caja del objeto bajo el cursor (`obj.x &lt; area.x &lt; obj.x+w` y
    /// `obj.y &lt; area.y &lt; obj.y+h`). La primera que cumpla gana.
    /// </summary>
    public bool TryFindAreaInsideConnector(RoomConnector selected, out RoomArea area)
    {
        foreach (RoomArea candidate in Areas)
        {
            if (candidate.Room == 0xFF)
            {
                continue;
            }
            if (selected.X < candidate.X && candidate.X < selected.X + selected.W &&
                selected.Y < candidate.Y && candidate.Y < selected.Y + selected.H)
            {
                area = candidate;
                return true;
            }
        }
        area = default;
        return false;
    }

    /// <summary>
    /// Area por la que se entra a esta sala viniendo de sourceRoom. El original
    /// recorre las 8 areas sin cortar (darkseed.cpp:1189-1198): si hay varias
    /// coincidencias, gana la ultima.
    /// </summary>
    public bool TryFindEntrance(int sourceRoom, out RoomArea area)
    {
        bool found = false;
        area = default;
        foreach (RoomArea candidate in Areas)
        {
            if (candidate.Room == sourceRoom)
            {
                area = candidate;
                found = true;
            }
        }
        return found;
    }

    /// <summary>
    /// Area mas cercana a un punto (las areas son tiras de 2x15 que marcan el
    /// punto de entrada/salida). El motor usa el campo Room del area como id de
    /// area seleccionada (DS:0x90CC), por eso las reglas de 74b9 se indexan asi.
    /// </summary>
    public RoomArea? FindAreaNear(int x, int y, int maxDistance)
    {
        RoomArea? best = null;
        int bestDistance = maxDistance;
        foreach (RoomArea candidate in Areas)
        {
            if (candidate.W == 0 || candidate.H == 0)
            {
                continue;
            }
            int dx = x - (candidate.X + candidate.W / 2);
            int dy = y - (candidate.Y + candidate.H / 2);
            int distance = Math.Abs(dx) + Math.Abs(dy);
            if (distance <= bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }
        return best;
    }

    /// <summary>
    /// Area en la que esta el jugador: la caja contiene el punto (con una
    /// tolerancia de 3 px, las areas son tiras de 2x15) y sus Flags coinciden
    /// con la direccion a la que mira (el motor exige 0x73E8[i] == 0x55C8).
    /// </summary>
    public RoomArea? AreaAt(int x, int y, Direction facing, int width, int height)
    {
        foreach (RoomArea candidate in Areas)
        {
            if (candidate.Room == 0xFF || candidate.W == 0 || candidate.H == 0)
            {
                continue;
            }
            if (!Overlaps(candidate, x, y, width, height))
            {
                continue;
            }
            if (candidate.Flags == (byte)Player.ToCode(facing))
            {
                return candidate;
            }
        }
        return null;
    }

    /// <summary>
    /// Solape entre la caja del jugador y la del area, tal como lo prueba
    /// 1e10:74b9 (lineas 301-311): el jugador ocupa x+-ancho/2 e y-alto..y.
    /// </summary>
    public static bool Overlaps(RoomArea area, int x, int y, int width, int height)
    {
        int half = width / 2;
        return area.X < x + half &&
               x - half < area.X + area.W &&
               area.Y < y &&
               y - height < area.Y + area.H;
    }

    /// <summary>
    /// Area mas cercana sin exigir direccion (para saber donde esta el
    /// jugador aunque mire a otro lado; es el id que el motor guarda en
    /// 0x789E al atravesar una puerta).
    /// </summary>
    public RoomArea? AreaUnder(int x, int y, int tolerance = 3)
    {
        foreach (RoomArea candidate in Areas)
        {
            if (candidate.Room == 0xFF || candidate.W == 0 || candidate.H == 0)
            {
                continue;
            }
            if (x >= candidate.X - tolerance &&
                x < candidate.X + candidate.W + tolerance &&
                y >= candidate.Y - tolerance &&
                y < candidate.Y + candidate.H + tolerance)
            {
                return candidate;
            }
        }
        return null;
    }

    /// <summary>Area cuyo campo Room coincide con el id de area de una regla.</summary>
    public RoomArea? FindAreaById(int areaId)
    {
        foreach (RoomArea candidate in Areas)
        {
            if (candidate.Room == areaId && candidate.W != 0 && candidate.H != 0)
            {
                return candidate;
            }
        }
        return null;
    }

    /// <summary>
    /// Ajuste de FUN_1e10_68f4: la Y se recorta a 238 (0xEE) y, si el punto no
    /// es transitable, se busca hacia abajo de 4 en 4 comprobando hasta
    /// y=232 (0xE8). Solo se acepta el resultado si es menor que 235 (0xEB);
    /// si no, la Y se queda como estaba (no se baja a la ultima fila).
    /// </summary>
    public (int X, int Y) FindFloor(int x, int y)
    {
        y = Math.Min(y, 0xEE);
        if (!IsWalkable(x, y))
        {
            int probe = y;
            do
            {
                probe += 4;
                if (probe > 0xE9)
                {
                    break;
                }
            }
            while (!IsWalkable(x, probe));
            if (probe < 0xEB)
            {
                y = probe;
            }
        }
        return (x, y);
    }

    /// <summary>
    /// Resuelve el conector bajo el cursor como en FUN_1e10_735f:
    /// primero los tipos 1/3 (7220) y despues los hotspots tipo 0 (708d).
    /// En el original <paramref name="x"/>/<paramref name="y"/> son la posicion
    /// del cursor (0x6F18/0x6F1A, copiada de 0x77F6/0x77F8) y
    /// <paramref name="spriteWidth"/>/<paramref name="spriteHeight"/> el sprite
    /// del cursor (0x8FCA/0x91C4[0x5CEC], o 0x5E en modo mirar). La caja de los
    /// tipos 1/3 sale del sprite <see cref="RoomConnector.Id"/> en la tabla
    /// runtime <paramref name="spriteTable"/> (CBASE/GBASE), no de W/H.
    /// Devuelve el indice del conector o -1.
    /// </summary>
    public int TriggerAt(int x, int y, int spriteWidth, int spriteHeight,
                         SpriteSet? spriteTable = null)
    {
        for (int i = 0; i < Connectors.Length; i++)
        {
            RoomConnector connector = Connectors[i];
            if (connector.Type != RoomConnector.TypeWalk &&
            connector.Type != RoomConnector.TypeWalkAlias)
            {
                continue;
            }

            // 1e10:7220: la caja del conector usa 0x8FCA/0x91C4[id]. El ROM
            // guarda W/H aparte; solo se usan si no se pasa la tabla runtime.
            int width = connector.W;
            int height = connector.H;
            if (spriteTable is not null && connector.Id < SpriteSet.Count)
            {
                Sprite sprite = spriteTable.Sprites[connector.Id];
                width = sprite.Width;
                height = sprite.Height;
            }

            if (connector.X <= x + spriteWidth &&
                x <= connector.X + width &&
                connector.Y <= y + spriteHeight &&
                y <= connector.Y + height)
            {
                return i;
            }
        }

        int left = x - spriteWidth / 2;
        int top = y - spriteHeight;
        for (int i = 0; i < Connectors.Length; i++)
        {
            RoomConnector connector = Connectors[i];
            if (connector.Type != RoomConnector.TypeHotspot)
            {
                continue;
            }
            bool overlapX = left < connector.X + connector.W &&
                            connector.X < left + spriteWidth;
            bool overlapY = top < connector.Y + connector.H &&
                            connector.Y < top + spriteHeight;
            if (overlapX && overlapY)
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// Nodos de paseo ya extraidos en el parseo (FUN_1e10_1f41 lineas
    /// 122-140). El original no comprueba transitabilidad al guardarlos.
    /// </summary>
    public List<(int X, int Y)> GetWalkNodes() => WalkNodes;

    /// <summary>Linea de vision pixel a pixel (FUN_14f2_863a).</summary>
    public bool HasLineOfSight(int x0, int y0, int x1, int y1)
    {
        int dx = Math.Abs(x1 - x0);
        int dy = -Math.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1;
        int sy = y0 < y1 ? 1 : -1;
        int error = dx + dy;

        while (x0 != x1 || y0 != y1)
        {
            int e2 = 2 * error;
            if (e2 >= dy)
            {
                error += dy;
                x0 += sx;
            }
            if (e2 <= dx)
            {
                error += dx;
                y0 += sy;
            }
            if (!IsWalkable(x0, y0))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Ruta por nodos de paseo con linea de vision (idea de 1e10_6377/6533).
    /// Si no hay ruta, el llamador puede caer al BFS de celdas.
    /// </summary>
    public List<(int X, int Y)> FindNodePath(int fromX, int fromY, int toX, int toY)
    {
        if (!IsWalkable(toX, toY))
        {
            return [];
        }

        var points = new List<(int X, int Y)> { (fromX, fromY) };
        points.AddRange(GetWalkNodes());
        points.Add((toX, toY));

        int count = points.Count;
        var previous = new int[count];
        Array.Fill(previous, -1);
        previous[0] = 0;
        var queue = new Queue<int>();
        queue.Enqueue(0);
        int goal = count - 1;

        while (queue.Count > 0 && previous[goal] == -1)
        {
            int current = queue.Dequeue();
            for (int next = 0; next < count; next++)
            {
                if (previous[next] != -1 || next == current)
                {
                    continue;
                }
                if (!HasLineOfSight(points[current].X, points[current].Y,
                                    points[next].X, points[next].Y))
                {
                    continue;
                }
                previous[next] = current;
                if (next == goal)
                {
                    break;
                }
                queue.Enqueue(next);
            }
        }

        if (previous[goal] == -1)
        {
            return [];
        }

        var path = new List<(int X, int Y)>();
        for (int node = goal; node != 0; node = previous[node])
        {
            path.Add(points[node]);
        }
        path.Reverse();
        return path;
    }

    /// <summary>
    /// FUN_14f2_863a: linea caminable entre dos puntos. No es un Bresenham
    /// normal: avanza siempre por el eje dominante y comprueba los puntos
    /// intermedios con FUN_14f2_8ea3, replicando los cuatro casos del original
    /// (TMP/decomp/functions/14f2_863a_FUN_14f2_863a.c). No comprueba ni el
    /// origen ni el destino, igual que el original.
    /// </summary>
    public bool CanWalkInLine(int srcX, int srcY, int destX, int destY)
    {
        int dx = destX - srcX;
        int dy = destY - srcY;
        int acc = 0;

        if (dx < 0 || dy > 0)
        {
            if (dx < 1 && dy < 1)
            {
                if (dy == dx || -dx < -dy)
                {
                    while (true)
                    {
                        if (srcX == destX) return true;
                        acc -= dx;
                        if (-acc == dy || -dy < acc)
                        {
                            acc += dy;
                            srcX--;
                        }
                        srcY--;
                        if (!IsWalkable(srcX, srcY)) return false;
                    }
                }
                while (true)
                {
                    if (srcX == destX) return true;
                    acc -= dy;
                    if (-acc == dx || -dx < acc)
                    {
                        acc += dx;
                        srcY--;
                    }
                    srcX--;
                    if (!IsWalkable(srcX, srcY)) return false;
                }
            }
            if (dx < 1)
            {
                if (-dy == dx || -dx < dy)
                {
                    while (true)
                    {
                        if (srcX == destX) return true;
                        acc -= dx;
                        if (dy <= acc)
                        {
                            acc -= dy;
                            srcX--;
                        }
                        srcY++;
                        if (!IsWalkable(srcX, srcY)) return false;
                    }
                }
                while (true)
                {
                    if (srcX == destX) return true;
                    acc += dy;
                    if (-acc == dx || -dx < acc)
                    {
                        acc += dx;
                        srcY++;
                    }
                    srcX--;
                    if (!IsWalkable(srcX, srcY)) return false;
                }
            }
            if (dy < dx)
            {
                while (true)
                {
                    if (srcX == destX) return true;
                    acc += dy;
                    if (dx <= acc)
                    {
                        acc -= dx;
                        srcY++;
                    }
                    srcX++;
                    if (!IsWalkable(srcX, srcY)) return false;
                }
            }
            while (true)
            {
                if (srcX == destX) return true;
                acc += dx;
                if (dy <= acc)
                {
                    acc -= dy;
                    srcX++;
                }
                srcY++;
                if (!IsWalkable(srcX, srcY)) return false;
            }
        }

        if (-dy < dx)
        {
            while (true)
            {
                if (srcX == destX) return true;
                acc -= dy;
                if (dx <= acc)
                {
                    acc -= dx;
                    srcY--;
                }
                srcX++;
                if (!IsWalkable(srcX, srcY)) return false;
            }
        }
        while (true)
        {
            if (srcX == destX) return true;
            acc += dx;
            if (-acc == dy || -dy < acc)
            {
                acc += dy;
                srcX++;
            }
            srcY--;
            if (!IsWalkable(srcX, srcY)) return false;
        }
    }

    public const int MaxWalkConnectors = 12;

    /// <summary>
    /// Player::updateWalkTarget + createConnectorPathToDest (player.cpp:160-355):
    /// ajusta el destino, prueba la linea directa y, si no hay, encadena los
    /// nodos de paseo mas cercanos con linea limpia. Devuelve los puntos de paso
    /// (sin el origen y con el destino final); lista vacia = no se mueve.
    /// </summary>
    public List<(int X, int Y)> BuildWalkPath(int roomNumber, int fromX, int fromY,
                                              int toX, int toY)
    {
        return BuildWalkPath(roomNumber, fromX, fromY, toX, toY,
                             out _, out _);
    }

    /// <summary>
    /// Igual que <see cref="BuildWalkPath(int,int,int,int,int)"/> pero devuelve
    /// tambien el destino ya ajustado (tope de Y y barrido de 4 en 4). El
    /// llamante lo usa cuando no hay ruta: el original deja ese destino como
    /// punto de caminata y avanza en linea recta hasta chocar
    /// (1e10:74b9:697-698).
    /// </summary>
    public List<(int X, int Y)> BuildWalkPath(int roomNumber, int fromX, int fromY,
                                              int toX, int toY,
                                              out int adjustedX, out int adjustedY)
    {
        int targetX = toX;
        int targetY = Math.Min(toY, 238);
        if (!IsWalkable(targetX, targetY))
        {
            // player.cpp:189-197: baja de 4 en 4 mientras ty <= 233.
            int ty = targetY;
            while (!IsWalkable(targetX, ty) && ty <= 233)
            {
                ty += 4;
            }
            if (ty < 235)
            {
                targetY = ty;
            }
        }
        adjustedX = targetX;
        adjustedY = targetY;

        var path = new List<(int X, int Y)>();
        if (CanWalkInLine(fromX, fromY, targetX, targetY))
        {
            path.Add((targetX, targetY));
            return path;
        }

        if (!IsWalkable(targetX, targetY))
        {
            // player.cpp:203-223: conector mas cercano al destino.
            (int X, int Y)? connector = ClosestUnusedConnector([], targetX, targetY, false);
            if (connector is null)
            {
                return path;
            }
            (int cx, int cy) = connector.Value;
            double connectorDist = Math.Sqrt((double)(cx - targetX) * (cx - targetX) +
                                             (double)(cy - targetY) * (cy - targetY));
            double playerDist = Math.Sqrt((double)(fromX - targetX) * (fromX - targetX) +
                                          (double)(fromY - targetY) * (fromY - targetY));
            if (connectorDist < playerDist)
            {
                path.Add((cx, cy));
                path.Add((targetX, targetY));
            }
            return path;
        }

        return BuildConnectorPath(roomNumber, fromX, fromY, targetX, targetY);
    }

    /// <summary>
    /// Player::createConnectorPathToDest + optimisePath. La sala 5 con el
    /// jugador a la izquierda busca hacia delante; el resto encadena desde el
    /// destino hacia el jugador y luego invierte la lista.
    /// </summary>
    private List<(int X, int Y)> BuildConnectorPath(int roomNumber, int fromX, int fromY,
                                                    int toX, int toY)
    {
        bool forward = roomNumber == 5 && fromX <= 320;
        int startX = forward ? fromX : toX;
        int startY = forward ? fromY : toY;
        int goalX = forward ? toX : fromX;
        int goalY = forward ? toY : fromY;

        var list = new List<(int X, int Y)>();
        (int X, int Y)? connector = ClosestUnusedConnector(
            list, startX, startY, IsWalkable(startX, startY));
        if (connector is null)
        {
            return list;
        }

        list.Add(connector.Value);
        while (list.Count < MaxWalkConnectors)
        {
            if (CanWalkInLine(connector.Value.X, connector.Value.Y, goalX, goalY))
            {
                break;
            }
            (int X, int Y)? next = ClosestUnusedConnector(
                list, connector.Value.X, connector.Value.Y, true);
            if (next is null ||
                (next.Value.X == goalX && next.Value.Y == goalY))
            {
                break;
            }
            list.Add(next.Value);
            connector = next;
        }

        if (!forward)
        {
            list.Reverse();
        }
        // optimisePath: en las salas 7 y 32 no se recorta la lista.
        if (roomNumber is not 7 and not 32)
        {
            while (list.Count > 1 &&
                   CanWalkInLine(list[^2].X, list[^2].Y, toX, toY))
            {
                list.RemoveAt(list.Count - 1);
            }
        }
        list.Add((toX, toY));
        return list;
    }

    /// <summary>Player::getClosestUnusedConnector (player.cpp:357-378).</summary>
    private (int X, int Y)? ClosestUnusedConnector(List<(int X, int Y)> used,
                                                   int x, int y,
                                                   bool mustHaveCleanLine)
    {
        (int X, int Y)? best = null;
        int bestDist = 5000;
        foreach ((int X, int Y) node in GetWalkNodes())
        {
            if (used.Contains(node))
            {
                continue;
            }
            int dx = node.X - x;
            int dy = node.Y - y;
            int dist = (int)Math.Sqrt(dx * dx + dy * dy);
            if (dist < bestDist &&
                (!mustHaveCleanLine || CanWalkInLine(x, y, node.X, node.Y)))
            {
                best = node;
                bestDist = dist;
            }
        }
        return best;
    }

    private static bool Inside(int cellX, int cellY) =>
        cellX is >= 0 and < 100 && cellY is >= 0 and < 40;

    private static ushort Be16(ReadOnlySpan<byte> data, int offset) =>
        (ushort)((data[offset] << 8) | data[offset + 1]);

    private static string Name(ReadOnlySpan<byte> raw)
    {
        int nul = raw.IndexOf((byte)0);
        if (nul >= 0)
        {
            raw = raw[..nul];
        }
        var text = Encoding.ASCII.GetString(raw).TrimEnd();
        if (text.Length <= 8)
        {
            return text;
        }
        string baseName = text[..8].TrimEnd();
        string extension = text[8..].TrimStart('.').TrimEnd();
        return extension.Length == 0 ? baseName : baseName + "." + extension;
    }
}
