namespace Darkseed.Core;

/// <summary>
/// Rutinas propias de cada objeto del inventario
/// (`Darkseed::UseCode::useCode*`, usecode.cpp). Todas siguen el mismo patron:
/// primero la tabla del objeto (que puede acabar en `genericResponse`) y
/// despues las ramas concretas de la sala. Las animaciones, sonidos y cambios
/// de sala que dependen de subsistemas aun no portados se anotan en
/// <see cref="UsecodeResult.Pending"/>.
/// </summary>
public sealed partial class Usecode
{
    /// <summary>Resultado de solo texto.</summary>
    private static UsecodeResult Msg(string text) => new() { Message = text };

    /// <summary>
    /// Tabla del modo + `genericResponse` cuando el indice es &gt;= 979
    /// (patron comun de todas las rutinas `useCode*`).
    /// </summary>
    private UsecodeResult TableResponse(string table, int mode, int target)
    {
        int idx = _items.Get(table, target);
        if (idx == 0)
        {
            return Msg("");
        }
        return idx < 979 ? Msg(T(idx)) : GenericResponse(mode, target, idx);
    }

    /// <summary>
    /// DarkseedEngine::throwmikeinjail (darkseed.cpp:2104): texto 912, jugador
    /// a (250,200) y fin de animacion; el sonido solo en la sala 15.
    /// </summary>
    private UsecodeResult ThrowMikeInJail()
    {
        var r = new UsecodeResult { Message = T(912) };
        r.Pending.Add("throwmikeinjail: jugador a (250,200)");
        return r;
    }

    /// <summary>
    /// useCodeNewspaper (usecode.cpp:1017). El original no deja coger el
    /// periodico, asi que la rutina es inalcanzable en la practica, pero se
    /// porta igual (sus textos se usan en otras rutinas).
    /// </summary>
    private UsecodeResult UseNewspaper(int target)
    {
        int idx = target switch
        {
            124 => 26,
            126 => 82,
            127 => 112,
            123 => 133,
            100 => 157,
            52 => 207,
            145 => 222,
            137 => 299,
            147 => 309,
            197 => 993,
            150 => 352,
            103 or 151 => 367,
            108 => 386,
            110 => 392,
            61 => 455,
            53 => 490,
            156 => 550,
            159 => 577,
            113 => 753,
            120 => 804,
            116 => 832,
            79 => 834,
            _ => 0,
        };
        if (idx != 0)
        {
            return Msg(T(idx));
        }
        return target switch
        {
            185 => GenericResponse(9, 185, 982),
            184 => GenericResponse(9, 184, 980),
            71 => GenericResponse(9, 71, 987),
            101 => GenericResponse(9, 101, 986),
            172 => GenericResponse(9, 172, 988),
            194 => GenericResponse(9, 194, 989),
            121 => GenericResponse(9, 121, 990),
            109 => GenericResponse(9, 109, 992),
            130 => GenericResponse(9, 130, 991),
            129 => GenericResponse(9, 129, 998),
            112 => GenericResponse(9, 112, 996),
            _ => GenericResponse(9, target, 999),
        };
    }

    /// <summary>useCodeLibraryCard (usecode.cpp:1088).</summary>
    private UsecodeResult UseLibraryCard(int target, GameState state)
    {
        UsecodeResult r = TableResponse("libraryCardTextTbl", 10, target);
        if (target == 46)
        {
            // libAnim(false) devuelve el cursor a puntero y reactiva el motor.
            r.InventoryRemove.Add(10);
            state.SetObjectVar(10, 1);
            r.Pending.Add("seq:lib");
        }
        else if (target == 113)
        {
            r = PutObjUnderPillow(10, state);
        }
        return r;
    }

    /// <summary>useCodeBobbyPin (usecode.cpp:1104).</summary>
    private UsecodeResult UseBobbyPin(int target, GameState state)
    {
        UsecodeResult r = TableResponse("bobbyPinTextTbl", 11, target);
        if (target == 190)
        {
            if (state.ObjectVar(190) == 0)
            {
                r = Msg(T(882));
                r.Sound = 18;
                state.SetObjectVar(190, 1);
            }
            else if (state.ObjectVar(190) == 1)
            {
                r = Msg(T(883));
                r.Sound = 18;
                state.SetObjectVar(190, 2);
            }
            else
            {
                r = Msg(T(963));
            }
        }
        else if (target == 48)
        {
            if (state.ObjectVar(48) == 0)
            {
                state.SetObjectVar(48, 1);
                r = Msg(T(869));
                r.Consumed = 48;
                r.InventoryAdd.Add(21);
                r.InventoryRemove.Add(11);
            }
        }
        else if (target == 113)
        {
            r = PutObjUnderPillow(11, state);
        }
        return r;
    }

    /// <summary>useCodeGloves (usecode.cpp:1130).</summary>
    private UsecodeResult UseGloves(int target, GameState state)
    {
        if (target == 113)
        {
            return PutObjUnderPillow(14, state);
        }
        UsecodeResult r = TableResponse("glovesTextTbl", 14, target);
        if (target == 57)
        {
            r.Pending.Add("anims:instrshp.nsp");
            r.Pending.Add("anim:43:0");
        }
        else if (target == 117)
        {
            r.Pending.Add("anims:obslev.nsp");
            r.Pending.Add("anim:45:0");
        }
        return r;
    }

    /// <summary>useCodeMirrorShard (usecode.cpp:1153).</summary>
    private UsecodeResult UseMirrorShard(int target, GameState state)
    {
        UsecodeResult r;
        if (target == 137)
        {
            r = Msg(T(298));
            r.InventoryRemove.Add(15);
            state.SetObjectVar(137, 1);
            r.Pending.Add("anims:mglow.nsp");
            r.Pending.Add("anim:59:0");
            return r;
        }
        int idx = target switch
        {
            124 => 20,
            52 => 197,
            112 => 235,
            108 => 386,
            110 => 392,
            _ => 0,
        };
        if (idx != 0)
        {
            return Msg(T(idx));
        }
        return target switch
        {
            129 => GenericResponse(15, 129, 998),
            23 or 103 or 170 => GenericResponse(15, target, 999),
            130 => GenericResponse(15, 130, 991),
            _ => GenericResponse(15, target, 997),
        };
    }

    /// <summary>useCodeShovel (usecode.cpp:1231).</summary>
    private UsecodeResult UseShovel(int target)
    {
        UsecodeResult r = TableResponse("shovelTextTbl", 17, target);
        if (target > 86 && target < 99)
        {
            r.Pending.Add($"startDigging({target - 87})");
        }
        return r;
    }

    /// <summary>useCodeDelbertsCard (usecode.cpp:1246).</summary>
    private UsecodeResult UseDelbertsCard(int target)
    {
        UsecodeResult r = TableResponse("delbertsCardTextTbl", 18, target);
        if (target == 64)
        {
            // La tarjeta se pasa por el lector de la biblioteca (sala 30);
            // fuera de esa sala el original muestra el texto 488.
            r.Pending.Add("anim:40:1");
            r.Pending.Add("anim-fuera-sala30:488");
        }
        return r;
    }

    /// <summary>useCodeStick (usecode.cpp:1260).</summary>
    private UsecodeResult UseStick(int target)
    {
        UsecodeResult r = TableResponse("stickTextTbl", 19, target);
        if (target == 116)
        {
            r.Pending.Add("sprites:mthrow.nsp");
            r.Pending.Add("anim:47:2");
        }
        else if (target == 53)
        {
            r = ThrowMikeInJail();
        }
        return r;
    }

    /// <summary>useCodeAxeHandle (usecode.cpp:1278).</summary>
    private UsecodeResult UseAxeHandle(int target)
    {
        UsecodeResult r = TableResponse("axeHandleTextTbl", 20, target);
        return target == 53 ? ThrowMikeInJail() : r;
    }

    /// <summary>useCodeRope (usecode.cpp:1292).</summary>
    private UsecodeResult UseRope(int target, GameState state)
    {
        UsecodeResult r = TableResponse("ropeTextTbl", 23, target);
        if (target == 61)
        {
            state.SetObjectVar(23, 1);
            r.Pending.Add("anims:opendoor.nsp");
            r.Pending.Add("anim:15:0");
            r.InventoryRemove.Add(23);
        }
        else if (target == 53)
        {
            r = ThrowMikeInJail();
        }
        return r;
    }

    /// <summary>useCodeMicroFilm (usecode.cpp:1312).</summary>
    private UsecodeResult UseMicroFilm(int target, GameState state)
    {
        UsecodeResult r = TableResponse("microFilmTextTbl", 24, target);
        if (target == 80)
        {
            if (state.ObjectVar(80) == 1 || state.ObjectVar(80) == 3)
            {
                state.SetObjectVar(80, 3);
                r = Msg(T(557));
                r.FullscreenPicture = "cfilm01.pic";
            }
            else
            {
                r = Msg(T(964));
            }
        }
        else if (target == 113)
        {
            r = PutObjUnderPillow(24, state);
        }
        return r;
    }

    /// <summary>useCodeSpecialHammer (usecode.cpp:1341).</summary>
    private UsecodeResult UseSpecialHammer(int action, int target, GameState state)
    {
        UsecodeResult r = Msg("");
        if (action == 27)
        {
            int idx = target switch
            {
                124 => 24,
                49 => 250,
                126 => 85,
                _ => 0,
            };
            if (idx != 0)
            {
                r = Msg(T(idx));
            }
            else
            {
                r = TableResponse("specialHammerTextTbl", 27, target);
            }
        }
        else
        {
            int idx = target switch
            {
                78 => 41,
                127 => 109,
                123 => 131,
                100 => 155,
                142 => 178,
                52 => 204,
                108 => 386,
                11 => 524,
                173 => 686,
                79 => 833,
                _ => 0,
            };
            r = idx != 0 ? Msg(T(idx)) : GenericResponse(25, target, 999);
        }

        if (action == 27 && target == 137)
        {
            if (state.ObjectVar(57) == 0)
            {
                r.Message = T(301);
            }
            else
            {
                r.Pending.Add("anims:smash.nsp");
                r.Pending.Add("anim:36:0");
            }
        }
        else if (target == 53)
        {
            r = ThrowMikeInJail();
        }
        return r;
    }

    /// <summary>useCodeGun (usecode.cpp:1396).</summary>
    private UsecodeResult UseGun(int target)
    {
        UsecodeResult r = TableResponse("gunTextTbl", 28, target);
        return target == 53 ? ThrowMikeInJail() : r;
    }

    /// <summary>useCodeMoversNote (usecode.cpp:1418).</summary>
    private UsecodeResult UseMoversNote(int target, GameState state)
    {
        int idx = target switch
        {
            47 => 57,
            172 => 93,
            52 => 205,
            145 => 222,
            146 => 289,
            137 => 302,
            147 => 309,
            108 => 386,
            110 => 392,
            61 => 455,
            156 => 550,
            159 => 577,
            120 => 804,
            188 => 864,
            48 => 860,
            _ => 0,
        };
        if (idx != 0)
        {
            return Msg(T(idx));
        }
        switch (target)
        {
            case 129:
                return GenericResponse(30, 129, 998);
            case 112:
                return GenericResponse(30, 112, 996);
            case 197:
                return GenericResponse(30, 197, 993);
            case 109:
                return GenericResponse(30, 109, 992);
            case 130:
                return GenericResponse(30, 130, 991);
            case 121:
                return GenericResponse(30, 121, 990);
            case 194:
                return GenericResponse(30, 194, 989);
            case 71:
                return GenericResponse(30, 71, 987);
            case 101:
                return GenericResponse(30, 101, 986);
            case 184:
                return GenericResponse(30, 184, 980);
            case 185:
                return GenericResponse(30, 185, 982);
            case 113:
                // El original pasa 113 (no 30): bug conservado tal cual.
                return PutObjUnderPillow(113, state);
            default:
                return GenericResponse(30, target, 999);
        }
    }

    /// <summary>useCodeBluePrints (usecode.cpp:1461).</summary>
    private UsecodeResult UseBluePrints(int target, GameState state)
    {
        int idx = target switch
        {
            126 => 82,
            127 => 113,
            123 => 133,
            52 => 208,
            100 => 158,
            109 => 992,
            108 => 386,
            110 => 392,
            61 => 455,
            156 => 550,
            159 => 577,
            41 => 757,
            120 => 804,
            114 => 817,
            188 => 864,
            48 => 868,
            _ => 0,
        };
        if (idx != 0)
        {
            return Msg(T(idx));
        }
        switch (target)
        {
            case 185:
                return GenericResponse(34, 185, 982);
            case 184:
                return GenericResponse(34, 184, 980);
            case 130:
                return GenericResponse(34, 130, 991);
            case 197:
                return GenericResponse(34, 197, 993);
            case 112:
                return GenericResponse(34, 112, 996);
            case 129:
                return GenericResponse(34, 129, 998);
            case 121:
                return GenericResponse(34, 121, 990);
            case 194:
                return GenericResponse(34, 194, 989);
            case 172:
                return GenericResponse(34, 172, 988);
            case 71:
                return GenericResponse(34, 71, 987);
            case 101:
                return GenericResponse(34, 101, 986);
            case 113:
                return PutObjUnderPillow(34, state);
            default:
                return GenericResponse(34, target, 999);
        }
    }

    /// <summary>useCodeEmptyUrn (usecode.cpp:1547).</summary>
    private UsecodeResult UseEmptyUrn(int target) =>
        target == 2 || target == 3 ? Msg(T(964)) : Msg("");

    /// <summary>
    /// useCodeShopItems (usecode.cpp:733): los objetos comprados (7, 36..40)
    /// sobre las cosas de la tienda. Textos fijos por objeto y, en el 7, la
    /// puerta de la tienda (44) que gasta el objeto y arranca el reloj.
    /// </summary>
    private UsecodeResult UseShopItems(int action, int target, GameState state)
    {
        if (action == 7)
        {
            if (target == 44)
            {
                var door = Msg(T(730));
                state.SetObjectVar(44, 3600);
                door.Sound = 32;
                door.InventoryRemove.Add(7);
                door.Pending.Add("anims:opendoor.nsp");
                door.Pending.Add("anim:24:0");
                return door;
            }
            if (target == 141 && state.ObjectVar(141) == 7)
            {
                state.SetObjectVar(141, 8);
                return Msg("");
            }
            int idx = target switch
            {
                47 => 54,
                127 => 106,
                123 => 129,
                100 => 153,
                143 => 189,
                52 => 202,
                145 => 226,
                137 => 300,
                126 => 312,
                103 or 151 => 362,
                109 => 965,
                61 => 460,
                46 => 542,
                _ => 0,
            };
            if (target == 53)
            {
                return ThrowMikeInJail();
            }
            if (idx != 0)
            {
                return Msg(T(idx));
            }
            if (target < 87 || 98 < target)
            {
                if (target < 163 || 168 < target)
                {
                    int idx2 = target switch
                    {
                        171 => 679,
                        108 => 386,
                        110 => 392,
                        85 => 434,
                        156 => 550,
                        120 => 804,
                        _ => 0,
                    };
                    if (idx2 != 0)
                    {
                        return Msg(T(idx2));
                    }
                    return target switch
                    {
                        129 => GenericResponse(7, 129, 998),
                        194 => GenericResponse(7, 194, 989),
                        172 => GenericResponse(7, 172, 988),
                        71 => GenericResponse(7, 71, 987),
                        101 => GenericResponse(7, 101, 986),
                        184 => GenericResponse(7, 184, 980),
                        185 => GenericResponse(7, 185, 982),
                        121 => GenericResponse(7, 121, 990),
                        _ => GenericResponse(7, target, 999),
                    };
                }
                return Msg(T(632));
            }
            return Msg(T(585));
        }

        if (action == 38 && target == 78)
        {
            return Msg(T(42));
        }
        if (action == 38 && target == 47)
        {
            return Msg(T(60));
        }
        if (action == 36 && target == 125)
        {
            return Msg(T(77));
        }
        if (action == 38 && target == 125)
        {
            return Msg(T(78));
        }
        if (action == 38 &&
            (target == 126 || target == 197 || target == 131 ||
             target == 89 || target == 171))
        {
            return Msg(T(89));
        }
        if (action == 37 && target == 124)
        {
            return Msg(T(28));
        }
        if (action == 38 && target == 127)
        {
            return Msg(T(116));
        }
        if ((action == 36 || action == 37) && target == 123)
        {
            return Msg(T(135));
        }
        if (action == 38 && (target == 123 || target == 318))
        {
            return Msg(T(320));
        }
        if (target == 129)
        {
            return GenericResponse(action, 129, 998);
        }
        if (action == 37 && IsInList(target, 142, 124, 137, 148, 109, 59, 66, 67,
                                    68, 133, 194, 46, 156, 158, 159, 161, 162, 22,
                                    42, 35, 196, 170, 172, 25, 71, 101, 179))
        {
            return Msg(T(180));
        }
        if (action == 37 && target == 52)
        {
            return Msg(T(211));
        }
        if (action == 37 && target == 144)
        {
            return Msg(T(218));
        }
        if (action == 37 && target == 145)
        {
            return Msg(T(229));
        }
        if (action == 38 && target == 145)
        {
            return Msg(T(230));
        }
        if (target == 112)
        {
            return GenericResponse(action, 112, 996);
        }
        if (action == 38 && target == 49)
        {
            return Msg(T(251));
        }
        if (target == 147)
        {
            return Msg(T(319));
        }
        if (target == 197)
        {
            return GenericResponse(action, 197, 993);
        }
        if (action == 38 && target == 150)
        {
            return Msg(T(354));
        }
        if (target == 109)
        {
            return Msg(T(action == 38 ? 375 : 374));
        }
        if (target == 130)
        {
            return GenericResponse(action, 130, 991);
        }
        if (target == 108)
        {
            return Msg(T(386));
        }
        if (target == 110)
        {
            return Msg(T(392));
        }
        if (target == 131)
        {
            return Msg(T(405));
        }
        if (target == 85)
        {
            return Msg(T(434));
        }
        if (target == 121)
        {
            if (action == 38)
            {
                return Msg(T(445));
            }
            if (action == 40)
            {
                return Msg(T(446));
            }
            return GenericResponse(action, 121, 990);
        }
        if (action == 37 && target == 122)
        {
            return Msg(T(451));
        }
        if (action == 38 || target != 61)
        {
            if (action == 36 && target == 133)
            {
                return Msg(T(476));
            }
            if ((action == 36 || action == 40) && target == 53)
            {
                return ThrowMikeInJail();
            }
            if (action == 37 && target == 53)
            {
                return ThrowMikeInJail();
            }
            if (target == 194)
            {
                return GenericResponse(action, 194, 989);
            }
            if (target == 153)
            {
                return Msg(T(405));
            }
            if (action == 37 && target == 154)
            {
                return Msg(T(535));
            }
            if (action == 36 && target == 46)
            {
                return Msg(T(405));
            }
            if (action == 38 && target == 46)
            {
                return Msg(T(545));
            }
            if (action == 40 && target == 46)
            {
                return Msg(T(405));
            }
            if (target == 156)
            {
                return Msg(T(550));
            }
            if (target == 159)
            {
                return Msg(T(577));
            }
            if (target < 87 || 98 < target)
            {
                if (action == 37 && target > 162 && target < 169)
                {
                    return Msg(T(634));
                }
                if (action == 38 && target > 162 && target < 169)
                {
                    return Msg(T(635));
                }
                if (target == 172)
                {
                    return GenericResponse(action, 172, 988);
                }
                if (action == 37 && target == 174)
                {
                    return Msg(T(690));
                }
                if (action == 38 && target == 25)
                {
                    return Msg(T(696));
                }
                if (action == 40 && target == 26)
                {
                    return Msg(T(700));
                }
                if (target == 71)
                {
                    return GenericResponse(action, 71, 987);
                }
                if (action == 39 && target == 44)
                {
                    return Msg(T(731));
                }
                if (target == 101)
                {
                    return GenericResponse(action, 101, 986);
                }
                if (target == 113)
                {
                    return Msg(T(753));
                }
                if (target == 41)
                {
                    return Msg(T(757));
                }
                if (action == 36 && target == 179)
                {
                    return Msg(T(764));
                }
                if (action == 38 && target == 179)
                {
                    return Msg(T(762));
                }
                if (action == 38 && target == 180)
                {
                    return Msg(T(769));
                }
                if (target == 120)
                {
                    return Msg(T(804));
                }
                if (action == 38 && target == 119)
                {
                    return Msg(T(808));
                }
                if (action == 38 && target == 114)
                {
                    return GenericResponse(38, 114, 984);
                }
                if (target == 184)
                {
                    return GenericResponse(action, 184, 980);
                }
                if (target == 185)
                {
                    return GenericResponse(action, 185, 982);
                }
                if (action == 38 && target == 79)
                {
                    return Msg(T(833));
                }
                if (target == 79)
                {
                    return Msg(T(836));
                }
                if (action == 38 && target == 58)
                {
                    return Msg(T(849));
                }
                return GenericResponse(action, target, 999);
            }
            return Msg(T(587));
        }
        return Msg(T(462));
    }

    private static bool IsInList(int value, params int[] values) =>
        Array.IndexOf(values, value) >= 0;
}
