namespace Darkseed.Core;

/// <summary>Regla de interaccion extraida de FUN_1e10_74b9 / 1e10_417b.</summary>
public readonly record struct RoomRule(
    int Room, int AreaId, string? Flag, string? Op, int? Value,
    string Action, string Data, string? Note,
    int? PosX = null, int? PosY = null, int? Dir = null);

/// <summary>Resultado de evaluar las reglas de una interaccion.</summary>
public sealed record InteractionOutcome(
    bool Blocked, int? TextIndex,
    List<(string SpriteSet, int Animation, int Slot)> Loads,
    List<string> Notes, bool Fallback = false)
{
    /// <summary>Destino al que el original manda caminar (0x6f18/0x6f1a).</summary>
    public (int X, int Y)? Move { get; init; }

    /// <summary>Direccion a la que mira el jugador despues (0x5c1c).</summary>
    public int? Face { get; init; }

    /// <summary>Flags de estado que escribe la interaccion (7e60, 5cee...).</summary>
    public List<(string Flag, int Value)> Sets { get; init; } = [];
}

/// <summary>
/// Tabla de reglas por sala. El formato del fichero es TSV:
///   sala \t area_id \t flag \t op \t valor \t accion \t dato \t nota
///   accion = text | load | disable
///   flag "-" = sin condicion; el flag "story" vale (73d4 != 0 || 73d2 > 0xfd20)
/// </summary>
public sealed class RoomScript
{
    public List<RoomRule> Rules { get; } = [];

    public static RoomScript LoadDefault()
    {
        using var stream = typeof(RoomScript).Assembly
            .GetManifestResourceStream("Darkseed.Core.data.room_rules.tsv")
            ?? throw new InvalidOperationException("falta el recurso de reglas");
        using var reader = new StreamReader(stream);
        var script = new RoomScript();
        while (reader.ReadLine() is string raw)
        {
            string line = raw.TrimEnd();
            if (line.Trim().Length == 0 || line.TrimStart().StartsWith('#'))
            {
                continue;
            }
            string[] fields = line.Split('\t');
            if (fields.Length < 7)
            {
                continue;
            }
            int? posX = null, posY = null, dir = null;
            if (fields.Length > 8 && fields[8] != "-")
            {
                string[] parts = fields[8].Split(',');
                posX = int.Parse(parts[0]);
                posY = int.Parse(parts[1]);
            }
            if (fields.Length > 9 && fields[9] != "-")
            {
                dir = int.Parse(fields[9]);
            }
            script.Rules.Add(new RoomRule(
                int.Parse(fields[0]),
                int.Parse(fields[1]),
                fields[2] == "-" ? null : fields[2],
                fields[3] == "-" ? null : fields[3],
                fields[4] == "-" ? null : int.Parse(fields[4]),
                fields[5],
                fields[6],
                fields.Length > 7 && fields[7].Length > 0 ? fields[7] : null,
                posX, posY, dir));
        }
        return script;
    }

    public IEnumerable<RoomRule> ForRoom(int room) =>
        Rules.Where(rule => rule.Room == -1 || rule.Room == room);

    /// <summary>
    /// Evalua las reglas para una interaccion concreta. Los ids de area
    /// menores que -100 son reglas de inventario: -100 = cualquier objeto,
    /// -101 = objeto 1, -102 = objeto 2, ...
    /// </summary>
    public InteractionOutcome Evaluate(int room, int areaId, GameState state,
                                       int itemId = -1, int x = -1, int y = -1,
                                       int dir = -1)
    {
        bool blocked = false;
        int? text = null;
        int? fallback = null;
        var loads = new List<(string, int, int)>();
        var notes = new List<string>();
        (int X, int Y)? move = null;
        int? face = null;
        var sets = new List<(string, int)>();

        foreach (RoomRule rule in Rules)
        {
            if (rule.Room != -1 && rule.Room != room)
            {
                continue;
            }
            if (rule.AreaId != -1 && rule.AreaId != areaId)
            {
                if (rule.AreaId <= -100)
                {
                    int wanted = -rule.AreaId - 100;
                    if (wanted != 0 && wanted != itemId)
                    {
                        continue;
                    }
                }
                else
                {
                    continue;
                }
            }
            if (!Holds(rule, state))
            {
                continue;
            }
            if (rule.PosX is int px && (x != px || y != rule.PosY))
            {
                continue;
            }
            if (rule.Dir is int needDir && dir != needDir)
            {
                continue;
            }

            switch (rule.Action)
            {
                case "disable":
                    blocked = true;
                    if (rule.Note is not null)
                    {
                        notes.Add(rule.Note);
                    }
                    break;
                case "text":
                    text ??= int.Parse(rule.Data);
                    break;
                case "default":
                    fallback ??= int.Parse(rule.Data);
                    break;
                case "load":
                    string[] parts = rule.Data.Split(':');
                    loads.Add((parts[0],
                               parts.Length > 1 ? Convert.ToInt32(parts[1], 16) : 0,
                               parts.Length > 2 ? int.Parse(parts[2]) : 0));
                    break;
                case "move":
                    string[] xy = rule.Data.Split(',');
                    move ??= (int.Parse(xy[0]), int.Parse(xy[1]));
                    break;
                case "face":
                    face ??= int.Parse(rule.Data);
                    break;
                case "set":
                    string[] kv = rule.Data.Split('=');
                    sets.Add((kv[0], int.Parse(kv[1])));
                    break;
            }
        }

        text ??= fallback;
        return new InteractionOutcome(blocked, text, loads, notes,
                                     text is not null && fallback is not null &&
                                     text == fallback)
        {
            Move = move,
            Face = face,
            Sets = sets,
        };
    }

    public static bool Holds(RoomRule rule, GameState state) =>
        StateCondition.Holds(rule.Flag, rule.Op, rule.Value, state);
}
