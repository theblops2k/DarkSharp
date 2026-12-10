namespace Darkseed.Core;

/// <summary>
/// Resultado de ejecutar una accion de usecode. El motor original escribe
/// directamente en el estado y en la consola; aqui se devuelve lo que hay que
/// aplicar (texto, variables, inventario, PIC a pantalla completa, sala).
/// </summary>
public sealed class UsecodeResult
{
    /// <summary>Linea final para el cuadro de dialogo.</summary>
    public string? Message { get; set; }

    /// <summary>PIC a pantalla completa (se muestra en (0x45, 0x28)).</summary>
    public string? FullscreenPicture { get; set; }

    /// <summary>Objetos que se anaden al inventario (recogida, paquetes...).</summary>
    public List<int> InventoryAdd { get; } = [];

    /// <summary>Objetos que salen del inventario (se dejan en la sala).</summary>
    public List<int> InventoryRemove { get; } = [];

    /// <summary>Objeto que desaparece de la sala (removeObjectFromRoom).</summary>
    public int? Consumed { get; set; }

    /// <summary>Cambio de sala inmediato (obj 82).</summary>
    public int? NewRoom { get; set; }

    /// <summary>SFX pedido (aun sin sistema de sonido).</summary>
    public int? Sound { get; set; }

    /// <summary>Cosas que el original hace y el port todavia no (animaciones...).</summary>
    public List<string> Pending { get; } = [];
}

/// <summary>
/// Puertos de `DarkseedEngine::lookCode` (darkseed.cpp:1714) y
/// `UseCode::useCode` (usecode.cpp:159). Las ramas especiales van antes de las
/// tablas por objeto; cuando el original lanza una animacion, musica o
/// cutscene se anota en <see cref="UsecodeResult.Pending"/>.
/// </summary>
public sealed partial class Usecode
{
    private readonly ObjectCatalog _catalog;
    private readonly TextTable _texts;
    private readonly ObjectResponses _responses;
    private readonly ItemResponses _items = ItemResponses.LoadDefault();
    private readonly LangText _lang = LangText.LoadDefault();

    /// <summary>Contador de respuestas genericas (usecode.cpp:1557).</summary>
    private int _genericResponseCounter;

    /// <summary>Tabla por objeto de cada modo de inventario (darkseed.cpp:1543-1640).</summary>
    private static readonly Dictionary<int, string> ItemTables = new()
    {
        [5] = "crowBarTextTbl",
        [6] = "journalTextTbl",
        [12] = "journalTextTbl",
        [29] = "journalTextTbl",
        [8] = "moneyTextTbl",
        [10] = "libraryCardTextTbl",
        [11] = "bobbyPinTextTbl",
        [13] = "keysTextTbl",
        [26] = "keysTextTbl",
        [14] = "glovesTextTbl",
        [16] = "binocularsTextTbl",
        [17] = "shovelTextTbl",
        [18] = "delbertsCardTextTbl",
        [19] = "stickTextTbl",
        [20] = "axeHandleTextTbl",
        [23] = "ropeTextTbl",
        [24] = "microFilmTextTbl",
        [25] = "specialHammerTextTbl",
        [27] = "specialHammerTextTbl",
        [28] = "gunTextTbl",
        [35] = "watchTextTbl",
    };

    public Usecode(ObjectCatalog catalog, TextTable texts, ObjectResponses responses)
    {
        _catalog = catalog;
        _texts = texts;
        _responses = responses;
    }

    private int _lastTextIndex = -1;
    private string? _lastText;

    /// <summary>
    /// Console::printTosText guarda el indice exacto del texto para lanzar su
    /// voz (`texto+1.VOC`). El port formatea mensajes, asi que hay que recordar
    /// el ultimo indice pedido a <see cref="T"/>: buscar por contenido falla
    /// cuando TOSTEXT.BIN repite una cadena (p. ej. 562/566, 752/948,
    /// 481/548), porque `FindIndex` devuelve siempre la primera.
    /// </summary>
    private string T(int index)
    {
        string text = _texts.GetString(index).TrimEnd();
        _lastTextIndex = index;
        _lastText = text;
        return text;
    }

    /// <summary>Indice de voz si el mensaje es exactamente el ultimo T(indice).</summary>
    public int? SpeechIndexFor(string? message) =>
        message is not null && _lastText is not null && message == _lastText
            ? _lastTextIndex
            : null;

    private void ResetSpeechTracking()
    {
        _lastTextIndex = -1;
        _lastText = null;
    }

    private string Name(int objNum) => _catalog.GetName(objNum);

    /// <summary>lookCode: modo mirar (7da2 == 3).</summary>
    public UsecodeResult Look(int obj, GameState state, bool giger, bool inInventoryBar)
    {
        ResetSpeechTracking();
        var r = new UsecodeResult();
        int v(int i) => state.ObjectVar(i);

        if (obj == 71 && v(71) == 2)
        {
            r.Message = "You see the car keys in the ignition.";
            return r;
        }
        if (obj == 189)
        {
            r.Message = "You see the iron bars of your cell.";
            return r;
        }
        if (obj == 141)
        {
            r.Message = "You see Delbert, not much to look at.";
            return r;
        }
        if (obj == 42)
        {
            switch (v(42))
            {
                case 0:
                case 4:
                    r.Message = T(652);
                    break;
                case 1:
                    r.Message = T(659);
                    state.SetObjectVar(42, 2);
                    break;
                case 2:
                    r.Message = T(659);
                    break;
                case 3:
                    r.Message = T(658);
                    break;
            }
            return r;
        }
        if (obj == 101)
        {
            switch (v(101))
            {
                case 0:
                case 4:
                    r.Message = T(732);
                    break;
                case 1:
                case 2:
                    r.Message = T(734);
                    state.SetObjectVar(101, 2);
                    break;
                case 3:
                    r.Message = T(735);
                    break;
            }
            return r;
        }
        if (obj == 25)
        {
            if (v(80) > 1)
            {
                if (v(25) == 0 || v(25) == 100)
                {
                    r.Message = T(691);
                }
                else if (v(25) == 1 || v(25) == 2)
                {
                    state.SetObjectVar(25, 2);
                    r.Message = T(697);
                }
                else
                {
                    r.Message = T(693);
                }
            }
            return r;
        }
        if (obj == 138)
        {
            r.Message = "You see the clerk.";
            return r;
        }
        if (obj == 86 && v(86) != 0)
        {
            r.Message = "You see the open glove box.";
            return r;
        }
        if (obj == 9)
        {
            // darkseed.cpp:1788-1794 / usecode.cpp:194-198: papel fuera del
            // juego (sala 100).
            r.Consumed = 9;
            state.SetMoveObjectRoom(9, 100);
            r.FullscreenPicture = "paper_c.pic";
            return r;
        }
        if (obj == 30)
        {
            // darkseed.cpp:1795-1801: la nota sale del juego (sala 100).
            state.SetObjectVar(30, 1);
            r.Consumed = 30;
            state.SetMoveObjectRoom(30, 100);
            r.FullscreenPicture = "note_c.pic";
            return r;
        }
        if (obj == 194)
        {
            r.Message = v(53) == 2 ? T(494) : T(496);
            return r;
        }
        if (obj > 103 && obj < 111)
        {
            int baseIdx = 370;
            if (obj == 108)
            {
                baseIdx = 382;
            }
            else if (obj == 110)
            {
                baseIdx = 388;
            }
            r.Message = T(baseIdx + v(obj) * 2);
            return r;
        }
        if (obj == 137)
        {
            r.Message = v(30) == 0 ? T(293) : T(295);
            return r;
        }
        if (obj == 59)
        {
            r.Message = v(59) == 2 ? T(408) : T(31);
        }
        if (obj == 78)
        {
            r.Message = v(78) == 2 ? T(408) : T(406);
        }
        if (obj == 48 && v(48) == 0)
        {
            r.Pending.Add("seq:sargo");
            return r;
        }
        if (obj == 35 && inInventoryBar)
        {
            r.Message = v(35) == 0 ? T(670) : PrintTime(state);
            return r;
        }
        if (obj == 46)
        {
            r.Message = v(46) == 1 ? T(538) : T(536);
        }
        if (obj == 84)
        {
            r.Message = T(565);
        }
        if (obj == 14 && v(86) == 0)
        {
            return r;
        }
        if (obj == 51)
        {
            if (v(187) == 0)
            {
                r.Message = T(851);
            }
            else if (v(51) == 0)
            {
                r.Message = T(853);
                state.SetObjectVar(51, 1);
                r.Pending.Add("seq:keeper");
                state.SetObjectRunningCode(72, 1);
                r.InventoryAdd.Add(24);
                r.Message = T(959);
            }
            else
            {
                r.Message = T(960);
            }
        }
        if (obj == 55)
        {
            r.Message = T(776);
            r.FullscreenPicture = "diagram.pic";
            return r;
        }
        if (obj == 34)
        {
            state.SetObjectVar(34, 1);
            r.FullscreenPicture = giger ? "gbprint1.pic" : "bprint1.pic";
            return r;
        }
        if (obj == 18 && inInventoryBar)
        {
            r.FullscreenPicture = giger ? "gbcard01.pic" : "cbcard01.pic";
            return r;
        }
        if (obj == 6 && inInventoryBar)
        {
            r.FullscreenPicture = giger ? "gdiary.pic" : "cdiary.pic";
            state.SetObjectVar(6, 1);
            return r;
        }
        if (obj == 12)
        {
            if (inInventoryBar)
            {
                r.FullscreenPicture = giger ? "gjourn01.pic" : "cjourn01.pic";
                state.SetObjectVar(12, 2);
            }
            else
            {
                r.Message = v(12) < 2 ? T(567) : T(566);
            }
            return r;
        }
        if (obj == 29)
        {
            r.FullscreenPicture = giger ? "gjour201.pic" : "cjour201.pic";
            if (v(29) == 0)
            {
                state.SetObjectVar(29, 1);
            }
            return r;
        }
        if (obj == 10)
        {
            r.FullscreenPicture = giger ? "glcard.pic" : "clcard.pic";
            return r;
        }
        if (obj == 100)
        {
            if (v(100) == 0)
            {
                r.Message = T(139);
                state.SetObjectVar(100, 1);
            }
            else if (v(100) == 1 || v(100) == 2)
            {
                state.SetObjectVar(100, 2);
                r.Message = T(141);
            }
            else if (v(100) == 3)
            {
                r.Message = T(143);
            }
            return r;
        }
        if (obj == 103)
        {
            r.Message = PrintTime(state);
        }
        if (!inInventoryBar && obj != 77)
        {
            int eye = _responses.Look(obj);
            if (eye is > ObjectResponses.NoText and < ObjectResponses.Generic)
            {
                r.Message = T(eye);
            }
            else if (eye == ObjectResponses.Generic)
            {
                // usecode.cpp:312/1555-1720: 999 no es un indice de TOSTEXT,
                // es la respuesta generica que cicla con el contador.
                r.Message = GenericResponse(3, obj, 999).Message;
            }
            return r;
        }
        r.Message = $"You see the {Name(obj)}.";
        return r;
    }

    /// <summary>
    /// printTime(): 958 + "h: mm a.m./p.m.". El reloj del original avanza con
    /// el bucle de sala; aqui se usa <see cref="GameState.TimeInSeconds"/>.
    /// </summary>
    public string PrintTime(GameState state)
    {
        int hour = state.TimeInSeconds / 3600;
        bool am = hour < 12;
        if (hour > 12)
        {
            hour -= 12;
        }
        return $"{T(958)} {hour}: {state.TimeInSeconds / 60 % 60:00} " +
               (am ? "a.m." : "p.m.");
    }

    /// <summary>
    /// handleObjCollision con un objeto en la mano (darkseed.cpp:1517-1640):
    /// cada objeto tiene su propia rutina (useCrowBar, useCodeMoney,
    /// useCodeNewspaper, useCodeJournal...). Los modos con rutina propia se
    /// despachan aqui; el resto usa genericResponse con la tabla del modo.
    /// </summary>
    public UsecodeResult UseItem(int mode, int obj, bool overItem,
                                 GameState state, int room = 0)
    {
        ResetSpeechTracking();
        // Objeto sobre otro objeto de la barra (darkseed.cpp:1523-1544).
        if (overItem)
        {
            return UseItemOverItem(mode, obj, state);
        }
        switch (mode)
        {
            case 5:
                return UseCrowBar(obj, state);
            case 6:
            case 12:
            case 29:
                return UseJournal(mode, obj, state);
            case 7:
            case 36:
            case 37:
            case 38:
            case 39:
            case 40:
                return UseShopItems(mode, obj, state);
            case 8:
                return UseMoney(obj, state);
            case 9:
                return UseNewspaper(obj);
            case 10:
                return UseLibraryCard(obj, state);
            case 11:
                return UseBobbyPin(obj, state);
            case 13:
            case 26:
                return UseKeys(mode, obj, state);
            case 14:
                return UseGloves(obj, state);
            case 15:
                return UseMirrorShard(obj, state);
            case 16:
                return UseBinoculars(obj, room, state);
            case 17:
                return UseShovel(obj);
            case 18:
                return UseDelbertsCard(obj);
            case 19:
                return UseStick(obj);
            case 20:
                return UseAxeHandle(obj);
            case 23:
                return UseRope(obj, state);
            case 24:
                return UseMicroFilm(obj, state);
            case 25:
            case 27:
                return UseSpecialHammer(mode, obj, state);
            case 28:
                return UseGun(obj);
            case 30:
                return UseMoversNote(obj, state);
            case 34:
                return UseBluePrints(obj, state);
            case 35:
                return UseWatch(obj, state);
            case 41:
                return UseTinCup(obj);
            case 85:
                return UseEmptyUrn(obj);
        }
        if (ItemTables.TryGetValue(mode, out string? table))
        {
            return GenericResponse(mode, obj, _items.Get(table, obj));
        }
        var r = new UsecodeResult { Message = "" };
        string name = CursorModes.Name((ActionMode)mode);
        r.Pending.Add($"usar {name} con objeto {obj} (sin rutina en el original)");
        return r;
    }

    /// <summary>
    /// Uso de un objeto sobre otro de la barra (darkseed.cpp:1524-1544): casi
    /// todo acaba en `genericResponse(..., 999)`, salvo el montaje del martillo
    /// (palo + mango con `objectVar[25] &gt; 99`, textos 969/695).
    /// </summary>
    private UsecodeResult UseItemOverItem(int mode, int obj, GameState state)
    {
        bool stickHammer = (mode == 25 && obj == 19) || (mode == 19 && obj == 25);
        if (state.ObjectVar(80) >= 2 && stickHammer)
        {
            return Msg(T(695));
        }
        if ((mode == 25 && obj == 20) || (mode == 20 && obj == 25))
        {
            if (state.ObjectVar(25) > 99)
            {
                var built = Msg(T(969));
                built.InventoryRemove.Add(20);
                built.InventoryRemove.Add(25);
                built.InventoryAdd.Add(27);
                built.Sound = 17;
                return built;
            }
        }
        return GenericResponse(mode, obj, 999);
    }

    /// <summary>
    /// UseCode::genericResponse (usecode.cpp:1557-1720): 0 = silencio,
    /// 979..998 = respuesta de un objeto, 999 = respuesta alterna de dos
    /// objetos segun un contador que avanza en cada uso. El resto es un indice
    /// de TOSTEXT.
    /// </summary>
    private UsecodeResult GenericResponse(int useObj, int targetObj, int tosIdx)
    {
        _genericResponseCounter++;
        if (_genericResponseCounter > 4)
        {
            _genericResponseCounter = 0;
        }

        var r = new UsecodeResult { Message = "" };
        string useName = _catalog.GetName(useObj);
        switch (tosIdx)
        {
            case 0:
                return r;
            case 979:
                r.Message = _lang.Format("kI18N_ThisSentryCannotBeStoppedWithText", useName);
                return r;
            case 980:
                r.Message = _lang.Format("kI18N_HasNoEffectOnTheAlienTubesText", useName);
                return r;
            case 981:
                r.Message = _lang.Format("kI18N_YouIncinerateTheText", useName);
                return r;
            case 982:
                r.Message = _lang.Format("kI18N_HasNoEffectOnTheAlienMonstrosityText", useName);
                return r;
            case 983:
                r.Message = _lang.Format("kI18N_cutTheWiresText", useName);
                return r;
            case 984:
                r.Message = _lang.Format("kI18N_NoEffectOnTheProtectedAncientText", useName);
                return r;
            case 985:
                r.Message = _lang.Format("kI18N_YouHideTheObjectUnderThePillowText", useName);
                return r;
            case 986:
                r.Message = _lang.Format("kI18N_DontPutTheObjectInTheTrunkText", useName);
                return r;
            case 987:
                r.Message = _lang.Format("kI18N_TheCarWontStartWithTheText", useName);
                return r;
            case 988:
                r.Message = _lang.Format("kI18N_IfYouPutTheObjectInTheTrunkText", useName);
                return r;
            case 989:
                r.Message = _lang.Format("kI18N_TheObjectIsYoursYouHaventLostItText", useName);
                return r;
            case 990:
                r.Message = _lang.Format("kI18N_notAGoodPlaceToHideTheText", useName);
                return r;
            case 991:
                r.Message = _lang.Format("kI18N_youTryToPutTheObjectInsideButTheDoorWontOpenText", useName);
                return r;
            case 992:
                r.Message = _lang.Format("kI18N_theKitchenIsNoPlaceToKeepTheText", useName);
                return r;
            case 993:
                r.Message = _lang.Format("kI18N_youllForgetTheObjectHereText", useName);
                return r;
            case 994:
                r.Message = _lang.Format("kI18N_youdRatherHaveTheObjectWithYouText", useName);
                return r;
            case 995:
                r.Message = _lang.Format("kI18N_theObjectHasNoEffectText", useName);
                return r;
            case 996:
                r.Message = _lang.Format("kI18N_thisIsNotAGoodPlaceForTheText", useName);
                return r;
            case 997:
                r.Message = _lang.Format("kI18N_youSeeAReflectionOfTheText", useName);
                return r;
            case 998:
                r.Message = _lang.Format("kI18N_youDontWantToLeaveTheObjectUnderTheBedText", useName);
                return r;
            case 999:
                string targetName = _catalog.GetName(targetObj);
                r.Message = _genericResponseCounter switch
                {
                    0 => _lang.Format(
                        "kI18N_genResponse0_usingTheObjectOnTheObjectItMustBeYourHeadachesText",
                        useName, targetName),
                    1 => _lang.Format(
                        "kI18N_genResponse1_theObjectWillDoNothingToTheText",
                        useName, targetName),
                    2 => _lang.Format(
                        "kI18N_genResponse2_theObjectDoesntHaveAnyEffectOnTheText",
                        useName, targetName),
                    3 => _lang.Format(
                        "kI18N_genResponse3_theObjectHasNothingToDoWithTheText",
                        useName, targetName),
                    _ => _lang.Get("kI18N_genResponse4_areYouFeelingAlrightText"),
                };
                return r;
            default:
                r.Message = T(tosIdx);
                return r;
        }
    }

    /// <summary>
    /// putObjUnderPillow (usecode.cpp:1722): deja el objeto bajo la almohada
    /// (moveObjectRoom 250) y marca objectVar[113]; sacarlo de ahi usa el 251.
    /// </summary>
    private UsecodeResult PutObjUnderPillow(int obj, GameState state)
    {
        state.SetObjectVar(113, 1);
        state.SetMoveObjectRoom(obj, 250);
        var r = new UsecodeResult
        {
            Message = $"{T(946)} {_catalog.GetName(obj)}{T(947)}",
        };
        r.InventoryRemove.Add(obj);
        return r;
    }

    /// <summary>useCrowBar (usecode.cpp:997): tabla + caja fuerte 42.</summary>
    private UsecodeResult UseCrowBar(int target, GameState state)
    {
        UsecodeResult r = TableResponse("crowBarTextTbl", 5, target);
        if (target == 42)
        {
            int v42 = state.ObjectVar(42);
            if (v42 == 0 || v42 == 4)
            {
                r.Pending.Add("anims:crowbar.nsp");
                r.Pending.Add("anim:17:0");
            }
            else
            {
                r.Message = T(962);
            }
        }
        return r;
    }

    /// <summary>useCodeMoney (usecode.cpp:697).</summary>
    private UsecodeResult UseMoney(int target, GameState state)
    {
        if (target != 138 && target != 152)
        {
            int idx = _items.Get("moneyTextTbl", target);
            if (idx == 0)
            {
                var empty = new UsecodeResult { Message = "" };
                if (target == 7)
                {
                    empty.Message = T(961);
                }
                else if (target == 113)
                {
                    empty = PutObjUnderPillow(8, state);
                }
                return empty;
            }
            return TableResponse("moneyTextTbl", 8, target);
        }
        var r = new UsecodeResult { Message = "" };
        if (state.ObjectVar(138) == 0)
        {
            r.Pending.Add("anims:givclerk.nsp");
            r.Pending.Add("anim:35:6");
        }
        else
        {
            r.Message = _lang.Get("kI18N_ChooseAnItemBeforeText");
        }
        return r;
    }

    /// <summary>useCodeJournal (usecode.cpp:725).</summary>
    private UsecodeResult UseJournal(int action, int target, GameState state)
    {
        if (target == 113)
        {
            return PutObjUnderPillow(action, state);
        }
        if (action == 6 && target == 47)
        {
            return new UsecodeResult { Message = T(46) };
        }
        if (action == 6 && target == 100)
        {
            return new UsecodeResult { Message = T(145) };
        }
        if (action == 6 && target == 136)
        {
            return new UsecodeResult { Message = T(999) };
        }
        int idx = _items.Get("journalTextTbl", target);
        return idx == 0 ? Msg("") : TableResponse("journalTextTbl", 6, target);
    }

    /// <summary>useCodeKeys (usecode.cpp:1144).</summary>
    private UsecodeResult UseKeys(int action, int target, GameState state)
    {
        var r = new UsecodeResult { Message = "" };
        if (action == 13 && target == 151)
        {
            state.SetObjectVar(151, 1);
            r.FullscreenPicture = "cclock02.pic";
            return r;
        }
        if (target == 71)
        {
            if (action == 26)
            {
                // objectVar[44] = tiempo del motor, objectVar[71] = estado.
                if (state.ObjectVar(44) == 0)
                {
                    r.Message = T(708);
                    r.Sound = 16;
                }
                else if (state.ObjectVar(71) == 0)
                {
                    state.SetObjectVar(71, 2);
                    r.Message = T(709);
                    r.Sound = 11;
                    r.InventoryRemove.Add(26);
                }
            }
            else
            {
                r.Message = T(707);
            }
            return r;
        }
        if (target == 113)
        {
            return PutObjUnderPillow(action, state);
        }
        if (action == 26 && (target == 175 || target == 62 || target == 176 ||
                             target == 44))
        {
            r.Message = T(720);
            return r;
        }
        if (action == 26 && target == 191)
        {
            r.Message = T(890);
            return r;
        }
        int idx = _items.Get("keysTextTbl", target);
        return idx == 0 ? r : TableResponse("keysTextTbl", action, target);
    }

    /// <summary>useCodeBinoculars (usecode.cpp:1196).</summary>
    private UsecodeResult UseBinoculars(int target, int room, GameState state)
    {
        UsecodeResult r = TableResponse("binocularsTextTbl", 16, target);
        if (target == 162 && room == 36)
        {
            state.SetObjectVar(162, 1);
            r.FullscreenPicture = "bnoc.pic";
        }
        if (target == 118 && room == 43)
        {
            r.FullscreenPicture = "darkbnoc.pic";
            r.Message = T(800);
        }
        return r;
    }

    /// <summary>useCodeWatch (usecode.cpp:1522).</summary>
    private UsecodeResult UseWatch(int target, GameState state)
    {
        if (target == 61 || target == 194 || target == 156)
        {
            return new UsecodeResult { Message = PrintTime(state) };
        }
        if (target == 113)
        {
            return PutObjUnderPillow(35, state);
        }
        int idx = _items.Get("watchTextTbl", target);
        return idx == 0 ? Msg("") : TableResponse("watchTextTbl", 35, target);
    }

    /// <summary>useCodeTinCup (usecode.cpp:1537).</summary>
    private UsecodeResult UseTinCup(int target)
    {
        var r = new UsecodeResult { Message = "" };
        if (target == 189)
        {
            r.Pending.Add("anims:cuphit.nsp");
            r.Pending.Add("anim:62:0");
        }
        else if (target == 113)
        {
            r.Message = T(753);
        }
        return r;
    }

    /// <summary>useCode: modo mano (7da2 == 2).</summary>
    public UsecodeResult Hand(int obj, GameState state, int room, bool giger,
                              bool cd)
    {
        ResetSpeechTracking();
        var r = new UsecodeResult();
        int v(int i) => state.ObjectVar(i);
        void Set(int i, int value) => state.SetObjectVar(i, value);

        if (obj == 141)
        {
            r.Message = "You touch Delbert...";
            return r;
        }
        if (obj == 189)
        {
            r.Message = "You touch the cold iron bars.";
            return r;
        }
        if (obj == 42)
        {
            switch (v(42))
            {
                case 0:
                case 4:
                    r.Message = T(653);
                    break;
                case 1:
                    r.Message = T(655);
                    Set(42, 0);
                    break;
                case 2:
                    r.Message = T(660);
                    r.InventoryAdd.Add(6);
                    Set(42, 3);
                    break;
                case 3:
                    r.Message = T(655);
                    Set(42, 4);
                    break;
            }
            return r;
        }
        if (obj == 9)
        {
            // darkseed.cpp:1788-1794 / usecode.cpp:194-198: papel fuera del
            // juego (sala 100).
            r.Consumed = 9;
            state.SetMoveObjectRoom(9, 100);
            r.FullscreenPicture = "paper_c.pic";
            return r;
        }
        if (obj == 35)
        {
            Set(35, 3600);
        }
        if (obj == 47)
        {
            // usecode.cpp:205: phone.nsp; si el codigo 47 es 0 marca (63) y
            // si no descuelga (8). La direccion se fija sin giro animado.
            r.Pending.Add("anims:phone.nsp");
            r.Pending.Add(state.GetObjectRunningCode(47) == 0
                ? "anim:63:2"
                : "anim:8:0");
            r.Pending.Add("dir:3");
        }
        if (obj == 194)
        {
            if (v(53) == 2)
            {
                r.Message = T(948);
                foreach (int moved in state.ObjectsIn(252).ToList())
                {
                    state.SetMoveObjectRoom(moved, 254);
                    r.InventoryAdd.Add(moved);
                }
                Set(53, 3);
            }
            else
            {
                r.Message = T(566);
            }
            return r;
        }
        if (obj == 113)
        {
            bool found = false;
            foreach (int moved in state.ObjectsIn(250).ToList())
            {
                state.SetMoveObjectRoom(moved, 254);
                r.InventoryAdd.Add(moved);
                found = true;
            }
            if (found)
            {
                Set(113, 0);
                r.Message = T(948);
            }
            else
            {
                r.Message = T(751);
            }
        }
        if (obj == 123)
        {
            if (state.TimeInSeconds < 61200)
            {
                r.Message = T(119);
            }
            else
            {
                // usecode.cpp:248: cargar la cama y setup(1, 5).
                r.Pending.Add("anims:bedsleep.nsp");
                r.Pending.Add("anim:5:1");
            }
            return r;
        }
        if (obj == 71 && v(71) == 2)
        {
            Set(71, 0);
            r.Message = T(949);
            r.InventoryAdd.Add(26);
            return r;
        }
        if (obj > 162 && obj < 169)
        {
            r.Sound = 47;
        }
        if (obj == 175)
        {
            r.Sound = 39;
            r.Message = T(719);
            return r;
        }
        if (obj == 187)
        {
            if (v(187) == 0)
            {
                r.Message = T(856);
                r.Pending.Add("anim:60:0");
            }
            else
            {
                r.Pending.Add("anim:61:1");
            }
            return r;
        }
        if (obj == 137 || obj == 30)
        {
            if (v(30) == 0)
            {
                Set(30, 1);
                r.Consumed = 30;
                // usecode.cpp:277-283: la nota sale del juego (sala 100).
                state.SetMoveObjectRoom(30, 100);
                r.FullscreenPicture = cd ? "note_c.pic" : "note-c.pic";
            }
            else
            {
                r.Message = T(296);
            }
            return r;
        }
        if (room == 21 && obj == 12)
        {
            if (v(12) == 0 && v(10) == 1)
            {
                Set(12, 1);
                r.InventoryAdd.Add(12);
                r.Message = T(568);
            }
            else
            {
                r.Message = T(566);
            }
            return r;
        }
        if (obj == 46)
        {
            if (v(46) == 1)
            {
                r.Pending.Add("anim:19:0");
            }
            else
            {
                r.Message = T(539);
            }
            return r;
        }

        if (obj != 7 && obj != 36 && obj != 37 && obj != 38 && obj != 39 &&
            obj != 40)
        {
            int hand = _responses.Hand(obj);
            if (hand is > ObjectResponses.NoText and < ObjectResponses.Generic)
            {
                r.Message = T(hand);
            }
            else if (hand == ObjectResponses.Generic)
            {
                // usecode.cpp:312/1555-1720: genericResponse(2, obj, 999).
                r.Message = GenericResponse(2, obj, 999).Message;
            }

            if (obj == 80)
            {
                r.Message = T(553 + (v(80) & 1));
                Set(80, (v(80) & 2) + ((v(80) & 1) == 0 ? 1 : 0));
                return r;
            }
            if ((obj == 59 || obj == 78) && v(34) == 0)
            {
                return r;
            }
            if (obj == 100)
            {
                if (v(100) == 0 || v(100) == 1 || v(100) == 3)
                {
                    r.Message = T(140);
                }
                else if (v(100) == 2)
                {
                    Set(100, 3);
                    r.InventoryAdd.Add(10);
                    Set(10, 254);
                    r.Message = T(142);
                }
                return r;
            }
            if (obj == 114)
            {
                r.Pending.Add("seq:ganc");
                return r;
            }
            if (obj == 28 && v(28) == 2)
            {
                r.Message = "The sergeant says 'Nice gun eh? It's a Browning'";
                return r;
            }
            if (obj > 103 && obj < 111)
            {
                if (obj < 110)
                {
                    r.Pending.Add("anims:opendrwr.nsp");
                    if (obj == 108)
                    {
                        r.Message = v(108) == 0 ? T(383) : T(385);
                        r.Pending.Add("anim:52:0");
                    }
                    else
                    {
                        r.Message = v(obj) == 0 ? T(371) : T(373);
                        r.Pending.Add($"anim:{obj - 56}:0");
                    }
                }
                else
                {
                    r.Message = v(obj) == 0 ? T(389) : T(391);
                    Set(obj, v(obj) == 0 ? 1 : 0);
                }
                return r;
            }
            if (obj == 111)
            {
                r.Pending.Add("anims:aspirin.nsp");
                r.Pending.Add("anim:30:0");
                r.Message = T(242);
                return r;
            }
            if (obj == 112)
            {
                r.Pending.Add("anims:aspirin.nsp");
                r.Pending.Add("anim:32:2");
                return r;
            }
            if (obj > 30 && obj < 34)
            {
                r.Consumed = obj;
                GetPackage(obj - 30, r, state);
                return r;
            }
            if (obj == 14 && v(86) == 0)
            {
                Set(86, 1);
                return r;
            }
            if (obj == 102 && v(23) == 1)
            {
                r.Pending.Add("anims:slide.nsp");
                r.Pending.Add("anim:26:1");
                return r;
            }
            if (obj == 101)
            {
                switch (v(101))
                {
                    case 0:
                        r.Pending.Add("anims:opendoor.nsp");
                        r.Pending.Add("anim:65:0");
                        r.Sound = 31;
                        Set(101, 1);
                        r.Message = T(733);
                        break;
                    case 1:
                        r.Pending.Add("anims:opendoor.nsp");
                        r.Pending.Add("anim:65:0");
                        r.Sound = 31;
                        Set(101, 0);
                        r.Message = T(737);
                        break;
                    case 2:
                        r.InventoryAdd.Add(5);
                        r.Message = T(950);
                        Set(101, 3);
                        return r;
                    case 3:
                        r.Pending.Add("anims:opendoor.nsp");
                        r.Pending.Add("anim:65:0");
                        r.Sound = 31;
                        Set(101, 4);
                        r.Message = T(737);
                        break;
                    case 4:
                        r.Pending.Add("anims:opendoor.nsp");
                        r.Pending.Add("anim:65:0");
                        r.Sound = 31;
                        Set(101, 3);
                        r.Message = T(733);
                        break;
                }
            }
            if (obj == 81)
            {
                if (v(81) == 0)
                {
                    r.Message = T(951);
                    foreach (int moved in state.ObjectsIn(251).ToList())
                    {
                        state.SetMoveObjectRoom(moved, 254);
                        r.InventoryAdd.Add(moved);
                    }
                    Set(81, 1);
                }
                else
                {
                    r.Message = T(952);
                }
                return r;
            }
            if (obj == 25)
            {
                if (1 < v(80))
                {
                    if (v(25) == 0)
                    {
                        Set(25, 1);
                        r.Message = T(953);
                        r.InventoryAdd.Add(25);
                    }
                    else if (v(25) == 2)
                    {
                        Set(26, 1);
                        r.Message = T(954);
                        r.InventoryAdd.Add(26);
                        Set(25, v(25) + 1);
                    }
                    else if (v(25) == 1 || v(25) == 3 || v(25) == 101 ||
                             v(25) == 103)
                    {
                        r.Message = T(694);
                    }
                }
                return r;
            }
            if (obj < 42 && obj != 22 && (obj != 7 || v(7) == 1))
            {
                r.Message = $"{T(955)} {Name(obj)}.";
                r.InventoryAdd.Add(obj);
                r.Consumed = obj;
                // usecode.cpp:478: la recogida guarda el objeto en la sala
                // 254 ("inventario"); con 255 seguiria "en la sala" y el
                // conector se reactivaria al recargar.
                state.SetMoveObjectRoom(obj, 254);
                if (obj == 28)
                {
                    Set(28, 1);
                }
            }
            else if (obj == 86)
            {
                Set(86, v(86) == 0 ? 1 : 0);
                r.Sound = 42;
            }
            else if (obj == 22)
            {
                if (v(22) < 4)
                {
                    r.Pending.Add("anims:push.nsp");
                    r.Pending.Add("anim:18:0");
                }
                else
                {
                    r.Message = T(665);
                }
            }
            else if (obj == 165)
            {
                if (v(165) == 0)
                {
                    Set(165, 1);
                    r.Message = T(639);
                    r.InventoryAdd.Add(13);
                }
                else
                {
                    r.Message = T(640);
                }
            }
            else if (obj == 57)
            {
                r.Pending.Add("anims:instrshp.nsp");
                if (v(71) == 2)
                {
                    r.Message = T(4);
                    r.Pending.Add("anim:44:1");
                }
                else
                {
                    r.Pending.Add("anim:43:0");
                }
            }
            else if (obj == 117)
            {
                r.Pending.Add("anims:obslev.nsp");
                r.Pending.Add("anim:46:1");
            }
            else if (obj == 62)
            {
                if (v(49) == 0 || 1 < v(62) || state.Day != 1)
                {
                    if (v(49) == 0 || 1 < v(62) || state.Day != 2)
                    {
                        if (v(49) == 0 || 1 < v(62) || state.Day != 3)
                        {
                            if (v(62) < 101)
                            {
                                r.Pending.Add("musica:radio on");
                                r.Sound = 0;
                                Set(62, 101);
                                r.Message = "You turn on the music.";
                            }
                            else if (v(62) == 101)
                            {
                                r.Pending.Add("musica:radio off");
                                Set(62, 100);
                                r.Message = "You turn off the music.";
                            }
                        }
                        else
                        {
                            Set(62, v(62) + 1);
                            r.Message = T(921);
                        }
                    }
                    else
                    {
                        Set(62, v(62) + 1);
                        r.Message = T(920);
                    }
                }
                else
                {
                    Set(62, v(62) + 1);
                    r.Message = T(919);
                }
            }
            else if (obj == 82)
            {
                r.NewRoom = room == 41 ? 44 : 41;
                r.Message = room == 41 ? T(956) : T(957);
                r.Pending.Add("recargar sala");
            }
            else if (obj == 52)
            {
                if (v(52) == 1)
                {
                    r.Pending.Add("anims:shower.nsp");
                    r.Pending.Add("anim:2:0");
                    r.Message = T(193);
                    r.Sound = 2;
                }
                else
                {
                    r.Message = T(194);
                }
            }
            else if (obj == 59)
            {
                // El script alterna o59 y solo imprime 407/409 en las salas
                // 0/9. En 2/3 no hay texto: el mensaje vacio evita que
                // `ApplyUsecode` caiga en el respaldo de la sala (939,
                // "Nothing here."), porque el original nunca mezcla el
                // respaldo con una accion de usecode.
                if (v(59) == 2)
                {
                    Set(59, 1);
                    r.Message = room is 0 or 9 ? T(409) : "";
                }
                else
                {
                    r.Message = room is 0 or 9 ? T(407) : "";
                    Set(59, 2);
                }
            }
            else if (obj == 78)
            {
                if (v(78) == 2)
                {
                    Set(78, 1);
                    r.Message = room is 0 or 9 ? T(409) : "";
                }
                else
                {
                    r.Sound = 41;
                    r.Message = room is 0 or 9 ? T(32) : "";
                    Set(78, 2);
                }
            }
            else if (obj == 139)
            {
                r.Pending.Add("anims:ltladder.nsp");
                r.Pending.Add("anim:10:0");
            }
            else if (obj == 77)
            {
                r.Pending.Add("anims:rtladder.nsp");
                r.Pending.Add("anim:12:0");
            }
            else if (obj == 66 && v(68) == 0)
            {
                if (v(12) == 2)
                {
                    r.Sound = 5;
                    if (v(66) == 0)
                    {
                        Set(66, v(67) == 0 && v(68) == 0 ? 1 : 2);
                    }
                    else
                    {
                        Set(66, 0);
                    }
                }
                else
                {
                    r.Message = "You touch the surface of the ornate sigil.";
                }
            }
            else if (obj == 67 && v(68) == 0)
            {
                if (v(12) == 2)
                {
                    r.Sound = 5;
                    if (v(67) == 0)
                    {
                        Set(67, v(66) == 1 && v(68) == 0 ? 1 : 2);
                    }
                    else
                    {
                        Set(67, 0);
                    }
                }
                else
                {
                    r.Message = "You touch the surface of the ornate sigil.";
                }
            }
            else if (obj == 68 && v(68) == 0)
            {
                if (v(12) == 2)
                {
                    if (v(66) == 1 && v(67) == 1)
                    {
                        r.Sound = cd ? 13 : 12;
                        Set(68, 1);
                        r.Pending.Add("anim:23:0");
                    }
                    else
                    {
                        Set(68, 2);
                    }
                }
                else
                {
                    r.Message = "You touch the surface of the ornate sigil.";
                }
            }
            else if (obj == 84)
            {
                r.Message = T(566);
            }
            return r;
        }

        if (state.ObjectVar(138) == 0)
        {
            r.Message = T(906);
        }
        else
        {
            r.InventoryAdd.Add(obj);
            r.Consumed = obj;
            state.SetObjectVar(138, 0);
            r.Pending.Add("updateDisplay");
            if (obj == 7 && state.Day == 1)
            {
                r.Message = T(905);
                state.SetObjectVar(141, 1);
                r.Pending.Add("anims:delstore.nsp");
                // usecode.cpp:666-673: Delbert sale de la tienda (sala 100)
                // y aparece en el salon en (60,221); el whisky queda fuera.
                state.SetMoveObjectPosition(141, 60, 221);
                state.SetMoveObjectRoom(7, 100);
                state.SetObjectVar(7, 1);
            }
        }
        return r;
    }

    /// <summary>getPackageObj (usecode.cpp:1677): paquetes 31, 32 y 33.</summary>
    private void GetPackage(int packageType, UsecodeResult r, GameState state)
    {
        r.Message = T(424);
        if (packageType == 1)
        {
            r.Pending.Add("cutscene:D");
        }
        if (packageType == 2)
        {
            r.InventoryAdd.Add(15);
            r.FullscreenPicture = "shard.pic";
        }
        if (packageType == 3)
        {
            r.InventoryAdd.Add(20);
            r.FullscreenPicture = "handle.pic";
        }
    }
}
