namespace Darkseed.Core;

/// <summary>
/// Textos que la sala imprime al entrar. `roomDescriptionTextTbl`
/// (room.cpp:27-46) indexa TOSTEXT.BIN por numero de sala; 0 = sin texto.
/// </summary>
public static class RoomTexts
{
    private static readonly int[] Descriptions =
    [
        0, 138, 165, 165,
        181, 243, 254, 292,
        369, 397, 420, 429,
        438, 447, 463, 473,
        502, 520, 546, 564,
        564, 564, 564, 0,
        569, 574, 574, 574,
        563, 0, 748, 739,
        738, 723, 704, 612,
        619, 0, 758, 0,
        770, 777, 779, 790,
        778, 801, 809, 0,
        810, 811, 814, 821,
        0, 828, 810, 810,
        850, 860, 867, 874,
        886, 651, 682, 701,
        702, 701, 898, 899,
        903,
    ];

    /// <summary>`Room::printRoomDescriptionText` (room.cpp:745-750).</summary>
    public static int Description(int room) =>
        room >= 0 && room < Descriptions.Length ? Descriptions[room] : 0;
}
