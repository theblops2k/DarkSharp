namespace Darkseed.Core;

/// <summary>
/// Nombre corto y legible de cada sala para la interfaz (menú de guardado).
/// El número de sala es un valor interno del motor y no debe mostrarse al
/// jugador. Los rótulos usan solo caracteres de TOSFONT.NSP (sin tildes ni
/// signos de apertura) y caben en una tarjeta de 170 px.
/// </summary>
public static class RoomNames
{
    // 0..68. Los nombres siguen las descripciones de RoomsCheck.md.
    private static readonly string[] Spanish =
    [
        "DORMITORIO", "DORMITORIO", "PASADIZO", "ESCALERA SECRETA",
        "CUARTO DE BANO", "PASILLO ARRIBA", "PASILLO ABAJO", "SALON",
        "COCINA", "ESTUDIO", "CALLE", "TIENDA", "CALLE", "AZOTEA",
        "CAMINO", "COMISARIA", "TIENDA", "BIBLIOTECA", "BIBLIOTECA",
        "ESTANTERIAS", "ESTANTERIAS", "ESTANTERIAS", "ESTANTERIAS",
        "DESCONOCIDO", "CEMENTERIO", "CEMENTERIO", "MAUSOLEO",
        "CEMENTERIO", "BIBLIOTECA", "DESCONOCIDO", "CELDA", "PATIO",
        "PATIO", "GARAJE", "COCHE", "ANTESALA", "BALCON", "URNAS",
        "GUARDERIA", "PASILLO GIGER", "DISENO", "TUNEL", "LABORATORIO",
        "OBSERVATORIO", "TUNEL", "SANGUJUELA", "NAVE", "DESCONOCIDO",
        "CATACUMBAS", "CATACUMBAS", "ANCIANOS", "NEXO", "DESCONOCIDO",
        "ABISMO", "PRISION", "DREKETH", "ARCHIVOS", "PRISION", "CELDAS",
        "CELDA GIGER", "NAVE", "ATICO", "SOTANO", "AL PUEBLO", "BARBERIA",
        "AL CEMENTERIO", "AL ABISMO", "DREKETH", "CATACUMBAS",
    ];

    private static readonly string[] English =
    [
        "BEDROOM", "BEDROOM", "SECRET PASSAGE", "SECRET STAIRS",
        "BATHROOM", "UPSTAIRS HALL", "DOWNSTAIRS HALL", "LIVING ROOM",
        "KITCHEN", "STUDY", "STREET", "FOOD MART", "STREET", "ROOFTOP",
        "STONE PATH", "POLICE STATION", "FOOD MART", "LIBRARY", "LIBRARY",
        "STACKS", "STACKS", "STACKS", "STACKS", "UNKNOWN", "CEMETERY GATE",
        "CEMETERY", "MAUSOLEUM", "CEMETERY", "LIBRARY", "UNKNOWN",
        "POLICE CELL", "DELBERT'S YARD", "SIDE YARD", "GARAGE",
        "CAR INTERIOR", "ANTECHAMBER", "BALCONY", "URN ROOM", "NURSERY",
        "GIGER HALL", "DESIGN ROOM", "TUNNEL", "LAB", "OBSERVATORY",
        "TUNNEL", "LEECH ROOM", "STARSHIP", "UNKNOWN", "CATACOMBS",
        "CATACOMBS", "ANCIENTS", "POWER NEXUS", "UNKNOWN", "ABYSS",
        "GIGER PRISON", "DREKETH", "ARCHIVES", "PRISON GATE",
        "PRISON CELLS", "PRISON CELL", "INSTRUMENTS", "ATTIC", "CELLAR",
        "TO TOWN", "BARBER", "TO CEMETERY", "TO ABYSS", "DREK POST",
        "TO CATACOMBS",
    ];

    /// <summary>
    /// Nombre corto de la sala; si el número queda fuera de 0..68 devuelve
    /// un rótulo neutro.
    /// </summary>
    public static string Short(int room, bool spanish)
    {
        string[] table = spanish ? Spanish : English;
        if (room >= 0 && room < table.Length)
        {
            return table[room];
        }
        return spanish ? "DESCONOCIDO" : "UNKNOWN";
    }
}
