namespace Darkseed.Core;

/// <summary>
/// Conjunto de sprites animado de un objeto: el .NSP con los graficos y el
/// .OBT con las tablas de animacion.
///
/// Formato .OBT: 20 registros (uno por hueco de objeto) de 161 bytes. Cada
/// registro es 1 byte de "count" seguido de hasta 20 entradas de 8 bytes:
///   byte 0    signo de X (1 = negativo)
///   byte 1-2  X en centipixels (se divide entre 100)
///   byte 3    signo de Y (1 = negativo)
///   byte 4-5  Y en centipixels
///   byte 6    indice de frame del sprite
///   byte 7    velocidad (frames de espera antes del siguiente punto)
/// </summary>
public sealed class ObjectAnimation
{
    public const int RecordSize = 161;
    public const int EntrySize = 8;
    public const int MaxEntries = 20;

    public SpriteSet Set { get; }
    public string Name { get; }

    private readonly List<List<ObjectPath>> _records = [];
    private readonly List<int> _numFrames = [];

    private ObjectAnimation(SpriteSet set, string name)
    {
        Set = set;
        Name = name;
    }

    public static ObjectAnimation Load(string roomDirectory, string nspName)
    {
        string baseName = Path.GetFileNameWithoutExtension(nspName);
        var set = SpriteSet.LoadFile(Path.Combine(roomDirectory, baseName + ".NSP"));
        var animation = new ObjectAnimation(set, baseName);

        string obtPath = Path.Combine(roomDirectory, baseName + ".OBT");
        if (File.Exists(obtPath))
        {
            byte[] data = File.ReadAllBytes(obtPath);
            int records = data.Length / RecordSize;
            for (int r = 0; r < records; r++)
            {
                int offset = r * RecordSize;
                // _numFrames es el byte tal cual (puede ser > 20); el motor
                // original indexa _deltaX/_deltaY/_frameNo/_frameDuration con
                // ese valor, aunque solo se leen 20 entradas.
                int numFrames = data[offset];
                int count = Math.Min(numFrames, MaxEntries);
                animation._numFrames.Add(numFrames);
                var points = new List<ObjectPath>(count);
                for (int i = 0; i < count; i++)
                {
                    int entry = offset + 1 + i * EntrySize;
                    if (entry + EntrySize > data.Length)
                    {
                        break;
                    }
                    // El codigo original calcula valor = byte1 + (byte2 << 8)
                    // (orden little endian) y lo divide entre 100.
                    int x = (data[entry + 1] | (data[entry + 2] << 8)) / 100;
                    int y = (data[entry + 4] | (data[entry + 5] << 8)) / 100;
                    if (data[entry] != 0)
                    {
                        x = -x;
                    }
                    if (data[entry + 3] != 0)
                    {
                        y = -y;
                    }
                    points.Add(new ObjectPath(x, y, data[entry + 6], data[entry + 7]));
                }
                animation._records.Add(points);
            }
        }
        return animation;
    }
    public int RecordCount => _records.Count;

    /// <summary>getTotalAnim(): numero de registros .OBT (normalmente 20).</summary>
    public int TotalAnims => _records.Count;

    public List<ObjectPath> GetRecord(int index) =>
        index >= 0 && index < _records.Count ? _records[index] : [];

    /// <summary>_numFrames del registro: frames que recorre la animacion.</summary>
    public int NumFrames(int record) =>
        record >= 0 && record < _numFrames.Count ? _numFrames[record] : 0;

    /// <summary>
    /// Entrada frame del registro. El motor original guarda cuatro arrays
    /// paralelos de 20 posiciones; aqui salen del mismo .OBT.
    /// </summary>
    private ObjectPath Frame(int record, int frame)
    {
        List<ObjectPath> points = GetRecord(record);
        if (frame < 0 || frame >= points.Count)
        {
            return default;
        }
        return points[frame];
    }

    /// <summary>_deltaX[frame] en pixeles (ya dividido entre 100).</summary>
    public int DeltaX(int record, int frame) => Frame(record, frame).X;

    /// <summary>_deltaY[frame] en pixeles (ya dividido entre 100).</summary>
    public int DeltaY(int record, int frame) => Frame(record, frame).Y;

    /// <summary>_frameNo[frame]: indice de sprite que muestra ese frame.</summary>
    public int FrameNo(int record, int frame) => Frame(record, frame).Frame;

    /// <summary>_frameDuration[frame]: ticks de espera antes del siguiente.</summary>
    public int FrameDuration(int record, int frame) => Frame(record, frame).Speed;

    /// <summary>containsSpriteAt(frame) del Nsp del jugador.</summary>
    public bool ContainsSpriteAt(int frame) =>
        frame >= 0 && frame < Set.Sprites.Length;

    /// <summary>Frame a mostrar tras "ticks" unidades de animacion.</summary>
    public int FrameAt(int record, int ticks)
    {
        List<ObjectPath> points = GetRecord(record);
        if (points.Count == 0)
        {
            return 0;
        }
        int acc = 0;
        foreach (ObjectPath point in points)
        {
            acc += Math.Max(1, point.Speed);
            if (ticks < acc)
            {
                return point.Frame;
            }
        }
        return points[^1].Frame;
    }
}

/// <summary>Punto de una animacion: posicion relativa, frame y velocidad.</summary>
public readonly record struct ObjectPath(int X, int Y, int Frame, int Speed);
