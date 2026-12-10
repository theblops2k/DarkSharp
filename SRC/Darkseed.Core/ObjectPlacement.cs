namespace Darkseed.Core;

/// <summary>
/// Tabla de colocacion de objetos (ROOM/TOS1.NTE): 335 entradas de 3 bytes
/// (X, Y, sala) con las coordenadas en media resolucion (se multiplican por 2
/// para obtener pixeles de pantalla).
/// </summary>
public sealed class ObjectPlacement
{
    public readonly record struct Entry(int Index, int X, int Y, int Room);

    public List<Entry> Entries { get; } = [];

    public static ObjectPlacement Load(string roomDirectory)
    {
        var placement = new ObjectPlacement();
        string path = Path.Combine(roomDirectory, "TOS1.NTE");
        if (!File.Exists(path))
        {
            return placement;
        }
        byte[] data = File.ReadAllBytes(path);
        for (int i = 0; i + 2 < data.Length; i += 3)
        {
            placement.Entries.Add(new Entry(i / 3, data[i], data[i + 1], data[i + 2]));
        }
        return placement;
    }

    public IEnumerable<Entry> ForRoom(int room) =>
        Entries.Where(entry => entry.Room == room);

    /// <summary>
    /// Proyeccion del original: las coordenadas del fichero son píxeles
    /// relativos al origen de la sala (69,40) y la Y es la profundidad.
    /// Comprobado con ROOM0: la entrada (63,39) cae en la ventana (101,89) y
    /// la (108,108) sobre la cama (177,148).
    /// </summary>
    public (int X, int Y) ToScreen(Entry entry) =>
        (RoomDefinition.RoomX + entry.X, RoomDefinition.RoomY + entry.Y);

    /// <summary>Entrada de la sala mas cercana a un punto de pantalla.</summary>
    public Entry? Nearest(int room, int screenX, int screenY)
    {
        Entry? best = null;
        int bestDistance = int.MaxValue;
        foreach (Entry entry in ForRoom(room))
        {
            (int x, int y) = ToScreen(entry);
            int distance = Math.Abs(x - screenX) + Math.Abs(y - screenY);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = entry;
            }
        }
        return best;
    }
}
