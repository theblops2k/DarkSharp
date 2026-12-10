namespace Darkseed.Core;

/// <summary>
/// Motor de animaciones del jugador: puerto de `Animation` (animation.cpp) y de
/// `Animation::setupOtherNspAnimation` / `updateAnimation` /
/// `advanceAnimationFrame` (FUN_14f2_71b4 y siguientes).
///
/// Cada animacion carga un .NSP con los graficos en `_player->_animations`; sus
/// frames y deltas salen del .OBT del mismo nombre (ObjectAnimation) y se
/// indexan con `_animIndexTbl[hueco]`. El tipo (`_otherNspAnimationType_maybe`)
/// decide posicion, frames, sonidos y efectos al terminar.
/// </summary>
public sealed class PlayerAnimation
{
    public const int MaxSlots = 30;

    private readonly IPlayerAnimationHost _host;
    private readonly Func<string, ObjectAnimation?> _loader;

    /// <summary>_animIndexTbl[30]: frame actual de cada secuencia.</summary>
    public int[] AnimIndex { get; } = new int[MaxSlots];

    /// <summary>_spriteAnimCountdownTimer[30]: ticks hasta el siguiente frame.</summary>
    public int[] Countdown { get; } = new int[MaxSlots];

    /// <summary>_isPlayingAnimation_maybe</summary>
    public bool IsPlaying { get; private set; }

    /// <summary>_otherNspAnimationType_maybe</summary>
    public int Type { get; private set; }

    /// <summary>_scaleSequence</summary>
    public bool ScaleSequence { get; private set; }

    /// <summary>_objRestarted</summary>
    public bool ObjRestarted { get; private set; }

    /// <summary>_frameAdvanced</summary>
    public bool FrameAdvanced { get; private set; }

    /// <summary>_nsp_sprite_scaling_y_position (0 = usar la Y del jugador).</summary>
    public int ScalingY { get; private set; }

    /// <summary>_player->_frameIdx: indice de sprite dentro del .NSP actual.</summary>
    public int FrameIdx { get; set; }

    /// <summary>_player->_flipSprite</summary>
    public bool FlipSprite { get; private set; }

    /// <summary>
    /// `_sprite_y_scaling_threshold_maybe`: 240 por defecto. La animacion 18
    /// (empujar el baul) lo baja a 203/196/175 segun `_objectVar[22]`.
    /// </summary>
    public int Threshold { get; private set; } = RoomScaling.SpriteYScalingThreshold;

    /// <summary>_player->_animations: NSP de la animacion en curso.</summary>
    public ObjectAnimation? Set { get; private set; }

    public PlayerAnimation(IPlayerAnimationHost host,
                           Func<string, ObjectAnimation?> loader)
    {
        _host = host;
        _loader = loader;
    }

    /// <summary>`_player->loadAnimations(nsp)`.</summary>
    public ObjectAnimation? Load(string nsp)
    {
        Set = _loader(nsp);
        if (Set is null)
        {
            _host.Log($"animacion: no se pudo cargar {nsp}");
        }
        return Set;
    }

    /// <summary>Detiene la animacion sin ejecutar el final (para huecos sin portar).</summary>
    public void Stop()
    {
        IsPlaying = false;
        _host.Player.StopWalking();
    }

    /// <summary>
    /// `_animIndexTbl[hueco] = 0; _spriteAnimCountdownTimer[hueco] =
    /// getAnimAt(hueco)._frameDuration[0]`: prepara un hueco para las
    /// secuencias a pantalla completa sin los ajustes de `Setup`.
    /// </summary>
    public void ResetSlot(int slot)
    {
        if (slot is < 0 or >= MaxSlots)
        {
            return;
        }
        AnimIndex[slot] = 0;
        Countdown[slot] = Set is not null && slot < Set.TotalAnims
            ? Set.FrameDuration(slot, 0)
            : 0;
        ObjRestarted = false;
    }

    /// <summary>
    /// `getAnimAt(hueco)._frameNo[_animIndexTbl[hueco]]`: sprite que muestra
    /// ahora mismo el hueco (gancAnim y los ojos de libAnim/wonGame).
    /// </summary>
    public int CurrentFrameNo(int slot)
    {
        if (slot is < 0 or >= MaxSlots || Set is null || slot >= Set.TotalAnims)
        {
            return 0;
        }
        return Set.FrameNo(slot, AnimIndex[slot]);
    }

    /// <summary>
    /// `Room::initRoom` (room.cpp:134-137): pone a cero los 30 contadores de
    /// `_animIndexTbl` al cargar una sala.
    /// </summary>
    public void ResetAllIndices()
    {
        for (int i = 0; i < MaxSlots; i++)
        {
            AnimIndex[i] = 0;
        }
    }

    /// <summary>
    /// `Animation::setupOtherNspAnimation(nspAnimIdx, animId)`: prepara la
    /// secuencia y aplica los ajustes iniciales de cada tipo.
    /// </summary>
    public void Setup(int nspAnimIdx, int animId)
    {
        if (nspAnimIdx is < 0 or >= MaxSlots)
        {
            _host.Log($"animacion: hueco {nspAnimIdx} fuera de rango");
            return;
        }
        if (Type == 0 && !IsPlaying)
        {
            Threshold = RoomScaling.SpriteYScalingThreshold;
        }

        // El original corta la caminata y el giro antes de animar.
        _host.Player.StopWalking();
        ScalingY = 0;
        ScaleSequence = false;

        AnimIndex[nspAnimIdx] = 0;
        if (Set is not null && Set.TotalAnims > nspAnimIdx)
        {
            Countdown[nspAnimIdx] = Set.FrameDuration(nspAnimIdx, 0);
            FrameIdx = Set.FrameNo(nspAnimIdx, 0);
        }
        else
        {
            Countdown[nspAnimIdx] = 0;
            FrameIdx = 0;
        }
        IsPlaying = true;
        Type = animId;
        FlipSprite = false;
        ObjRestarted = false;

        if (Type < 2)
        {
            return;
        }

        switch (Type)
        {
            case 2:
                _host.Player.SetPosition(188, 94);
                break;
            case 3:
                if (_host.State.Day == 3)
                {
                    _host.PlayDeathMusic();
                    _host.PlaySound(6);
                }
                ScaleSequence = true;
                break;
            case 4:
            case 14:
            case 15:
            case 18:
            case 21:
            case 22:
            case 24:
            case 25:
            case 65:
                ScaleSequence = true;
                break;
            case 6: // escaleras arriba
                ScalingY = 0xBE;
                ScaleSequence = true;
                break;
            case 7: // escaleras abajo
                ScalingY = 0xBE;
                ScaleSequence = true;
                _host.Player.SetWalkTarget(_host.Player.TargetX - 60, _host.Player.TargetY);
                break;
            case 8:
                _host.Player.SetPosition(249, 92);
                break;
            case 11:
                // 14f2:738a: mov word ptr [0x77f2], 9 (frame inicial fijo).
                FrameIdx = 9;
                break;
            case 16:
                _host.Player.SetPosition(324, 50);
                break;
            case 19:
            case 23:
                ScaleSequence = true;
                FrameIdx = 24;
                break;
            case 20:
                Countdown[3] = 3;
                break;
            case 26:
                _host.Player.SetPosition(324, 135);
                break;
            case 27:
                _host.Player.SetPosition(397, 84);
                break;
            case 28:
                _host.Player.SetPosition(397, 77);
                break;
            case 39:
            case 47:
                ScaleSequence = true;
                // animation.cpp:112-116: getAnimAt(hueco)._frameNo[0] de
                // _room->_locationSprites (ROOM<n>.NSP).
                FrameIdx = _host.LocationAnimation?.FrameNo(nspAnimIdx, 0) ?? 0;
                break;
            case 41:
            case 42:
                _host.Player.SetPosition(432, 78);
                break;
            case 44:
            case 46:
                _host.PlaySound(30);
                break;
            case 53:
            case 54:
                _host.Player.SetPosition(308, 160);
                break;
            case 55:
                _host.Player.SetPosition(150, 104);
                break;
            case 56:
                _host.Player.SetPosition(142, 104);
                break;
            case 57:
            case 58:
                _host.PlaySound(48);
                break;
            case 63:
                _host.Player.SetPosition(249, 92);
                _host.PhoneStatus = 1;
                break;
            default:
                break;
        }
    }

    /// <summary>
    /// `Animation::advanceAnimationFrame(hueco)`: descuenta el contador y, al
    /// llegar a cero, avanza el frame, aplica el delta del .OBT (escalado por
    /// la perspectiva de la sala) y reinicia al pasar del ultimo.
    /// </summary>
    public void AdvanceAnimationFrame(int slot)
    {
        if (slot is < 0 or >= MaxSlots)
        {
            return;
        }
        ObjRestarted = false;
        FrameAdvanced = false;

        int scale;
        if (!ScaleSequence)
        {
            scale = 1000;
        }
        else
        {
            int y = ScalingY != 0 ? ScalingY : _host.Player.Y;
            scale = RoomScaling.WalkSpeed(_host.RoomId, y, Threshold);
        }
        ScaledWalkSpeed = scale;

        if (Set is null || slot >= Set.TotalAnims)
        {
            // Sin .OBT no hay secuencia: se cancela para no bloquear el juego.
            _host.Log($"animacion: tipo {Type} sin OBT en el hueco {slot}");
            IsPlaying = false;
            _host.Player.SetWalkTargetHere();
            return;
        }

        Countdown[slot]--;
        if (Countdown[slot] >= 1)
        {
            return;
        }

        FrameAdvanced = true;
        AnimIndex[slot]++;
        int index = AnimIndex[slot];
        _host.Player.SetPosition(
            _host.Player.X + Set.DeltaX(slot, index) * ScaledWalkSpeed / 1000,
            _host.Player.Y + Set.DeltaY(slot, index) * ScaledWalkSpeed / 1000);

        if (AnimIndex[slot] == Set.NumFrames(slot))
        {
            AnimIndex[slot] = 0;
            ObjRestarted = true;
            IsPlaying = false;
            _host.Player.SetWalkTargetHere();
            FlipSprite = false;
            _host.Player.UpdateSprite();
        }
        Countdown[slot] = Set.FrameDuration(slot, AnimIndex[slot]);
    }

    /// <summary>
    /// `DarkseedEngine::nextFrame(hueco)` (darkseed.cpp:2014-2028): avanza el
    /// contador del .OBT del jugador sin aplicar deltas y devuelve el frameNo
    /// que debe dibujarse. Lo usa la sala 16 para animar al dependiente con la
    /// animacion 5 durante el pago (`room.cpp:946-949`).
    /// </summary>
    public int NextFrame(int slot)
    {
        if (slot is < 0 or >= MaxSlots || Set is null || slot >= Set.TotalAnims)
        {
            return 0;
        }
        ObjRestarted = false;
        Countdown[slot]--;
        FrameAdvanced = false;
        if (Countdown[slot] < 1)
        {
            AnimIndex[slot]++;
            FrameAdvanced = true;
            if (AnimIndex[slot] == Set.NumFrames(slot))
            {
                AnimIndex[slot] = 0;
                ObjRestarted = true;
            }
            Countdown[slot] = Set.FrameDuration(slot, AnimIndex[slot]);
        }
        return Set.FrameNo(slot, AnimIndex[slot]);
    }

    /// <summary>`_scaledWalkSpeed_maybe` del ultimo Advance (para el dibujo).</summary>
    public int ScaledWalkSpeed { get; private set; } = 1000;

    /// <summary>
    /// `Room::advanceFrame(hueco)` (room.cpp:1411-1426): avanza el contador del
    /// .OBT de `_room->_locationSprites` (ROOM&lt;n&gt;.NSP), no el de la
    /// animacion del jugador. Devuelve `_frameAdvanced`.
    /// </summary>
    public bool AdvanceLocationFrame(int slot)
    {
        FrameAdvanced = false;
        ObjRestarted = false;
        ObjectAnimation? animation = _host.LocationAnimation;
        int[] frames = _host.LocationFrame;
        int[] timers = _host.LocationFrameTimer;
        if (animation is null || slot < 0 || slot >= frames.Length ||
            slot >= animation.TotalAnims)
        {
            return false;
        }

        timers[slot]--;
        if (timers[slot] >= 1)
        {
            return false;
        }

        FrameAdvanced = true;
        frames[slot]++;
        if (frames[slot] == animation.NumFrames(slot))
        {
            frames[slot] = 0;
            ObjRestarted = true;
        }
        timers[slot] = animation.FrameDuration(slot, frames[slot]);
        return true;
    }

    /// <summary>
    /// `_locationSprites.getAnimAt(hueco)._frameNo[_locObjFrame[hueco]]`: sprite
    /// de la sala que muestra ese hueco ahora mismo.
    /// </summary>
    public int LocationFrameNo(int slot)
    {
        ObjectAnimation? animation = _host.LocationAnimation;
        int[] frames = _host.LocationFrame;
        if (animation is null || slot < 0 || slot >= frames.Length ||
            slot >= animation.TotalAnims)
        {
            return 0;
        }
        return animation.FrameNo(slot, frames[slot]);
    }

    private int FrameNo(int record, int frame) =>
        Set is not null && record < Set.TotalAnims ? Set.FrameNo(record, frame) : 0;

    private int FrameDuration(int record, int frame) =>
        Set is not null && record < Set.TotalAnims ? Set.FrameDuration(record, frame) : 0;

    private int NumFrames(int record) =>
        Set is not null && record < Set.TotalAnims ? Set.NumFrames(record) : 0;

    private int ObjectVar(int index) => _host.State.ObjectVar(index);

    private void SetObjectVar(int index, int value) => _host.State.SetObjectVar(index, value);

    private static int Bool(bool value) => value ? 1 : 0;

    /// <summary>
    /// `Animation::updateAnimation()`: un tick de la secuencia. Devuelve false
    /// cuando ya no hay animacion (equivalente a IsPlaying == false).
    /// </summary>
    public bool Update()
    {
        if (!IsPlaying && Type == 0)
        {
            return false;
        }
        Player player = _host.Player;
        int room = _host.RoomId;
        switch (Type)
        {
            case 0:
                break;
            case 1: // despertar
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else
                {
                    player.SetPosition(0xDF, 0xBE);
                    player.SetWalkTarget(0xDF, 0xBE);
                    player.UpdateSprite();
                }
                break;
            case 2: // ducha
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else
                {
                    player.SetPosition(218, 198);
                    player.SetDirection(2);
                    player.UpdateSprite();
                    player.SetWalkTarget(218, 198);
                    SetObjectVar(52, 0);
                    _host.StopSfx();
                }
                break;
            case 3: // desmayo en el exterior
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else if (_host.IsGiger)
                {
                    _host.StuffPlayer();
                }
                else
                {
                    if (_host.IsOutside && _host.State.TimeInSeconds > 61200)
                    {
                        _host.RestorePalette();
                    }
                    _host.GotoNextMorning();
                    _host.PlayDayChangeCutscene();
                }
                break;
            case 4:
            case 21:
            case 22: // cavar
                AdvanceAnimationFrame(0);
                if (FrameNo(0, AnimIndex[0]) % 5 == 3 &&
                    FrameDuration(0, AnimIndex[0]) == Countdown[0])
                {
                    _host.PlaySound(14);
                }
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else
                {
                    IsPlaying = false;
                    SetObjectVar(52, 1);
                    if (Type == 21 && ObjectVar(151) != 0)
                    {
                        if (ObjectVar(87) == 0)
                        {
                            SetObjectVar(88, 1);
                            SetObjectVar(87, 1);
                            _host.PrintText(581);
                            _host.AddItem(29);
                        }
                        else
                        {
                            _host.PrintText(582);
                        }
                    }
                    else
                    {
                        SetObjectVar(88, 1);
                        _host.PrintText(580);
                    }
                }
                break;
            case 5: // acostarse
                player.SetPosition(135, 91);
                AdvanceAnimationFrame(1);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(1, AnimIndex[1]);
                }
                else
                {
                    _host.GotoNextMorning();
                    player.SetPosition(242, 187);
                    _host.PlayDayChangeCutscene();
                }
                player.SetPosition(242, 187);
                break;
            case 6: // escaleras arriba
                if (room == 6)
                {
                    AdvanceAnimationFrame(1);
                }
                else
                {
                    AdvanceAnimationFrame(2);
                }
                if (FrameAdvanced &&
                    ((room == 6 && AnimIndex[1] == 1) || (room == 5 && AnimIndex[2] == 1)))
                {
                    _host.PlaySound(4);
                }
                if (!ObjRestarted)
                {
                    FrameIdx = room == 6 ? FrameNo(1, AnimIndex[1]) : FrameNo(2, AnimIndex[2]);
                }
                else
                {
                    if (room == 6)
                    {
                        _host.PreviousRoom = 6;
                        _host.ChangeRoom(5);
                    }
                    if (player.IsAutoWalkingToBed)
                    {
                        _host.SetPlayerTowardsBedroom();
                    }
                }
                break;
            case 7: // escaleras abajo
                if (room == 5)
                {
                    AdvanceAnimationFrame(3);
                    if (FrameAdvanced && AnimIndex[3] == 1)
                    {
                        _host.PlaySound(4);
                    }
                    if (!ObjRestarted)
                    {
                        FrameIdx = FrameNo(3, AnimIndex[3]);
                    }
                    else
                    {
                        _host.PreviousRoom = 5;
                        _host.ChangeRoom(6);
                    }
                }
                else
                {
                    AdvanceAnimationFrame(0);
                    if (FrameAdvanced && AnimIndex[0] == 1)
                    {
                        _host.PlaySound(4);
                    }
                    if (!ObjRestarted)
                    {
                        FrameIdx = FrameNo(0, AnimIndex[0]);
                    }
                }
                break;
            case 8: // llamada
            case 63:
                if (Type == 8)
                {
                    AdvanceAnimationFrame(0);
                }
                else
                {
                    AdvanceAnimationFrame(2);
                    if (_host.PhoneStatus == 1)
                    {
                        _host.PhoneStatus = 2;
                    }
                }
                if (!ObjRestarted)
                {
                    if (Type == 8)
                    {
                        FrameIdx = FrameNo(0, AnimIndex[0]);
                    }
                    else
                    {
                        if (FrameIdx == 3)
                        {
                            _host.PlaySound(56); // tono de marcado
                        }
                        FrameIdx = FrameNo(2, AnimIndex[2]);
                    }
                }
                else if (Type == 63)
                {
                    _host.PrintText(44);
                    Setup(1, 64);
                }
                else
                {
                    _host.State.SetObjectRunningCode(47, 0);
                    if (_host.State.Day == 1)
                    {
                        _host.PrintText(904);
                        SetObjectVar(47, 1);
                        SetObjectVar(46, 1);
                    }
                    else
                    {
                        SetObjectVar(51, 2);
                        SetObjectVar(47, 1);
                        _host.PrintText(922);
                    }
                    _host.WaitForSpeech();
                    Setup(1, 9);
                }
                break;
            case 9: // colgar
            case 64:
                AdvanceAnimationFrame(1);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(1, AnimIndex[1]);
                }
                else
                {
                    player.SetPosition(300, 183);
                    player.SetWalkTarget(300, 183);
                    player.SetDirection(3);
                    player.UpdateSprite();
                }
                break;
            case 11:
                AdvanceAnimationFrame(1);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(1, AnimIndex[1]);
                }
                else
                {
                    player.SetPosition(175, 200);
                    player.SetWalkTarget(175, 200);
                    player.UpdateSprite();
                    if (player.IsAutoWalkingToBed)
                    {
                        _host.SetPlayerTowardsBedroom();
                    }
                }
                break;
            case 12: // escalera derecha, subir
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else
                {
                    player.SetPosition(360, 238);
                    player.SetWalkTarget(360, 238);
                    player.SetDirection(3);
                    _host.ChangeRoom(2);
                }
                break;
            case 13:
                AdvanceAnimationFrame(1);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(1, AnimIndex[1]);
                }
                else
                {
                    player.SetPosition(450, 217);
                    player.SetWalkTarget(450, 217);
                    player.SetDirection(3);
                    player.UpdateSprite();
                }
                break;
            case 10: // escalera izquierda
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else
                {
                    _host.PreviousRoom = room;
                    _host.ChangeRoom(61);
                }
                break;
            case 14:
            case 15:
            case 24:
            case 25: // abrir puertas
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else
                {
                    player.UpdateSprite();
                    if (Type == 14)
                    {
                        if (_host.State.GetObjectRunningCode(140) == 0 || room != 6)
                        {
                            _host.PreviousRoom = room;
                            if (room == 6)
                            {
                                if (player.IsAutoWalkingToBed && ObjectVar(137) == 2)
                                {
                                    _host.WonGame();
                                    return false;
                                }
                                _host.ChangeRoom(10);
                            }
                            else if (room == 10)
                            {
                                _host.ChangeRoom(6);
                            }
                            else if (room == 11)
                            {
                                _host.ChangeRoom(player.X < 250 ? 15 : 16);
                            }
                            else
                            {
                                _host.ChangeRoom(17);
                            }
                        }
                        else
                        {
                            _host.State.SetObjectRunningCode(140, 0);
                            _host.GetPackageObject(_host.State.Day);
                        }
                    }
                    if (Type == 25)
                    {
                        _host.PreviousRoom = 33;
                        _host.ChangeRoom(34);
                    }
                }
                break;
            case 16: // bajar por la cuerda
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else
                {
                    player.SetPosition(336, 195);
                    player.SetWalkTarget(336, 195);
                    player.SetDirection(1);
                    player.UpdateSprite();
                }
                break;
            case 17: // abrir el baul con la palanca
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                if (AnimIndex[0] == 5 && FrameAdvanced)
                {
                    _host.PlaySound(31);
                    _host.PrintText(666);
                    SetObjectVar(42, ObjectVar(42) == 0 ? 1 : 3);
                }
                break;
            case 18: // empujar el baul
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                if (FrameNo(0, AnimIndex[0]) == 3 && FrameAdvanced)
                {
                    _host.PrintText(ObjectVar(22) + 662);
                    SetObjectVar(22, ObjectVar(22) + 1);
                    if (ObjectVar(22) == 3)
                    {
                        _host.LoadRoom61AWalkableLocations();
                    }
                }
                break;
            case 19: // coger el libro reservado
                FrameIdx = 24;
                if (ObjRestarted)
                {
                    IsPlaying = true;
                    SetObjectVar(46, 2);
                    _host.LibAnim(true);
                }
                break;
            case 20: // Delbert entrega la tarjeta
                AdvanceAnimationFrame(3);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(3, AnimIndex[3]);
                }
                else
                {
                    _host.AddItem(18);
                }
                break;
            case 23:
                FrameIdx = 24;
                if (ObjRestarted)
                {
                    IsPlaying = false;
                    SetObjectVar(99, 1);
                    _host.PrintText(468);
                }
                break;
            case 26: // subir por la cuerda
                AdvanceAnimationFrame(1);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(1, AnimIndex[1]);
                }
                else
                {
                    _host.PreviousRoom = room;
                    _host.ChangeRoom(13);
                }
                break;
            case 27: // entrar en el espejo
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else
                {
                    _host.PreviousRoom = room;
                    _host.ChangeRoom(38);
                }
                break;
            case 28: // salir del espejo
                AdvanceAnimationFrame(1);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(1, AnimIndex[1]);
                }
                else
                {
                    player.SetPosition(418, 170);
                    player.SetDirection(3);
                    player.UpdateSprite();
                    player.SetWalkTargetHere();
                }
                break;
            case 30:
            case 31: // beber agua
                {
                    int animIdx = Type - 30;
                    AdvanceAnimationFrame(animIdx);
                    if (FrameAdvanced && Type == 30 && AnimIndex[animIdx] == 6)
                    {
                        _host.PlaySound(35);
                    }
                    if (IsPlaying)
                    {
                        FrameIdx = FrameNo(animIdx, AnimIndex[animIdx]);
                    }
                    if (ObjRestarted && Type == 30)
                    {
                        Setup(1, 31);
                    }
                    break;
                }
            case 32:
            case 33:
            case 34: // medicina del botiquin
                {
                    SetObjectVar(112, 1);
                    int animIdx = Type - 30;
                    AdvanceAnimationFrame(animIdx);
                    if (FrameAdvanced)
                    {
                        if (Type == 33)
                        {
                            if (AnimIndex[animIdx] == 12)
                            {
                                _host.PlaySound(35);
                            }
                        }
                        else if (Type == 32)
                        {
                            if (AnimIndex[animIdx] is 1 or 18)
                            {
                                _host.PlaySound(34);
                            }
                        }
                    }
                    if (IsPlaying)
                    {
                        FrameIdx = FrameNo(animIdx, AnimIndex[animIdx]);
                    }
                    if (ObjRestarted && (Type == 32 || Type == 33))
                    {
                        Setup(Type - 29, Type + 1);
                    }
                    break;
                }
            case 35: // pagar
                AdvanceAnimationFrame(6);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(6, AnimIndex[6]);
                }
                else
                {
                    SetObjectVar(8, ObjectVar(8) + 1);
                    if (ObjectVar(8) > 2)
                    {
                        _host.RemoveItem(8);
                    }
                    SetObjectVar(138, ObjectVar(138) + 1);
                    _host.PrintText(927);
                }
                break;
            case 36:
            case 37: // romper el espejo
                {
                    int animIdx = Type - 36;
                    AdvanceAnimationFrame(animIdx);
                    FrameIdx = FrameNo(animIdx, AnimIndex[animIdx]);
                    if (FrameAdvanced && Type == 36 && FrameIdx == 4)
                    {
                        _host.PlaySound(28);
                    }
                    if (ObjRestarted)
                    {
                        if (Type == 36)
                        {
                            Setup(1, 37);
                        }
                        else
                        {
                            SetObjectVar(137, 2);
                            player.IsAutoWalkingToBed = true;
                            _host.SetPlayerTowardsBedroom();
                        }
                    }
                    break;
                }
            case 38:
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else
                {
                    _host.StuffPlayer();
                }
                break;
            case 39: // detener a Mike
                // animation.cpp:614-618: Room::advanceFrame(1) sobre _locationSprites.
                AdvanceLocationFrame(1);
                if (!ObjRestarted)
                {
                    FrameIdx = LocationFrameNo(1);
                }
                else
                {
                    // darkseed.cpp:2110: throwmikeinjail deja
                    // `_isPlayingAnimation_maybe = false` antes de cambiar de
                    // sala; si no, el tipo 39 se repetiria en la carcel.
                    IsPlaying = false;
                    _host.ThrowMikeInJail();
                }
                break;
            case 40: // dar la tarjeta al policia
                AdvanceAnimationFrame(1);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(1, AnimIndex[1]);
                }
                else
                {
                    _host.PrintText(61);
                    _host.WaitTicks(60);
                    _host.PreviousRoom = room;
                    player.SetPosition(240, 200);
                    player.UpdateSprite();
                    IsPlaying = false;
                    // animation.cpp:636: changeToRoom(15, true).
                    _host.ChangeRoomDirect(15);
                    _host.RemoveItem(41);
                    _host.RemoveItem(18);
                    _host.State.SetMoveObjectRoom(41, 255);
                }
                break;
            case 41:
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else
                {
                    _host.PreviousRoom = room;
                    _host.ChangeRoom(7);
                }
                break;
            case 42: // salir del espejo (Giger)
                AdvanceAnimationFrame(1);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(1, AnimIndex[1]);
                }
                else
                {
                    player.SetPosition(456, 173);
                    player.SetDirection(3);
                    player.UpdateSprite();
                    player.SetWalkTargetHere();
                }
                break;
            case 43:
            case 44:
            case 45:
            case 46: // palanca
                {
                    int slot = (Type == 44 || Type == 46) ? 1 : 0;
                    AdvanceAnimationFrame(slot);
                    FrameIdx = FrameNo(slot, AnimIndex[slot]);
                    if (FrameAdvanced && AnimIndex[slot] == 3)
                    {
                        _host.PlaySound(8);
                    }
                    if (!ObjRestarted || (Type != 46 && Type != 44))
                    {
                        if (Type == 45)
                        {
                            SetObjectVar(117, 1);
                        }
                        else if (ObjRestarted)
                        {
                            if (ObjectVar(71) == 2 && ObjectVar(44) != 0)
                            {
                                _host.PrintText(896);
                                SetObjectVar(57, 1);
                            }
                            else
                            {
                                _host.PrintText(897);
                            }
                        }
                    }
                    else
                    {
                        _host.PlayDeathMusic();
                        _host.PlaySound(6);
                        _host.StuffPlayer();
                    }
                    break;
                }
            case 47: // Mike lanza el palo
                // Room::mikeStickThrowAnim (room.cpp:1428-1438): hueco 2 de
                // _locationSprites y, al acabar, objectVar[79] = 1 y el palo
                // (objeto 19) sale del inventario hacia la sala 100.
                AdvanceLocationFrame(2);
                if (!ObjRestarted)
                {
                    FrameIdx = LocationFrameNo(2);
                }
                else
                {
                    SetObjectVar(79, 1);
                    IsPlaying = false;
                    _host.RemoveItem(19);
                    _host.State.SetMoveObjectRoom(19, 100);
                }
                break;
            case 48:
            case 49:
            case 50:
            case 51:
            case 52: // abrir/cerrar armarios y horno
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else
                {
                    if (Type == 52)
                    {
                        SetObjectVar(108, ObjectVar(108) == 0 ? 1 : 0);
                    }
                    else
                    {
                        int index = 56 + Type;
                        SetObjectVar(index, ObjectVar(index) == 0 ? 1 : 0);
                    }
                    _host.PlaySound(42);
                }
                break;
            case 53:
            case 54:
            case 55:
            case 56: // escaleras de la comisaria
                {
                    int slot = (Type - 53) & 1;
                    AdvanceAnimationFrame(slot);
                    if (!ObjRestarted)
                    {
                        FrameIdx = FrameNo(slot, AnimIndex[slot]);
                    }
                    else
                    {
                        switch (Type)
                        {
                            case 53:
                                _host.PreviousRoom = room;
                                _host.ChangeRoom(6);
                                break;
                            case 54:
                                player.SetPosition(322, 220);
                                player.SetWalkTargetHere();
                                player.SetDirection(2);
                                player.UpdateSprite();
                                break;
                            case 55:
                                _host.PreviousRoom = room;
                                _host.ChangeRoom(15);
                                break;
                            case 56:
                                player.SetPosition(162, 206);
                                player.SetWalkTargetHere();
                                player.SetDirection(2);
                                player.UpdateSprite();
                                break;
                        }
                    }
                    if (Type == 55 && FrameAdvanced && AnimIndex[slot] == 4)
                    {
                        _host.PlaySound(1);
                    }
                }
                break;
            case 57:
            case 58:
                AdvanceAnimationFrame((Type - 57) & 1);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else if (Type == 57)
                {
                    _host.PreviousRoom = room;
                    _host.ChangeRoom(room == 41 ? 44 : 41);
                }
                else
                {
                    player.SetDirection(2);
                }
                break;
            case 59: // usar el trozo de espejo
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else
                {
                    player.SetDirection(1);
                    player.UpdateSprite();
                }
                if (FrameAdvanced && FrameIdx == 3)
                {
                    _host.PlaySound(26);
                }
                break;
            case 60: // encender el ordenador alienigena
                // animation.cpp:782-788: Room::advanceFrame(0).
                AdvanceLocationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = LocationFrameNo(0);
                }
                else
                {
                    IsPlaying = false;
                    SetObjectVar(187, 1);
                }
                break;
            case 61: // apagar el ordenador alienigena
                // animation.cpp:790-797: Room::advanceFrame(1).
                AdvanceLocationFrame(1);
                if (!ObjRestarted)
                {
                    FrameIdx = LocationFrameNo(1);
                }
                else
                {
                    IsPlaying = false;
                }
                SetObjectVar(187, 0);
                break;
            case 62: // golpear la taza contra los barrotes
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else
                {
                    bool hasCard = _host.State.GetMoveObjectRoom(18) == 250 ||
                                   _host.HasItem(18);
                    if (hasCard)
                    {
                        IsPlaying = false;
                        _host.State.SetObjectRunningCode(53, 1);
                        Load("copcard.nsp");
                        AnimIndex[0] = 0;
                        Countdown[0] = 3;
                        SetObjectVar(1, 2000);
                    }
                    else
                    {
                        _host.PrintLangText("kI18N_TheCopsIgnoreYourDemandsText");
                    }
                }
                if (FrameAdvanced && FrameIdx == 1)
                {
                    _host.PlaySound(22);
                }
                break;
            case 65:
                AdvanceAnimationFrame(0);
                if (!ObjRestarted)
                {
                    FrameIdx = FrameNo(0, AnimIndex[0]);
                }
                else
                {
                    player.UpdateSprite();
                }
                break;
            default:
                _host.Log($"animacion: tipo {Type} sin portar");
                IsPlaying = false;
                break;
        }
        return IsPlaying;
    }

    /// <summary>
    /// Dibujo del jugador animado (darkseed.cpp:1245-1490). Devuelve las
    /// entradas que el motor debe poner en la cola de dibujo; la lista vacia
    /// significa que este frame no dibuja al jugador.
    /// </summary>
    public List<AnimationSprite> BuildDrawList()
    {
        var list = new List<AnimationSprite>();
        int room = _host.RoomId;
        Threshold = RoomScaling.SpriteYScalingThreshold;

        if (room is 0x22 or 0x13 or 0x14 or 0x15 or 0x16 ||
            _host.State.ObjectVar(141) == 9 ||
            (room == 0x35 && _host.State.ObjectVar(45) == 2))
        {
            return list;
        }

        Player player = _host.Player;
        SpriteSet playerSet = _host.PlayerSpriteSet;

        if (IsPlaying && Type is 60 or 61)
        {
            SpriteSet? locationSet = _host.LocationAnimation?.Set;
            if (locationSet is not null && FrameIdx >= 0 && FrameIdx < locationSet.Sprites.Length)
            {
                Sprite sprite = locationSet.Sprites[FrameIdx];
                list.Add(new AnimationSprite(locationSet, FrameIdx, 431, 66,
                                             sprite.Width, sprite.Height, false, 255));
            }
        }

        // darkseed.cpp:1250: con la cinta puesta (_objectVar[21] != 0) el
        // jugador parpadea. En los frames con el contador par no se dibuja
        // NADA del jugador (ni el idle ni los sprites de la animacion); el
        // sprite de localizacion de los tipos 60/61 ya se ha anadido antes.
        if (_host.State.ObjectVar(21) != 0 &&
            (_host.HeadacheMessageCounter & 1) == 0)
        {
            return list;
        }

        if (!IsPlaying || Type is 19 or 23)
        {
            // `_player->getSprite(_player->_frameIdx)`: el frame de caminar o
            // de estar quieto, no el indice de la animacion.
            int frame = Math.Clamp(player.SpriteIndex, 0, playerSet.Sprites.Length - 1);
            Sprite sprite = playerSet.Sprites[frame];
            (int w, int h) = RoomScaling.ScaledSize(room, player.Y, sprite.Width,
                                                    sprite.Height, Threshold);
            // `(currentRoomNumber != 53) || (_objectVar[79] != 2)`.
            bool hidden = room == 53 && _host.State.ObjectVar(79) == 2;
            if (!hidden)
            {
                list.Add(new AnimationSprite(playerSet, frame,
                                             player.X - w / 2, player.Y - h,
                                             w, h, player.Mirrored,
                                             240 - player.Y));
            }
            return list;
        }

        if (Type == 37)
        {
            const int frame = 26;
            Sprite sprite = playerSet.Sprites[frame];
            (int w, int h) = RoomScaling.ScaledSize(room, player.Y, sprite.Width,
                                                    sprite.Height, Threshold);
            list.Add(new AnimationSprite(playerSet, frame, player.X, player.Y - h,
                                         w, h, FlipSprite, 240 - player.Y));
        }
        if (Type is 39 or 59 or 60 or 61)
        {
            const int frame = 26;
            Sprite sprite = playerSet.Sprites[frame];
            (int w, int h) = RoomScaling.ScaledSize(room, player.Y, sprite.Width,
                                                    sprite.Height, Threshold);
            list.Add(new AnimationSprite(playerSet, frame, player.X - w / 2,
                                         player.Y - h, w, h, FlipSprite,
                                         240 - player.Y));
            if (Type is 60 or 61)
            {
                Threshold = 240;
                return list;
            }
        }
        if (Type == 18)
        {
            Threshold = _host.State.ObjectVar(22) switch
            {
                0 => 0xCB,
                1 => 0xCB,
                2 => 0xC4,
                _ => 0xAF,
            };
        }

        ObjectAnimation? animation = Set;
        SpriteSet? animSet = animation?.Set;
        if (animSet is null || !animation!.ContainsSpriteAt(FrameIdx))
        {
            return list;
        }

        int scale = RoomScaling.WalkSpeed(room,
            ScalingY != 0 ? ScalingY : player.Y, Threshold);
        Sprite animSprite = animSet.Sprites[FrameIdx];
        int animW = animSprite.Width * scale / RoomScaling.ScaleBase;
        int animH = animSprite.Height * scale / RoomScaling.ScaleBase;
        int depth = 240 - player.Y;

        if (Type == 3)
        {
            // El desmayo dibuja el frame actual con la escala del siguiente.
            (int nextW, int nextH) = animation.ContainsSpriteAt(FrameIdx + 1)
                ? RoomScaling.ScaledSize(room, player.Y,
                                         animSet.Sprites[FrameIdx + 1].Width,
                                         animSet.Sprites[FrameIdx + 1].Height,
                                         Threshold)
                : (animW, animH);
            list.Add(new AnimationSprite(animSet, FrameIdx,
                                         player.X - (animW + nextW) / 2,
                                         player.Y - animH, animW, animH, false, depth));
            return list;
        }

        if (!ScaleSequence)
        {
            switch (Type)
            {
                case 17: // abrir el baul
                case 62: // sargento en la celda
                    list.Add(new AnimationSprite(animSet, FrameIdx,
                                                 player.X - animSprite.Width / 2,
                                                 player.Y - animSprite.Height,
                                                 animSprite.Width, animSprite.Height,
                                                 FlipSprite, depth));
                    break;
                case 5:
                case 1: // cama
                    {
                        int x = 0xA6, y = 0x69;
                        if (FrameIdx < 4)
                        {
                            x = 0x75;
                            y = 0x71;
                        }
                        else if (FrameIdx == 4)
                        {
                            x = 0x75;
                        }
                        else if (FrameIdx == 7)
                        {
                            y = 0x5B;
                        }
                        list.Add(new AnimationSprite(animSet, FrameIdx, x, y,
                                                     animSprite.Width,
                                                     animSprite.Height,
                                                     FlipSprite, depth));
                        break;
                    }
                case 43:
                case 44:
                    list.Add(new AnimationSprite(animSet, FrameIdx, 303, 105,
                                                 animSprite.Width, animSprite.Height,
                                                 FlipSprite, depth));
                    break;
                case 45:
                case 46:
                    list.Add(new AnimationSprite(animSet, FrameIdx, 446, 124,
                                                 animSprite.Width, animSprite.Height,
                                                 FlipSprite, depth));
                    break;
                case 36:
                    list.Add(new AnimationSprite(animSet, FrameIdx, 339, 78,
                                                 animSprite.Width, animSprite.Height,
                                                 FlipSprite, depth));
                    break;
                case 59:
                    list.Add(new AnimationSprite(animSet, FrameIdx, 433, 91,
                                                 animSprite.Width, animSprite.Height,
                                                 FlipSprite, depth));
                    break;
                case 37:
                    list.Add(new AnimationSprite(animSet, FrameIdx, 428, 78,
                                                 animSprite.Width, animSprite.Height,
                                                 FlipSprite, depth));
                    break;
                case 10:
                case 11:
                    list.Add(new AnimationSprite(animSet, FrameIdx, 118, 62,
                                                 animSprite.Width, animSprite.Height,
                                                 false, depth));
                    break;
                case 12:
                case 13:
                    list.Add(new AnimationSprite(animSet, FrameIdx, 407, 73,
                                                 animSprite.Width, animSprite.Height,
                                                 false, depth));
                    break;
                case 20:
                    list.Add(new AnimationSprite(animSet, FrameIdx,
                                                 player.X - animSprite.Width / 2 - 4,
                                                 player.Y - animSprite.Height,
                                                 animSprite.Width, animSprite.Height,
                                                 FlipSprite, depth));
                    break;
                case 40: // Delbert: cuerpo + piernas
                    list.Add(new AnimationSprite(animSet, FrameIdx, 373, 99,
                                                 animSprite.Width, animSprite.Height,
                                                 FlipSprite, depth));
                    if (animation.ContainsSpriteAt(12))
                    {
                        Sprite legs = animSet.Sprites[12];
                        list.Add(new AnimationSprite(animSet, 12, 373,
                                                     99 + animSprite.Height,
                                                     legs.Width, legs.Height,
                                                     FlipSprite, depth));
                    }
                    break;
                case 35:
                    list.Add(new AnimationSprite(animSet, FrameIdx,
                                                 player.X - 10,
                                                 player.Y - animSprite.Height,
                                                 animSprite.Width, animSprite.Height,
                                                 FlipSprite, depth));
                    break;
                case 53:
                case 54:
                case 55:
                case 56:
                    list.Add(new AnimationSprite(animSet, FrameIdx, player.X,
                                                 player.Y, animSprite.Width,
                                                 animSprite.Height, FlipSprite,
                                                 depth));
                    break;
                case 57:
                case 58:
                    {
                        (int sx, int sy) = room == 41 ? (295, 46) : (344, 57);
                        list.Add(new AnimationSprite(animSet, FrameIdx, sx, sy,
                                                     animSprite.Width,
                                                     animSprite.Height,
                                                     FlipSprite, depth));
                        break;
                    }
                case 48:
                case 49:
                case 50:
                case 51:
                case 52: // abrir/cerrar armarios y horno
                    list.Add(new AnimationSprite(animSet, FrameIdx,
                                                 player.X - animSprite.Width / 2,
                                                 player.Y - animSprite.Height,
                                                 animSprite.Width, animSprite.Height,
                                                 FlipSprite, depth));
                    break;
                case 30:
                case 31:
                case 32:
                case 33:
                case 34: // beber en el baño
                    list.Add(new AnimationSprite(animSet, FrameIdx, 448, 97,
                                                 animSprite.Width, animSprite.Height,
                                                 FlipSprite, depth));
                    if (animation.ContainsSpriteAt(0))
                    {
                        Sprite legs = animSet.Sprites[0];
                        list.Add(new AnimationSprite(animSet, 0, 451, 160,
                                                     legs.Width, legs.Height,
                                                     FlipSprite, depth));
                    }
                    break;
                default:
                    list.Add(new AnimationSprite(animSet, FrameIdx, player.X,
                                                 player.Y, animSprite.Width,
                                                 animSprite.Height, FlipSprite,
                                                 depth));
                    break;
            }
        }
        else
        {
            switch (Type)
            {
                case 6:
                    // darkseed.cpp:1406-1415: profundidad 0xFF, no 240-y.
                    list.Add(new AnimationSprite(animSet, FrameIdx,
                                                 player.X - animW / 2,
                                                 player.Y - animH, animW, animH,
                                                 FlipSprite, 255));
                    break;
                case 22:
                    list.Add(new AnimationSprite(animSet, FrameIdx,
                                                 player.X - ScaledWalkSpeed * 30 / 1000,
                                                 player.Y - animH, animW, animH,
                                                 FlipSprite, depth));
                    break;
                case 4:
                case 21:
                    list.Add(new AnimationSprite(animSet, FrameIdx,
                                                 player.X - ScaledWalkSpeed * 95 / 1000,
                                                 player.Y - animH, animW, animH,
                                                 FlipSprite, depth));
                    break;
                case 39:
                    {
                        SpriteSet? locationSet = _host.LocationAnimation?.Set;
                        if (locationSet is not null && FrameIdx >= 0 &&
                            FrameIdx < locationSet.Sprites.Length)
                        {
                            Sprite sprite = locationSet.Sprites[FrameIdx];
                            int spriteX = 110;
                            int spriteY = player.Y;
                            if (room == 10)
                            {
                                spriteX = 330;
                                spriteY = 224;
                            }
                            (int w, int h) = RoomScaling.ScaledSize(
                                room, spriteY, sprite.Width, sprite.Height,
                                Threshold);
                            list.Add(new AnimationSprite(locationSet, FrameIdx,
                                                         spriteX - w / 2,
                                                         spriteY - h, w, h,
                                                         FlipSprite, depth));
                        }
                        break;
                    }
                case 47:
                    {
                        // darkseed.cpp:1454-1467: usa _locationSprites, no el .NSP
                        // de la animacion del jugador.
                        SpriteSet? locationSet = _host.LocationAnimation?.Set;
                        if (locationSet is not null && FrameIdx >= 0 &&
                            FrameIdx < locationSet.Sprites.Length)
                        {
                            Sprite sprite = locationSet.Sprites[FrameIdx];
                            (int w, int h) = RoomScaling.ScaledSize(
                                room, player.Y, sprite.Width, sprite.Height,
                                Threshold);
                            list.Add(new AnimationSprite(locationSet, FrameIdx,
                                                         player.X - w / 2,
                                                         player.Y - h, w, h,
                                                         FlipSprite, depth));
                        }
                        break;
                    }
                default:
                    list.Add(new AnimationSprite(animSet, FrameIdx,
                                                 player.X - animW / 2,
                                                 player.Y - animH, animW, animH,
                                                 FlipSprite, depth));
                    break;
            }
        }

        // Apertura de puertas (tipo 14): el marco se dibuja aparte.
        if (IsPlaying && Type == 14 && AnimIndex[0] > 1)
        {
            if (_host.State.GetObjectRunningCode(140) == 0 || room != 6)
            {
                int frame = -1, dx = 0, dy = 0;
                if (room == 6)
                {
                    frame = player.IsAutoWalkingToBed ? 8 : 2;
                    dx = 132;
                    dy = 70;
                }
                else if (room == 11)
                {
                    frame = 6;
                    dx = 369;
                    dy = 119;
                }
                else if (room == 12)
                {
                    frame = 7;
                    dx = 252;
                    dy = 121;
                }
                if (frame >= 0 && animation.ContainsSpriteAt(frame))
                {
                    Sprite door = animSet.Sprites[frame];
                    list.Add(new AnimationSprite(animSet, frame, dx, dy,
                                                 door.Width, door.Height,
                                                 FlipSprite, 255));
                }
            }
            else if (animation.ContainsSpriteAt(3))
            {
                Sprite door = animSet.Sprites[3];
                list.Add(new AnimationSprite(animSet, 3, 132, 70,
                                             door.Width, door.Height,
                                             FlipSprite, 255));
            }
        }
        return list;
    }
}

/// <summary>Una entrada de dibujo producida por <see cref="PlayerAnimation"/>.</summary>
public readonly record struct AnimationSprite(
    SpriteSet Set, int Frame, int X, int Y, int Width, int Height,
    bool Mirrored, int Depth);

/// <summary>
/// Dependencias del motor de animacion con el resto del juego. El original
/// llama directamente a `DarkseedEngine`; aqui se aisla para que
/// Darkseed.Core siga sin depender de raylib.
/// </summary>
public interface IPlayerAnimationHost
{
    Player Player { get; }
    GameState State { get; }
    SpriteSet PlayerSpriteSet { get; }
    int RoomId { get; }
    bool IsGiger { get; }
    bool IsOutside { get; }
    int PhoneStatus { get; set; }
    int PreviousRoom { get; set; }

    /// <summary>`_headAcheMessageCounter & 1` (parpadeo de la cinta).</summary>
    int HeadacheMessageCounter { get; }

    void ChangeRoom(int room);

    /// <summary>
    /// `changeToRoom(room, true)`: entra sin recolocar por la tabla de areas
    /// (animation.cpp:636, darkseed.cpp:218).
    /// </summary>
    void ChangeRoomDirect(int room);
    void GotoNextMorning();
    void PlayDayChangeCutscene();
    void PrintText(int line);
    void PrintLangText(string key);
    void PlaySound(int sfx);
    void PlayDeathMusic();
    void StopSfx();
    void WaitForSpeech();
    void WaitTicks(int ticks);
    void AddItem(int obj);
    void RemoveItem(int obj);
    bool HasItem(int obj);
    void ThrowMikeInJail();
    void GetPackageObject(int day);
    void StuffPlayer();
    void RestorePalette();
    void WonGame();
    void LibAnim(bool pickingUpReservedBook);
    void LoadRoom61AWalkableLocations();
    void SetPlayerTowardsBedroom();
    void Log(string message);

    /// <summary>
    /// `_room->_locationSprites` (room.cpp:257): el .NSP de la sala
    /// (ROOM&lt;n&gt;.NSP con su .OBT). Es el set que usan los tipos 39, 47, 60 y 61.
    /// </summary>
    ObjectAnimation? LocationAnimation { get; }

    /// <summary>`_locObjFrame[30]`.</summary>
    int[] LocationFrame { get; }

    /// <summary>`_locObjFrameTimer[30]`.</summary>
    int[] LocationFrameTimer { get; }
}
