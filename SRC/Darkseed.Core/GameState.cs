using System.Text;

namespace Darkseed.Core;

/// <summary>
/// Estado mutable del juego: el puntero id -> linea de TOSTEXT.BIN (tabla A del
/// DGROUP, 0x11BA) y los flags de "ya visto" (51b8, uno por linea).
///
/// El original guarda el puntero en memoria y lo avanza en cada interaccion;
/// aqui se replica con un fichero de estado portable. Ademas de ese estado
/// interno, se implementa el formato de guardado original `*.SAV` descrito en
/// FUN_14f2_5d73 (carga) y FUN_14f2_666c (escritura).
/// </summary>
public sealed class GameState
{
    /// <summary>Numero de variables/objetos del original (199).</summary>
    public const int ObjectCount = 199;

    /// <summary>Bytes de `didSpeech` (una entrada por texto de TOSTEXT.BIN).</summary>
    public const int SpeechCount = 978;

    /// <summary>Nombre incrustado en la cabecera del guardado (13 bytes).</summary>
    public const int SaveNameLength = 13;

    private const string PortExtensionMagic = "DSX1";

    /// <summary>id de objeto -> indice actual de TOSTEXT.BIN.</summary>
    public Dictionary<int, int> Pointers { get; } = [];

    /// <summary>Indices de TOSTEXT.BIN ya mostrados (equivalente a 51b8).</summary>
    public HashSet<int> Seen { get; } = [];

    /// <summary>Flags de historia (7e60, 7e8a, 5c22, ...).</summary>
    public Dictionary<string, int> Flags { get; } = [];

    /// <summary>Condicion de guion de 74b9: 73d4 != 0 o 73d2 > 0xfd20.</summary>
    public bool Story { get; set; }

    /// <summary>
    /// Etapa de la introduccion (5cee): 1 = pesadilla, 2 = dolor de cabeza
    /// medio, 3 = empeora (y 749 = "se acabo el tiempo").
    /// </summary>
    public int IntroStage { get; set; } = 1;

    /// <summary>5c22: pendiente el evento de acostarse (intro).</summary>
    public bool IntroPending { get; set; } = true;

    /// <summary>
    /// Objetos en el inventario (ids del catalogo), en orden de recogida: el
    /// original guarda un array de 42 y la barra respeta ese orden.
    /// </summary>
    public List<int> Inventory { get; } = [];

    /// <summary>
    /// objeto -> sala en la que esta guardado (`_objectVar.setMoveObjectRoom`:
    /// 250 bajo la almohada, 251 caja del escritorio, 252 maletero, 254
    /// inventario, 100 fuera del juego).
    /// </summary>
    public Dictionary<int, int> MovedObjects { get; } = [];

    public GameState()
    {
        ResetMovedObjects();
    }

    /// <summary>
    /// `Objects::reset` (objects.cpp:63-70): los 42 primeros objetos vuelven a
    /// `0xFF` ("sin sala") y el resto a 0. Se usa al crear el estado y al
    /// reiniciar partida (`newGame`); sin esto, tras `Clear()` todos los
    /// objetos parecen movidos y `DisableConnectorsForMovedObjects` apaga los
    /// conectores de la sala (en ROOM0 los 23), con lo que no se puede entrar
    /// por ninguna puerta ni pulsar objetos.
    /// </summary>
    public void ResetMovedObjects()
    {
        MovedObjects.Clear();
        for (int i = 0; i < 42; i++)
        {
            MovedObjects[i] = 255;
        }
    }

    /// <summary>
    /// `Objects::getMoveObjectRoom`: mismo valor por defecto que `reset`
    /// (0xFF para los 42 primeros, 0 para el resto), no 0 para todo.
    /// </summary>
    public int GetMoveObjectRoom(int obj) =>
        MovedObjects.TryGetValue(obj, out int room) ? room : (obj < 42 ? 0xFF : 0);

    public void SetMoveObjectRoom(int obj, int room) => MovedObjects[obj] = room;

    /// <summary>
    /// `_objectRunningCode[obj]` (objects.cpp): codigos de ejecucion que el
    /// original usa para cadenas de animacion (telefono 47, paquete 140,
    /// tarjeta de cop 53, Dreketh 72), independientes de `_objectVar`.
    /// </summary>
    public Dictionary<int, int> RunningCodes { get; } = [];

    public int GetObjectRunningCode(int obj) =>
        RunningCodes.TryGetValue(obj, out int value) ? value : 0;

    public void SetObjectRunningCode(int obj, int value) => RunningCodes[obj] = value;

    /// <summary>
    /// `_moveObjectXY[obj]` (objects.cpp:66-85): posicion de los objetos que se
    /// mueven solos (19 el palo, 45 el perro, 141 Delbert). Es independiente de
    /// la posicion del sprite en la sala.
    /// </summary>
    public Dictionary<int, (int X, int Y)> MoveObjectXY { get; } = [];

    public (int X, int Y) GetMoveObjectPosition(int obj) =>
        MoveObjectXY.TryGetValue(obj, out (int X, int Y) pos) ? pos : (0, 0);

    public void SetMoveObjectPosition(int obj, int x, int y) =>
        MoveObjectXY[obj] = (x, y);

    public void SetMoveObjectX(int obj, int x)
    {
        (int X, int Y) pos = GetMoveObjectPosition(obj);
        MoveObjectXY[obj] = (x, pos.Y);
    }

    public void SetMoveObjectY(int obj, int y)
    {
        (int X, int Y) pos = GetMoveObjectPosition(obj);
        MoveObjectXY[obj] = (pos.X, y);
    }

    /// <summary>Objetos guardados en una sala concreta (250, 251, 252...).</summary>
    public IEnumerable<int> ObjectsIn(int room) =>
        MovedObjects.Where(pair => pair.Value == room).Select(pair => pair.Key);

    /// <summary>Reloj del juego en segundos (0x7e8e = 9:00).</summary>
    public int TimeInSeconds { get; set; } = 0x7E8E;

    /// <summary>Dia actual (empieza en 1).</summary>
    public int Day { get; set; } = 1;

    /// <summary>Sala actual (0x90cc en el original).</summary>
    public int Room { get; set; }

    /// <summary>Sala anterior (0x789e en el original).</summary>
    public int PreviousRoom { get; set; }

    /// <summary>Posicion del jugador (0x75c0/0x75c2 en el original).</summary>
    public int PlayerX { get; set; } = 223;

    public int PlayerY { get; set; } = 190;

    /// <summary>Direccion del jugador (0..3); el original no la guarda.</summary>
    public int PlayerFacing { get; set; } = (int)Direction.Down;

    /// <summary>Area de llegada actual; el original no la guarda.</summary>
    public int CurrentArea { get; set; }

    /// <summary>Estado del interruptor Sounds/Silent del menu.</summary>
    public bool SoundMuted { get; set; }

    /// <summary>Nombre incrustado en la cabecera del guardado (13 bytes).</summary>
    public string SaveName { get; set; } = "";

    /// <summary>
    /// `Sound::_didSpeech` (978 bytes): textos cuya voz ya sono. El original
    /// los guarda al final del `*.SAV` y los carga en FUN_14f2_5d73.
    /// </summary>
    public byte[] DidSpeech { get; } = new byte[SpeechCount];

    /// <summary>Variable de objeto `_objectVar[index]` (199 en el original).</summary>
    public int ObjectVar(int index) =>
        Flags.TryGetValue($"o{index}", out int value) ? value : 0;

    public void SetObjectVar(int index, int value) => Flags[$"o{index}"] = value;

    /// <summary>Base real de `_objectVar` en DS (`DAT_2e47_7dc4`).</summary>
    public const int ObjectVarAddress = 0x7DC4;

    /// <summary>
    /// Normaliza un nombre de flag. Las tablas (y los `state.dat` antiguos)
    /// escriben a veces la direccion DS de un `objectVar` en vez de su indice:
    /// la tabla empieza en 0x7DC4 y cada entrada es una palabra, asi que
    /// `7DF0` = o22 y `7E60` = o78. Cualquier otro nombre se deja igual.
    /// </summary>
    public static string CanonicalFlagName(string name)
    {
        if (name.Length == 4 &&
            int.TryParse(name, System.Globalization.NumberStyles.HexNumber,
                         System.Globalization.CultureInfo.InvariantCulture,
                         out int address))
        {
            int offset = address - ObjectVarAddress;
            if (offset >= 0 && offset < 2 * ObjectCount && (offset & 1) == 0)
            {
                return $"o{offset / 2}";
            }
        }
        return name;
    }

    /// <summary>
    /// Sustituye todo el estado por otro. Se usa al cargar un `*.SAV` sin
    /// cambiar la instancia compartida por las referencias del juego.
    /// </summary>
    public void CopyFrom(GameState other)
    {
        Pointers.Clear();
        foreach (var pair in other.Pointers)
        {
            Pointers[pair.Key] = pair.Value;
        }
        Seen.Clear();
        foreach (int index in other.Seen)
        {
            Seen.Add(index);
        }
        Flags.Clear();
        foreach (var pair in other.Flags)
        {
            Flags[pair.Key] = pair.Value;
        }
        Story = other.Story;
        IntroStage = other.IntroStage;
        IntroPending = other.IntroPending;
        Inventory.Clear();
        Inventory.AddRange(other.Inventory);
        MovedObjects.Clear();
        foreach (var pair in other.MovedObjects)
        {
            MovedObjects[pair.Key] = pair.Value;
        }
        RunningCodes.Clear();
        foreach (var pair in other.RunningCodes)
        {
            RunningCodes[pair.Key] = pair.Value;
        }
        MoveObjectXY.Clear();
        foreach (var pair in other.MoveObjectXY)
        {
            MoveObjectXY[pair.Key] = pair.Value;
        }
        TimeInSeconds = other.TimeInSeconds;
        Day = other.Day;
        Room = other.Room;
        PreviousRoom = other.PreviousRoom;
        PlayerX = other.PlayerX;
        PlayerY = other.PlayerY;
        PlayerFacing = other.PlayerFacing;
        CurrentArea = other.CurrentArea;
        SoundMuted = other.SoundMuted;
        SaveName = other.SaveName;
        Array.Copy(other.DidSpeech, DidSpeech, SpeechCount);
    }

    /// <summary>
    /// Estado inicial para la CLI. <c>Pointers</c> no existe en el original:
    /// las tablas de descripcion son constantes (printTosText solo marca el
    /// array de voces 0x51B8). Se siembra con la respuesta de "mirar" para que
    /// <c>state --show</c> y <c>interact --advance</c> tengan un punto de
    /// partida real dentro del bloque de texto del objeto.
    /// </summary>
    public static GameState FromCatalog(ObjectCatalog catalog)
    {
        var state = new GameState();
        foreach (int id in catalog.KnownIds)
        {
            int pointer = catalog.GetLookText(id);
            if (pointer is > 0 and < ObjectCatalog.NoText)
            {
                state.Pointers[id] = pointer;
            }
        }
        return state;
    }

    /// <summary>
    /// Devuelve la linea actual del objeto y avanza el puntero dentro de la
    /// cadena [start..end]. Si el puntero sale de la cadena, no avanza.
    /// </summary>
    public bool TryTake(int id, int start, int end, out int line)
    {
        line = 0;
        if (!Pointers.TryGetValue(id, out int current))
        {
            Pointers[id] = start;
            current = start;
        }
        if (current < start || current > end)
        {
            current = start;
        }
        line = current;
        Seen.Add(line);
        if (current < end)
        {
            Pointers[id] = current + 1;
        }
        return true;
    }

    /// <summary>
    /// Formato de estado portable (`state.dat`), no el `*.SAV` original. Se
    /// conserva para no depender de guardados nativos durante el desarrollo.
    /// </summary>
    public void Save(string path)
    {
        using var writer = new StreamWriter(path);
        foreach (int id in Pointers.Keys.Order())
        {
            writer.WriteLine($"P\t{id}\t{Pointers[id]}");
        }
        foreach (int index in Seen.Order())
        {
            writer.WriteLine($"S\t{index}");
        }
        foreach (string flag in Flags.Keys.Order())
        {
            writer.WriteLine($"F\t{flag}\t{Flags[flag]}");
        }
        writer.WriteLine($"Y\t{(Story ? 1 : 0)}");
        writer.WriteLine($"I\t{IntroStage}\t{(IntroPending ? 1 : 0)}");
        foreach (int item in Inventory)
        {
            writer.WriteLine($"V\t{item}");
        }
        foreach (var pair in MovedObjects.OrderBy(pair => pair.Key))
        {
            writer.WriteLine($"M\t{pair.Key}\t{pair.Value}");
        }
        foreach (var pair in RunningCodes.OrderBy(pair => pair.Key))
        {
            writer.WriteLine($"C\t{pair.Key}\t{pair.Value}");
        }
        foreach (var pair in MoveObjectXY.OrderBy(pair => pair.Key))
        {
            writer.WriteLine($"O\t{pair.Key}\t{pair.Value.X}\t{pair.Value.Y}");
        }
        writer.WriteLine($"T\t{Day}\t{TimeInSeconds}");
        writer.WriteLine($"R\t{Room}");
        writer.WriteLine($"Q\t{PreviousRoom}");
        writer.WriteLine($"X\t{PlayerX}\t{PlayerY}");
        writer.WriteLine($"D\t{PlayerFacing}");
        writer.WriteLine($"A\t{CurrentArea}");
        writer.WriteLine($"U\t{(SoundMuted ? 1 : 0)}");
        writer.WriteLine($"N\t{SaveName}");
        for (int i = 0; i < SpeechCount; i++)
        {
            if (DidSpeech[i] != 0)
            {
                writer.WriteLine($"H\t{i}");
            }
        }
    }

    /// <summary>
    /// Lee `state.dat` (formato portable). Devuelve un estado vacio si el
    /// fichero no existe.
    /// </summary>
    public static GameState Load(string path)
    {
        var state = new GameState();
        if (!File.Exists(path))
        {
            return state;
        }
        foreach (string raw in File.ReadAllLines(path))
        {
            state.ApplyLine(raw);
        }
        return state;
    }

    private void ApplyLine(string raw)
    {
        // La extension DSX1 se lee con `ReadToEnd().Split('\n')`: en Windows
        // cada linea conserva el `\r`. Los enteros lo toleran, pero los flags
        // booleanos (`Y`, `I`, `U`) y el nombre (`N`) no, asi que se elimina
        // antes de separar los campos.
        string[] fields = raw.TrimEnd('\r').TrimStart('\uFEFF').Split('\t');
        if (fields.Length < 2)
        {
            return;
        }
        switch (fields[0])
        {
            case "P":
                Pointers[int.Parse(fields[1])] = int.Parse(fields[2]);
                break;
            case "S":
                Seen.Add(int.Parse(fields[1]));
                break;
            case "F":
                Flags[CanonicalFlagName(fields[1])] = int.Parse(fields[2]);
                break;
            case "Y":
                Story = fields[1] == "1";
                break;
            case "I":
                IntroStage = int.Parse(fields[1]);
                IntroPending = fields.Length > 2 && fields[2] == "1";
                break;
            case "V":
                Inventory.Add(int.Parse(fields[1]));
                break;
            case "M":
                MovedObjects[int.Parse(fields[1])] = int.Parse(fields[2]);
                break;
            case "C":
                RunningCodes[int.Parse(fields[1])] = int.Parse(fields[2]);
                break;
            case "O":
                MoveObjectXY[int.Parse(fields[1])] =
                    (int.Parse(fields[2]), int.Parse(fields[3]));
                break;
            case "T":
                Day = int.Parse(fields[1]);
                TimeInSeconds = int.Parse(fields[2]);
                break;
            case "R":
                Room = int.Parse(fields[1]);
                break;
            case "Q":
                PreviousRoom = int.Parse(fields[1]);
                break;
            case "X":
                PlayerX = int.Parse(fields[1]);
                PlayerY = int.Parse(fields[2]);
                break;
            case "D":
                PlayerFacing = int.Parse(fields[1]);
                break;
            case "A":
                CurrentArea = int.Parse(fields[1]);
                break;
            case "U":
                SoundMuted = fields[1] == "1";
                break;
            case "N":
                SaveName = fields[1];
                break;
            case "H":
                int speech = int.Parse(fields[1]);
                if (speech is >= 0 and < SpeechCount)
                {
                    DidSpeech[speech] = 1;
                }
                break;
        }
    }

    /// <summary>
    /// Escribe el `*.SAV` original de Dark Seed. El bloque base es identico al
    /// de FUN_14f2_666c (incluido el nombre de 13 bytes y los 978 bytes de
    /// didSpeech); despues se anade una extension opcional `DSX1` con el estado
    /// que el original no guardaba. El original ignora los bytes sobrantes.
    /// </summary>
    public void SaveSav(string path, string? displayName = null)
    {
        string name = string.IsNullOrWhiteSpace(displayName) ? SaveName : displayName;
        if (string.IsNullOrWhiteSpace(name))
        {
            name = Path.GetFileNameWithoutExtension(path);
        }
        name = name.ToUpperInvariant();
        SaveName = name;

        using var stream = File.Create(path);

        // 199 * (objectVar, runningCode, moveObjectRoom). FUN_14f2_666c los
        // escribe intercalados por objeto, no en tres bloques.
        for (int i = 0; i < ObjectCount; i++)
        {
            WriteBe16(stream, ObjectVar(i));
            WriteBe16(stream, GetObjectRunningCode(i));
            stream.WriteByte((byte)GetMoveObjectRoom(i));
        }

        // 199 * moveObjectX seguido de 199 * moveObjectY.
        for (int i = 0; i < ObjectCount; i++)
        {
            WriteBe16(stream, GetMoveObjectPosition(i).X);
        }
        for (int i = 0; i < ObjectCount; i++)
        {
            WriteBe16(stream, GetMoveObjectPosition(i).Y);
        }

        int inventoryCount = Math.Clamp(Inventory.Count, 0, 255);
        stream.WriteByte((byte)inventoryCount);
        for (int i = 0; i < inventoryCount; i++)
        {
            stream.WriteByte((byte)Inventory[i]);
        }

        // El reloj es little-endian; el resto de enteros del guardado son BE.
        WriteLe32(stream, unchecked((uint)TimeInSeconds));
        stream.WriteByte((byte)IntroStage);
        stream.WriteByte((byte)Room);
        stream.WriteByte((byte)PreviousRoom);
        WriteBe16(stream, PlayerX);
        WriteBe16(stream, PlayerY);
        stream.Write(EncodeSaveName(name));
        stream.Write(DidSpeech, 0, SpeechCount);

        WritePortExtension(stream);
    }

    /// <summary>
    /// Lee un `*.SAV` original (o uno del port con extension `DSX1`). Lanza
    /// InvalidDataException si el fichero no tiene el tamano minimo o esta
    /// truncado.
    /// </summary>
    public static GameState LoadSav(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length < 2794)
        {
            throw new InvalidDataException(
                $"SAV truncado: {stream.Length} bytes (minimo 2794)");
        }

        var state = new GameState();

        for (int i = 0; i < ObjectCount; i++)
        {
            int value = ReadBe16(stream);
            if (value != 0)
            {
                state.SetObjectVar(i, value);
            }
            value = ReadBe16(stream);
            if (value != 0)
            {
                state.SetObjectRunningCode(i, value);
            }
            int room = ReadByteChecked(stream);
            // Los 42 primeros se guardan siempre (incluido 0) para conservar
            // exactamente el 0xFF inicial; el resto usa 0 como valor ausente.
            if (room != 0 || i < 42)
            {
                state.SetMoveObjectRoom(i, room);
            }
        }

        var xs = new int[ObjectCount];
        var ys = new int[ObjectCount];
        for (int i = 0; i < ObjectCount; i++)
        {
            xs[i] = ReadBe16(stream);
        }
        for (int i = 0; i < ObjectCount; i++)
        {
            ys[i] = ReadBe16(stream);
        }
        for (int i = 0; i < ObjectCount; i++)
        {
            if (xs[i] != 0 || ys[i] != 0)
            {
                state.SetMoveObjectPosition(i, xs[i], ys[i]);
            }
        }

        int inventoryCount = ReadByteChecked(stream);
        for (int i = 0; i < inventoryCount; i++)
        {
            state.Inventory.Add(ReadByteChecked(stream));
        }

        state.TimeInSeconds = unchecked((int)ReadLe32(stream));
        state.IntroStage = ReadByteChecked(stream);
        state.Room = ReadByteChecked(stream);
        state.PreviousRoom = ReadByteChecked(stream);
        state.PlayerX = ReadBe16(stream);
        state.PlayerY = ReadBe16(stream);
        state.SaveName = ReadSaveName(stream);
        stream.ReadExactly(state.DidSpeech);

        state.ReadPortExtension(stream);
        return state;
    }

    private void WritePortExtension(Stream stream)
    {
        using var writer = new StreamWriter(
            stream, new UTF8Encoding(false), 1024, leaveOpen: true);
        writer.WriteLine(PortExtensionMagic);
        foreach (int id in Pointers.Keys.Order())
        {
            writer.WriteLine($"P\t{id}\t{Pointers[id]}");
        }
        foreach (int index in Seen.Order())
        {
            writer.WriteLine($"S\t{index}");
        }
        // objectVar ya va en el bloque nativo; aqui solo los flags del port.
        foreach (string flag in Flags.Keys.Order())
        {
            if (!flag.StartsWith('o'))
            {
                writer.WriteLine($"F\t{flag}\t{Flags[flag]}");
            }
        }
        writer.WriteLine($"Y\t{(Story ? 1 : 0)}");
        writer.WriteLine($"I\t{IntroStage}\t{(IntroPending ? 1 : 0)}");
        // El dia es estado del port; el reloj si va en el bloque nativo.
        writer.WriteLine($"T\t{Day}\t{TimeInSeconds}");
        writer.WriteLine($"D\t{PlayerFacing}");
        writer.WriteLine($"A\t{CurrentArea}");
        writer.WriteLine($"U\t{(SoundMuted ? 1 : 0)}");
        writer.WriteLine($"N\t{SaveName}");
    }

    private void ReadPortExtension(Stream stream)
    {
        if (stream.Position + 4 > stream.Length)
        {
            return;
        }
        Span<byte> magic = stackalloc byte[4];
        stream.ReadExactly(magic);
        if (!magic.SequenceEqual("DSX1"u8))
        {
            return;
        }
        using var reader = new StreamReader(
            stream, Encoding.UTF8, false, 1024, leaveOpen: true);
        foreach (string raw in reader.ReadToEnd().Split('\n'))
        {
            ApplyLine(raw);
        }
    }

    private static byte[] EncodeSaveName(string name)
    {
        var bytes = new byte[SaveNameLength];
        int length = Math.Min(name.Length, SaveNameLength - 1);
        for (int i = 0; i < length; i++)
        {
            char ch = name[i];
            bytes[i] = ch is >= ' ' and <= '~' ? (byte)ch : (byte)'?';
        }
        return bytes;
    }

    private static string ReadSaveName(Stream stream)
    {
        var bytes = new byte[SaveNameLength];
        stream.ReadExactly(bytes);
        int length = 0;
        while (length < bytes.Length && bytes[length] != 0)
        {
            length++;
        }
        return Encoding.ASCII.GetString(bytes, 0, length).Trim();
    }

    private static void WriteBe16(Stream stream, int value)
    {
        stream.WriteByte((byte)(value >> 8));
        stream.WriteByte((byte)value);
    }

    private static int ReadBe16(Stream stream)
    {
        int hi = ReadByteChecked(stream);
        int lo = ReadByteChecked(stream);
        return (short)((hi << 8) | lo);
    }

    private static void WriteLe32(Stream stream, uint value)
    {
        stream.WriteByte((byte)value);
        stream.WriteByte((byte)(value >> 8));
        stream.WriteByte((byte)(value >> 16));
        stream.WriteByte((byte)(value >> 24));
    }

    private static uint ReadLe32(Stream stream)
    {
        uint b0 = (uint)ReadByteChecked(stream);
        uint b1 = (uint)ReadByteChecked(stream);
        uint b2 = (uint)ReadByteChecked(stream);
        uint b3 = (uint)ReadByteChecked(stream);
        return b0 | (b1 << 8) | (b2 << 16) | (b3 << 24);
    }

    private static int ReadByteChecked(Stream stream)
    {
        int value = stream.ReadByte();
        if (value < 0)
        {
            throw new InvalidDataException("SAV truncado");
        }
        return value;
    }
}
