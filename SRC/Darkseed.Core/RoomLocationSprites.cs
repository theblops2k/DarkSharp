namespace Darkseed.Core;

/// <summary>
/// Sprites de estado que el original dibuja desde el NSP de la propia sala
/// (`_locationSprites`, room.cpp:1144-1305) y que no estan en el conector ni en
/// el .PIC. Nunca se limpian: son el estado visible de un puzzle.
///
/// Caso cerrado aqui: las **puertas secretas**. Al abrirlas, `useCodeDoor`
/// (usecode.cpp:584-595) solo cambia `objectVar[78]`/`objectVar[59]`; el dibujo
/// de la puerta abierta lo hace `room.cpp` con el sprite 0 del NSP de la sala:
///
///   ROOM0  o78 == 2 -> (519, 80)      ROOM2  o78 == 2 -> ( 69,104)
///   ROOM9  o59 == 2 -> (519, 77)      ROOM3  o59 == 2 -> ( 69,105)
///
/// Profundidad 255 (detras del jugador y de los objetos), tamano nativo.
/// </summary>
public static class RoomLocationSprites
{
    /// <summary>`addSpriteToDrawList(..., 255, ...)`: detras de todo.</summary>
    private const int StaticDepth = 255;

    /// <summary>
    /// Anade a la cola el sprite de la puerta secreta abierta, si toca. Devuelve
    /// cuantos sprites ha encolado (0 o 1).
    /// </summary>
    public static int AddSecretDoor(
        DrawQueue queue, int roomId, SpriteSet? set,
        int objectVar59, int objectVar78)
    {
        if (set is null || set.Sprites.Length == 0)
        {
            return 0;
        }
        (int X, int Y)? at = (roomId, objectVar59, objectVar78) switch
        {
            (0, _, 2) => (519, 80),
            (2, _, 2) => (69, 104),
            (9, 2, _) => (519, 77),
            (3, 2, _) => (69, 105),
            _ => null,
        };
        if (at is not (int x, int y))
        {
            return 0;
        }
        queue.Add(240 - StaticDepth, set.Sprites[0], x, y);
        return 1;
    }

    /// <summary>
    /// `room.cpp:1165-1168` (ROOM0): mientras corre una animacion del jugador
    /// (`_isPlayingAnimation_maybe`, p. ej. la de despertar o la de dormir), el
    /// motor tapa las piernas con el sprite **1** de `ROOM0.NSP` (57x22, pie de
    /// la cama) en `(111,136)` y profundidad **1** (delante de todo).
    ///
    /// En la intro `doCircles` el flag tambien esta activo, pero `runRoomObjects`
    /// no se llama, asi que el pie no se dibuja durante el iris (`intro`).
    /// Devuelve cuantos sprites ha encolado (0 o 1).
    /// </summary>
    public static int AddBedFootboard(
        DrawQueue queue, int roomId, SpriteSet? set, bool animationPlaying,
        bool intro)
    {
        if (roomId != 0 || !animationPlaying || intro ||
            set is null || set.Sprites.Length < 2)
        {
            return 0;
        }
        queue.Add(240 - 1, set.Sprites[1], 111, 136);
        return 1;
    }

    /// <summary>
    /// `room.cpp:1152-1156` (ROOM30): con `objectVar[29] == 2` el motor pinta
    /// el sprite **0** de `ROOM30.NSP` (35x14) en `(201,140)` con profundidad
    /// 255 y recoloca el hotspot 113 (la almohada) ahi.
    /// </summary>
    public static int AddJailPillow(
        DrawQueue queue, int roomId, SpriteSet? set, int objectVar29)
    {
        if (roomId != 30 || objectVar29 != 2 || set is null ||
            set.Sprites.Length < 1)
        {
            return 0;
        }
        queue.Add(240 - StaticDepth, set.Sprites[0], 201, 140);
        return 1;
    }

    /// <summary>
    /// `room.cpp:1148-1151` (ROOM56): con `objectVar[187] == 1` el motor pinta
    /// el sprite **3** de `ROOM56.NSP` (85x105) en `(431,66)` con profundidad
    /// 255 (la pantalla de acceso encendida).
    /// </summary>
    public static int AddArchivesScreen(
        DrawQueue queue, int roomId, SpriteSet? set, int objectVar187)
    {
        if (roomId != 56 || objectVar187 != 1 || set is null ||
            set.Sprites.Length < 4)
        {
            return 0;
        }
        queue.Add(240 - StaticDepth, set.Sprites[3], 431, 66);
        return 1;
    }

    /// <summary>
    /// `room.cpp:1144-1147` (ROOM59): con `objectVar[190] > 1` el motor pinta
    /// el sprite **0** de `ROOM59.NSP` (32x106) en `(490,70)` con profundidad
    /// 255 (los barrotes de la celda abiertos).
    /// </summary>
    public static int AddCellOpenBars(
        DrawQueue queue, int roomId, SpriteSet? set, int objectVar190)
    {
        if (roomId != 59 || objectVar190 <= 1 || set is null ||
            set.Sprites.Length < 1)
        {
            return 0;
        }
        queue.Add(240 - StaticDepth, set.Sprites[0], 490, 70);
        return 1;
    }

    /// <summary>
    /// `room.cpp:1255-1258` (ROOM62): con `objectVar[25] != 0` (roca suelta
    /// retirada) el motor pinta el sprite **0** de `ROOM62.NSP` (33x11) en
    /// `(291,185)` con profundidad 255 (el hueco de la roca).
    /// </summary>
    public static int AddCellarRockHole(
        DrawQueue queue, int roomId, SpriteSet? set, int objectVar25)
    {
        if (roomId != 62 || objectVar25 == 0 || set is null ||
            set.Sprites.Length < 1)
        {
            return 0;
        }
        queue.Add(240 - StaticDepth, set.Sprites[0], 291, 185);
        return 1;
    }

    /// <summary>
    /// `darkseed.cpp:2417-2431` (ROOM30): con `runningCode[53]` 1 o 2 el
    /// sargento de la celda sustituye a los barrotes (189): se dibuja el
    /// frame actual de la animacion 0 del set del jugador (`copcard.nsp`
    /// tras golpear los barrotes con la tarjeta) en `(463,99)` con
    /// profundidad 255, y el hotspot 64 pasa a `(467,99,200,200)`.
    /// </summary>
    public static int AddJailSergeant(
        DrawQueue queue, int roomId, ObjectAnimation? playerAnim,
        int runningCode53, int frameNo)
    {
        if (roomId != 30 || runningCode53 is not (1 or 2) ||
            playerAnim is null ||
            frameNo < 0 || frameNo >= playerAnim.Set.Sprites.Length)
        {
            return 0;
        }
        queue.Add(240 - StaticDepth, playerAnim.Set.Sprites[frameNo],
                  463, 99);
        return 1;
    }

    /// <summary>
    /// Hotspots de ROOM30 que el motor recoloca en `runRoomObjects`
    /// (`room.cpp:1155` updateRoomObj 113; `darkseed.cpp:2427-2430`
    /// removeObjectFromRoom 189 + updateRoomObj 64).
    /// </summary>
    public static void UpdateJailHotspots(
        RoomDefinition room, int roomId, GameState state)
    {
        if (roomId != 30)
        {
            return;
        }
        if (state.ObjectVar(29) == 2)
        {
            UpdateConnector(room, 113, 201, 140, 35, 14);
        }
        if (state.GetObjectRunningCode(53) is 1 or 2)
        {
            room.RemoveObjectFromRoom(189);
            UpdateConnector(room, 64, 467, 99, 200, 200);
        }
    }

    /// <summary>
    /// `room.cpp:1234-1243` (ROOM33, garaje): durante la animacion 25
    /// (abrir la puerta del coche) se pinta el sprite **0** de
    /// `ROOM33.NSP` en `(370,128)`, y con el maletero abierto
    /// (`objectVar[101]` 1..3) el sprite **1** en `(488,127)`, ambos con
    /// profundidad 255.
    /// </summary>
    public static int AddGarageCarSprites(
        DrawQueue queue, int roomId, SpriteSet? set, int objectVar101,
        bool carDoorAnimPlaying)
    {
        if (roomId != 33 || set is null)
        {
            return 0;
        }
        int added = 0;
        if (carDoorAnimPlaying && set.Sprites.Length > 0)
        {
            queue.Add(240 - StaticDepth, set.Sprites[0], 370, 128);
            added++;
        }
        if (objectVar101 is >= 1 and <= 3 && set.Sprites.Length > 1)
        {
            queue.Add(240 - StaticDepth, set.Sprites[1], 488, 127);
            added++;
        }
        return added;
    }

    /// <summary>
    /// `room.cpp:1224-1232` (ROOM34, interior del coche): con la guantera
    /// abierta (`objectVar[86] != 0`) se pinta el sprite **0** de
    /// `ROOM34.NSP` (101x43) en `(470,124)`, y con el encendido en marcha
    /// (`objectVar[71] != 0`) el sprite **26** en `(261,165)`, ambos con
    /// profundidad 255.
    /// </summary>
    public static int AddCarInteriorSprites(
        DrawQueue queue, int roomId, SpriteSet? set, int objectVar86,
        int objectVar71)
    {
        if (roomId != 34 || set is null)
        {
            return 0;
        }
        int added = 0;
        if (objectVar86 != 0 && set.Sprites.Length > 0)
        {
            queue.Add(240 - StaticDepth, set.Sprites[0], 470, 124);
            added++;
        }
        if (objectVar71 != 0 && set.Sprites.Length > 26)
        {
            queue.Add(240 - StaticDepth, set.Sprites[26], 261, 165);
            added++;
        }
        return added;
    }

    /// <summary>
    /// `room.cpp:1271-1274` (ROOM39): con la palanca del observatorio
    /// accionada (`objectVar[117] != 0`) se pinta el sprite **12** de
    /// `ROOM39.NSP` (92x102) en `(190,68)` con profundidad 255.
    /// </summary>
    public static int AddHallLeverSprite(
        DrawQueue queue, int roomId, SpriteSet? set, int objectVar117)
    {
        if (roomId != 39 || objectVar117 == 0 || set is null ||
            set.Sprites.Length < 13)
        {
            return 0;
        }
        queue.Add(240 - StaticDepth, set.Sprites[12], 190, 68);
        return 1;
    }

    /// <summary>`Room::updateRoomObj` (room.cpp:1329): recoloca el hotspot
    /// de un objeto (o lo crea en el primer hueco vacio, type &gt; 10).</summary>
    public static void MoveObjectHotspot(RoomDefinition room, int objNum,
                                         int x, int y, int width, int height) =>
        UpdateConnector(room, objNum, x, y, width, height);

    private static void UpdateConnector(RoomDefinition room, int objNum,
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

    /// <summary>
    /// `room.cpp:1251-1254` (ROOM7, salon): mientras el espejo esta roto
    /// (`objectVar[137] == 0`) el motor pinta el sprite **8** de `ROOM7.NSP`
    /// (19x14) en `(455,149)`, el trozo que falta del espejo. Al usar el trozo
    /// de espejo (`useCodeMirrorShard`, o137 = 1) deja de dibujarse.
    /// Profundidad 255.
    /// </summary>
    public static int AddLivingRoomMirrorPatch(
        DrawQueue queue, int roomId, SpriteSet? set, int objectVar137)
    {
        if (roomId != 7 || objectVar137 != 0 || set is null ||
            set.Sprites.Length < 9)
        {
            return 0;
        }
        queue.Add(240 - StaticDepth, set.Sprites[8], 455, 149);
        return 1;
    }

    /// <summary>
    /// `room.cpp:1305-1308` (ROOM7): con `objectVar[137] == 2` (espejo roto
    /// tras la secuencia `smash`) el motor pinta el sprite **12** del set de
    /// animaciones del jugador (CBASE en el mundo humano) en `(428,78)` con
    /// profundidad 255.
    /// </summary>
    public static int AddLivingRoomReflection(
        DrawQueue queue, int roomId, SpriteSet? playerSet, int objectVar137)
    {
        if (roomId != 7 || objectVar137 != 2 || playerSet is null ||
            playerSet.Sprites.Length < 13)
        {
            return 0;
        }
        queue.Add(240 - StaticDepth, playerSet.Sprites[12], 428, 78);
        return 1;
    }

    /// <summary>
    /// `room.cpp:1275-1304` (ROOM8, cocina): estado de los armarios (o104..o107),
    /// horno (o108), estante con bichos (o109) y goteo del grifo (o110). Los
    /// sprites 0..7 son de `ROOM8.NSP`; o109 usa profundidad 254 (delante del
    /// resto de estados) y el goteo alterna 6/7 con el contador de frames
    /// (`_counter_2c85_888b & 1`, que se reinicia al caminar).
    /// Devuelve cuantos sprites ha encolado (0..7).
    /// </summary>
    public static int AddKitchenSprites(
        DrawQueue queue, int roomId, SpriteSet? set, GameState state, int frameTick)
    {
        if (roomId != 8 || set is null)
        {
            return 0;
        }
        (int Var, int Index, int X, int Y, int Depth)[] doors =
        [
            (104, 0, 194, 162, StaticDepth),
            (105, 1, 230, 162, StaticDepth),
            (106, 2, 266, 162, StaticDepth),
            (107, 3, 302, 162, StaticDepth),
            (108, 4, 452, 158, StaticDepth),
            (109, 5, 300, 151, StaticDepth - 1),
        ];
        int added = 0;
        foreach ((int var, int index, int x, int y, int depth) in doors)
        {
            if (index >= set.Sprites.Length || state.ObjectVar(var) == 0)
            {
                continue;
            }
            queue.Add(240 - depth, set.Sprites[index], x, y);
            added++;
        }
        if (state.ObjectVar(110) != 0)
        {
            int index = (frameTick & 1) + 6;
            if (index < set.Sprites.Length)
            {
                queue.Add(240 - StaticDepth, set.Sprites[index], 266, 141);
                added++;
            }
        }
        return added;
    }

    /// <summary>
    /// `room.cpp:1259-1274`: objetos de calle que solo aparecen de noche
    /// (`_currentTimeInSeconds > 64800`, 18:00). ROOM11: sprite **0** de
    /// `ROOM11.NSP` (38x9, cartel de la tienda) en `(424,182)`. ROOM64:
    /// sprites **0/1/2** de `ROOM64.NSP` en `(212,124)`, `(305,124)` y
    /// `(322,138)` (escaparate de la barberia). Profundidad 255.
    /// Devuelve cuantos sprites ha encolado (0..3).
    /// </summary>
    public static int AddStreetNightSprites(
        DrawQueue queue, int roomId, SpriteSet? set, int timeInSeconds)
    {
        if (set is null || timeInSeconds <= 64800)
        {
            return 0;
        }
        (int Index, int X, int Y)[] items = roomId switch
        {
            11 => [(0, 424, 182)],
            64 => [(0, 212, 124), (1, 305, 124), (2, 322, 138)],
            _ => [],
        };
        int added = 0;
        foreach ((int index, int x, int y) in items)
        {
            if (index >= set.Sprites.Length)
            {
                continue;
            }
            queue.Add(240 - StaticDepth, set.Sprites[index], x, y);
            added++;
        }
        return added;
    }

    /// <summary>
    /// `room.cpp:1196-1199` (ROOM13, balcon): en cuanto Mike ata la cuerda al
    /// poste (`o23 != 0`, ver `useCodeRope` con target 61), el motor dibuja el
    /// sprite **0** de `ROOM13.NSP` (28x13) colgando en `(473,116)` con
    /// profundidad 255 (detras del jugador y del resto de objetos).
    /// Devuelve cuantos sprites ha encolado (0 o 1).
    /// </summary>
    public static int AddRopeBalcony(
        DrawQueue queue, int roomId, SpriteSet? set, int objectVar23)
    {
        if (roomId != 13 || objectVar23 == 0 || set is null ||
            set.Sprites.Length == 0)
        {
            return 0;
        }
        queue.Add(240 - StaticDepth, set.Sprites[0], 473, 116);
        return 1;
    }

    /// <summary>
    /// `room.cpp:1200-1226` (ROOM14, camino del mausoleo, "tuttle tome"): tres
    /// sigilos grabados con dos estados cada uno.
    ///
    ///   sigilo 1 -> (245,140) sprite `o66 != 0 ? 1 : 0`
    ///   sigilo 2 -> ( 295,93) sprite `o67 == 0 ? 2 : 3`
    ///   sigilo 3 -> (334,153) sprite `o68 == 0 ? 4 : 5`
    ///
    /// Con `o99 == 0` y la animacion tipo 23 en curso (sacerdote pulsando el
    /// tercer sigilo) se avanza el hueco 0 de `ROOM14.NSP` (frames 6..9) y se
    /// dibuja en (245,93); al reiniciar se pinta el sprite 9, y con `o99 != 0`
    /// (mausoleo abierto, `animation.cpp:445-452`) queda fijo el sprite 9.
    /// Profundidad 255 en todos los casos.
    /// </summary>
    public static int AddTuttleTome(
        DrawQueue queue, int roomId, SpriteSet? set,
        int o66, int o67, int o68, int o99,
        bool sigilAnimation, Func<int>? nextAnimationFrame)
    {
        if (roomId != 14 || set is null || set.Sprites.Length < 10)
        {
            return 0;
        }
        if (o99 != 0)
        {
            queue.Add(240 - StaticDepth, set.Sprites[9], 245, 93);
            return 1;
        }
        if (!sigilAnimation)
        {
            queue.Add(240 - StaticDepth, set.Sprites[o66 != 0 ? 1 : 0], 245, 140);
            queue.Add(240 - StaticDepth, set.Sprites[o67 == 0 ? 2 : 3], 295, 93);
            queue.Add(240 - StaticDepth, set.Sprites[o68 == 0 ? 4 : 5], 334, 153);
            return 3;
        }
        int index = nextAnimationFrame?.Invoke() ?? 9;
        if (index < 0 || index >= set.Sprites.Length)
        {
            index = 9;
        }
        queue.Add(240 - StaticDepth, set.Sprites[index], 245, 93);
        return 1;
    }

    /// <summary>
    /// `room.cpp:1187-1190` (ROOM17, biblioteca): el motor pinta siempre el
    /// sprite **21** de `ROOM17.NSP` (27x125, columna/mampara del fondo) en
    /// `(69,91)` con profundidad `240 - (91 + alto)` (24 con el alto nativo);
    /// no depende de ningun flag. Devuelve cuantos sprites ha encolado (0 o 1).
    /// </summary>
    public static int AddLibraryForeground(
        DrawQueue queue, int roomId, SpriteSet? set)
    {
        if (roomId != 17 || set is null || set.Sprites.Length < 22)
        {
            return 0;
        }
        queue.Add(240 - (91 + set.Sprites[21].Height), set.Sprites[21], 69, 91);
        return 1;
    }

    /// <summary>
    /// `room.cpp:1244-1250` (ROOM9, estudio): el plano de la mesa esta pintado
    /// en `STUDYA.PIC`. Cuando se ha cogido (`moveObjectRoom[34]` == 100 o
    /// 252..254), el motor tapa esa zona con el sprite **2** de `ROOM9.NSP` en
    /// `(322,147)`, que es la mesa vacia. Devuelve cuantos sprites ha encolado
    /// (0 o 1).
    /// </summary>
    public static int AddStudyDeskPatch(
        DrawQueue queue, int roomId, SpriteSet? set, int moveObjectRoom34)
    {
        if (roomId != 9 || set is null || set.Sprites.Length < 3)
        {
            return 0;
        }
        if (moveObjectRoom34 != 100 && moveObjectRoom34 is < 252 or > 254)
        {
            return 0;
        }
        queue.Add(240 - StaticDepth, set.Sprites[2], 322, 147);
        return 1;
    }
}
