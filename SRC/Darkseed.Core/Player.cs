namespace Darkseed.Core;

/// <summary>
/// Direcciones del original: 0=norte(arriba), 1=este(derecha), 2=sur(abajo),
/// 3=oeste(izquierda). El orden importa: indexa las tablas 0x3139/0x313d de
/// FUN_14f2_5590 y los Flags de area del ROM.
/// </summary>
public enum Direction : byte
{
    Up = 0,
    Right = 1,
    Down = 2,
    Left = 3,
}

/// <summary>
/// Jugador sobre el mapa de transitabilidad. Todo el comportamiento sale de
/// FUN_1e10_74b9 (movimiento, 0x84c0-0x8730) y FUN_14f2_5590 (sprite):
///   - velocidad = RoomScaling.WalkSpeed(sala, y) * 16, /3 si mira arriba o
///     abajo, minimo 1000, despues /1000 = 16 px (o 5 px) por tick;
///   - el eje dominante avanza esa cantidad y el otro en proporcion;
///   - 77f2 = walkStart[dir] + fase (fase 0..7, +1 por tick de movimiento);
///   - idle = tabla 0x313d {24,26,28,26};
///   - espejo: izquierda siempre, derecha nunca; arriba/abajo segun hacia
///     donde este el objetivo en X (FUN_14f2_5590).
/// </summary>
public sealed class Player
{
    private static readonly int[] WalkStart = { 0, 8, 16, 8 };
    private static readonly int[] IdleFrame = { 24, 26, 28, 26 };

    private int _phase;
    private bool _mirror;
    private List<(int X, int Y)>? _path;
    private int _pathIndex;
    private bool _turning;
    private int _turnIndex;
    private int _turnTarget;
    private int _turnDelta;

    public int X { get; set; }
    public int Y { get; set; }
    public int Room { get; set; }
    public Direction Facing { get; private set; } = Direction.Down;
    public int TargetX { get; private set; }
    public int TargetY { get; private set; }
    public bool Moving { get; private set; }
    public bool Turning => _turning;
    public bool AtTarget => X == TargetX && Y == TargetY;

    /// <summary>
    /// La ruta tiene mas nodos despues del actual: estar en <see cref="AtTarget"/>
    /// no es la llegada final. El bucle de `Game` debe dejar que
    /// <see cref="Update"/> avance al siguiente punto en vez de cerrar la
    /// llegada (accion/puerta) en un nodo intermedio.
    /// </summary>
    public bool HasPathRemaining =>
        _path is not null && X == TargetX && Y == TargetY &&
        _pathIndex + 1 < _path.Count;

    /// <summary>`_player->_isAutoWalkingToBed` (secuencias de la cama).</summary>
    public bool IsAutoWalkingToBed { get; set; }

    public Player(int x, int y, int room = 0)
    {
        X = x;
        Y = y;
        Room = room;
        TargetX = x;
        TargetY = y;
    }

    /// <summary>
    /// Frames del sprite. Girando usa 0x18+indice y 0x20-indice (FUN_14f2_5590:
    /// frames 24..32), que es la animacion de giro sobre si mismo.
    /// </summary>
    public int SpriteIndex
    {
        get
        {
            if (_turning)
            {
                return _turnIndex > 4 ? 0x20 - _turnIndex : 0x18 + _turnIndex;
            }
            return Moving ? WalkStart[(int)Facing] + _phase : IdleFrame[(int)Facing];
        }
    }

    /// <summary>
    /// `_frameIdx` con el paso de caminata (`_playerWalkFrameIdx +
    /// walkFrameOffsetTbl[dir]`). El motor usa este frame, no el idle, para
    /// calcular la caja del jugador al comprobar areas al llegar a una puerta
    /// (darkseed.cpp:545-559 y 693-711): `_heroMoving` sigue a true en ese
    /// frame, asi que `updateSprite()` deja el frame de caminata.
    /// </summary>
    public int WalkSpriteIndex => WalkStart[(int)Facing] + _phase;

    public bool Mirrored => _turning ? _turnIndex > 4 : _mirror;

    /// <summary>`_player->_direction = ...` sin animacion de giro.</summary>
    public void Face(Direction direction)
    {
        Facing = direction;
        _turning = false;
        UpdateMirror();
    }

    /// <summary>
    /// Giro animado (`Player::changeDirection`): deja preparado el giro y lo
    /// consume en los ticks siguientes con <see cref="Update"/>. Es la ruta que
    /// usan la llegada a una accion y el giro hacia el area de una puerta.
    /// </summary>
    public void TurnTo(Direction direction)
    {
        if (direction == Facing)
        {
            UpdateMirror();
            return;
        }
        StartTurn(direction);
    }

    /// <summary>Representacion original del byte de direccion (identidad).</summary>
    public static Direction FromCode(int code) =>
        code is >= 0 and <= 3 ? (Direction)code : Direction.Down;

    public static int ToCode(Direction direction) => (int)direction;

    /// <summary>
    /// Posicion directa (`_player->_position = {x,y}`). Las animaciones mueven
    /// al jugador sumando los deltas del .OBT, no con el pathfinding.
    /// </summary>
    public void SetPosition(int x, int y)
    {
        X = x;
        Y = y;
    }

    /// <summary>
    /// `_player->_walkTarget = _position`: deja de caminar y mira donde esta.
    /// </summary>
    public void SetWalkTargetHere()
    {
        TargetX = X;
        TargetY = Y;
        Moving = false;
        _path = null;
    }

    /// <summary>`_player->_walkTarget.x/y = ...` sin iniciar pathfinding.</summary>
    public void SetWalkTarget(int x, int y)
    {
        TargetX = x;
        TargetY = y;
        _path = null;
        Moving = false;
        UpdateMirror();
    }

    /// <summary>Cancela la caminata en curso (al arrancar una animacion).</summary>
    public void StopWalking()
    {
        _path = null;
        TargetX = X;
        TargetY = Y;
        Moving = false;
        _turning = false;
    }

    /// <summary>`_player->_direction = code` sin animacion de giro.</summary>
    public void SetDirection(int code)
    {
        Facing = FromCode(code);
        _turning = false;
        UpdateMirror();
    }

    /// <summary>
    /// `_player->updateSprite()`: el original recalcula `_frameIdx` con la
    /// direccion/objetivo. En el port el frame idle se deriva de Facing, asi
    /// que solo hay que refrescar el espejo.
    /// </summary>
    public void UpdateSprite() => UpdateMirror();

    /// <summary>
    /// `Player::updatePlayerPositionAfterRoomChange()` (player.cpp:237-302):
    /// ajusta la Y de llegada segun la direccion con la que se entra y la
    /// transitabilidad de la sala nueva. Las salas 0x29 (41) y 0x2C (44) tienen
    /// puntos fijos de teletransporte entre ellas.
    /// </summary>
    /// <param name="spriteWidth">`getWidth()` del sprite idle actual.</param>
    /// <param name="spriteHeight">`getHeight()` del sprite idle actual.</param>
    public void UpdatePositionAfterRoomChange(RoomDefinition room, int currentRoom,
                                              int previousRoom, int spriteWidth,
                                              int spriteHeight)
    {
        int ScaledHeight(int y) =>
            RoomScaling.ScaledSize(currentRoom, y, spriteWidth, spriteHeight).H;

        if (currentRoom == 0x29 && previousRoom == 0x2C)
        {
            X = 0x13D;
            Y = 0xA9;
            return;
        }
        if (currentRoom == 0x2C && previousRoom == 0x29)
        {
            X = 0x16E;
            Y = 0xB8;
            return;
        }

        int scaledHeight = ScaledHeight(Y);

        if (Facing == Direction.Up ||
            ((currentRoom is 0x29 or 0x2C) && Facing == Direction.Down))
        {
            Y = 0xEC;
            scaledHeight = ScaledHeight(Y);
            while (!room.IsWalkable(X, Y + 3) && Y > 100)
            {
                Y--;
            }
        }
        else if (Facing == Direction.Down)
        {
            while (!room.IsWalkable(X, Y - 5) && Y < 0xEE &&
                   currentRoom is not 0x29 and not 0x2C)
            {
                Y++;
            }
        }
        else if (Facing == Direction.Left)
        {
            if (currentRoom is 0x20 or 0x1A)
            {
                scaledHeight = 5;
            }
            else
            {
                scaledHeight = ScaledHeight(Y + scaledHeight);
            }
            Y += scaledHeight;
            if (Y > 0xEE)
            {
                Y = 0xEE;
            }
            if (X > 0x27B)
            {
                X = 0x27B;
            }
            int yUp = Y;
            int yDown = Y;
            while (!room.IsWalkable(X, yUp) && yUp < 0xEE)
            {
                yUp++;
            }
            while (!room.IsWalkable(X, yDown) && yDown > 0x28)
            {
                yDown--;
            }
            Y = yUp - Y < Y - yDown ? yUp : yDown;
        }
        else
        {
            scaledHeight = ScaledHeight(Y + scaledHeight);
            Y += scaledHeight;
            if (Y > 0xEE)
            {
                Y = 0xEE;
            }
            int yUp = Y;
            int yDown = Y;
            while (!room.IsWalkable(X, yUp) && yUp < 0xEE)
            {
                yUp++;
            }
            while (!room.IsWalkable(X, yDown) && yDown > 0x28)
            {
                yDown--;
            }
            Y = yUp - Y < Y - yDown ? yUp : yDown;
        }
    }

    public void SetTarget(int x, int y)
    {
        _path = null;
        _phase = 0;
        TargetX = x;
        TargetY = y;
        Moving = x != X || y != Y;
        UpdateMirror();
    }

    /// <summary>Sigue una ruta de celdas devuelta por FindPath.</summary>
    public void SetPath(List<(int X, int Y)> path)
    {
        _path = path.Count > 0 ? path : null;
        _pathIndex = 0;
        _phase = 0;
        if (_path is not null)
        {
            TargetX = _path[0].X;
            TargetY = _path[0].Y;
        }
        else
        {
            TargetX = X;
            TargetY = Y;
        }
        Moving = _path is not null;
        UpdateMirror();
    }

    /// <summary>Un tick de simulacion (96 ms en el original).</summary>
    public bool Update(RoomDefinition room)
    {
        if (_turning)
        {
            StepTurn();
            return true;
        }

        if (_path is not null && X == TargetX && Y == TargetY)
        {
            _pathIndex++;
            if (_pathIndex >= _path.Count)
            {
                _path = null;
                Moving = false;
                return false;
            }
            TargetX = _path[_pathIndex].X;
            TargetY = _path[_pathIndex].Y;
        }

        if (X == TargetX && Y == TargetY)
        {
            Moving = false;
            return false;
        }

        int dx = TargetX - X;
        int dy = TargetY - Y;
        int distX = Math.Abs(dx);
        int distY = Math.Abs(dy);

        // FUN_14f2_54dc: horizontal si 2*|dy| <= |dx|.
        Direction desired = Facing;
        if (distY * 2 <= distX)
        {
            if (dx != 0)
            {
                desired = dx > 0 ? Direction.Right : Direction.Left;
            }
        }
        else
        {
            desired = dy > 0 ? Direction.Down : Direction.Up;
        }
        if (desired != Facing)
        {
            // FUN_14f2_5590: el giro es una animacion de 4 pasos, no un salto.
            // darkseed.cpp:529 consume el tick del giro y regresa antes de
            // mover al jugador; el primer paso se ve en el tick siguiente.
            StartTurn(desired);
            return true;
        }
        UpdateMirror();

        // 1e10:84c0: velocidad en 1/1000 px, /3 verticales, minimo 1000.
        int speed = RoomScaling.WalkSpeed(Room, Y) * 16;
        if (Facing is Direction.Up or Direction.Down)
        {
            speed /= 3;
        }
        if (speed < 1000)
        {
            speed = 1000;
        }

        int stepX;
        int stepY;
        if (distY < distX)
        {
            stepX = speed;
            stepY = distY == 0 ? 0 : speed * distY / distX;
        }
        else
        {
            stepY = speed;
            stepX = distX == 0 ? 0 : speed * distX / distY;
        }
        if (stepX != 0)
        {
            stepX /= 1000;
        }
        if (stepY != 0)
        {
            stepY /= 1000;
        }

        int signX = Math.Sign(dx);
        int signY = Math.Sign(dy);
        int oldX = X;
        int oldY = Y;
        bool moved = false;

        if (!room.IsWalkable(TargetX, TargetY))
        {
            // Objetivo no transitable: el paso se acorta hasta encontrar suelo.
            // Un eje con paso 0 (diferencia pequena) no esta bloqueado: el
            // original solo da por fallido el eje que no puede avanzar nada
            // (74b9:695-698 compara los dos booleanos de movimiento).
            int step = Math.Min(stepX, distX);
            bool okX = distX == 0 || step == 0;
            while (!okX && step > 0)
            {
                if (room.IsWalkable(X + signX * (step + 1), Y))
                {
                    X += signX * step;
                    okX = true;
                    moved = true;
                }
                else
                {
                    step--;
                }
            }
            step = Math.Min(stepY, distY);
            bool okY = distY == 0 || step == 0;
            while (!okY && step > 0)
            {
                if (room.IsWalkable(X, Y + signY * (step + 2)))
                {
                    Y += signY * step;
                    okY = true;
                    moved = true;
                }
                else
                {
                    step--;
                }
            }
            if (!okX || !okY)
            {
                TargetX = X;
                TargetY = Y;
            }
        }
        else
        {
            int nextX = X + signX * Math.Min(stepX, distX);
            int nextY = Y + signY * Math.Min(stepY, distY);
            if (room.IsWalkable(nextX, nextY))
            {
                X = nextX;
                Y = nextY;
            }
            else if (room.IsWalkable(nextX, Y))
            {
                // 84c0: los ejes se prueban por separado (74b9:695-698
                // compara los dos booleanos); si la diagonal choca se
                // avanza solo en el eje libre en vez de parar.
                X = nextX;
            }
            else if (room.IsWalkable(X, nextY))
            {
                Y = nextY;
            }
            else
            {
                TargetX = X;
                TargetY = Y;
            }
            moved = X != oldX || Y != oldY;
        }

        if (moved)
        {
            // 74b9:7cb6 = (7cb6 + 1) & 7 en cada tick mientras camina.
            _phase = (_phase + 1) & 7;
            Moving = true;
        }
        else
        {
            Moving = false;
        }
        return moved;
    }

    /// <summary>
    /// Inicia el giro hacia <paramref name="newDirection"/> (changeDirection de
    /// FUN_14f2_5590): indice = dir*2 y avanza +-1 hasta el nuevo, con -1 en
    /// los giros 0->3, 1->0, 2->1 y 3->2.
    /// </summary>
    private void StartTurn(Direction newDirection)
    {
        int oldCode = (int)Facing;
        int newCode = (int)newDirection;
        _turnIndex = oldCode * 2;
        _turnTarget = newCode * 2;
        _turnDelta = newCode == (oldCode + 3) % 4 ? -1 : 1;
        _turning = true;
    }

    private void StepTurn()
    {
        _turnIndex = (_turnIndex + _turnDelta) & 7;
        if (_turnIndex == _turnTarget)
        {
            _turning = false;
            Facing = (Direction)(_turnTarget / 2);
            UpdateMirror();
        }
    }

    private void UpdateMirror()
    {
        switch (Facing)
        {
            case Direction.Left:
                _mirror = true;
                break;
            case Direction.Right:
                _mirror = false;
                break;
            case Direction.Down:
                if (X < TargetX)
                {
                    _mirror = true;
                }
                else if (TargetX < X)
                {
                    _mirror = false;
                }
                break;
            case Direction.Up:
                if (TargetX < X)
                {
                    _mirror = true;
                }
                else if (X < TargetX)
                {
                    _mirror = false;
                }
                break;
        }
    }

    public void Draw(Screen screen, SpriteSet playerSet)
    {
        Sprite sprite = playerSet.Sprites[SpriteIndex];
        (int w, int h) = RoomScaling.ScaledSize(Room, Y, sprite.Width, sprite.Height);
        // FUN_14f2_5590: durante el giro el espejo sale del indice (frames
        // 5..7), no de la direccion final.
        screen.DrawSpriteScaled(sprite, X - w / 2, Y - h, w, h,
                                SpriteSet.TransparentIndex, Mirrored);
    }
}
