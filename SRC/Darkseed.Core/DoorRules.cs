namespace Darkseed.Core;

/// <summary>Regla de transicion entre dos areas (FUN_1e10_74b9).</summary>
public readonly record struct DoorRule(
    int From, int To, string? Flag, string? Op, int? Value,
    string Action, string? Data, string? Note);

/// <summary>Resultado de evaluar el grafo de puertas.</summary>
public sealed record DoorOutcome(
    bool Blocked, int? TextIndex,
    List<(string SpriteSet, int Animation, int Slot)> Loads,
    string? Note)
{
    public (int X, int Y)? Teleport { get; init; }

    /// <summary>
    /// Textos de todas las guardas que se cumplen. El original encadena `if`
    /// independientes (`darkseed.cpp:736-778`), asi que 11-&gt;15/16 con hora
    /// &gt; 64800 y `o52 == 1` imprime 936 **y** 437; <see cref="TextIndex"/>
    /// conserva solo el primero.
    /// </summary>
    public List<int> Texts { get; init; } = [];
}

/// <summary>
/// Grafo de transiciones entre areas. El motor, al entrar en un area del
/// cuarto actual (caja del area y Flags == direccion del jugador), cambia
/// 0x90CC al campo Room de esa area; antes de cargar el cuarto nuevo evalua
/// estas condiciones. "-1" en From/To = cualquiera.
/// </summary>
public sealed class DoorRules
{
    public List<DoorRule> Rules { get; } = [];

    public static DoorRules LoadDefault()
    {
        using var stream = typeof(DoorRules).Assembly
            .GetManifestResourceStream("Darkseed.Core.data.door_rules.tsv")
            ?? throw new InvalidOperationException("falta el recurso de puertas");
        using var reader = new StreamReader(stream);
        return Parse(reader);
    }

    public static DoorRules Parse(TextReader reader)
    {
        var rules = new DoorRules();
        while (reader.ReadLine() is string raw)
        {
            string line = raw.TrimEnd();
            if (line.Length == 0 || line.TrimStart().StartsWith('#'))
            {
                continue;
            }
            string[] fields = line.Split('\t');
            if (fields.Length < 7)
            {
                continue;
            }
            rules.Rules.Add(new DoorRule(
                int.Parse(fields[0]),
                int.Parse(fields[1]),
                fields[2] == "-" ? null : fields[2],
                fields[3] == "-" ? null : fields[3],
                fields[4] == "-" ? null : int.Parse(fields[4]),
                fields[5],
                fields[6] == "-" ? null : fields[6],
                fields.Length > 7 && fields[7].Length > 0 ? fields[7] : null));
        }
        return rules;
    }

    /// <summary>
    /// Evalua la transicion from -> to. Devuelve null si no hay ninguna regla
    /// (el motor deja pasar sin mas). El original prueba primero **todas** las
    /// guardas (varias pueden imprimir texto) y solo si ninguna bloquea
    /// ejecuta la carga/animacion, asi que aqui se hace lo mismo en dos
    /// pasadas.
    /// </summary>
    public DoorOutcome? Check(int from, int to, GameState state,
                              RuleRuntime runtime = default)
    {
        DoorOutcome? blocked = null;
        foreach (DoorRule rule in Rules)
        {
            if (!Matches(rule, from, to, state, runtime))
            {
                continue;
            }
            if (rule.Action != "block")
            {
                continue;
            }
            DoorOutcome outcome = ToOutcome(rule);
            if (blocked is null)
            {
                blocked = outcome;
            }
            else if (outcome.TextIndex is int extra &&
                     !blocked.Texts.Contains(extra))
            {
                blocked.Texts.Add(extra);
            }
        }
        if (blocked is not null)
        {
            return blocked;
        }

        foreach (DoorRule rule in Rules)
        {
            if (rule.Action == "block" ||
                !Matches(rule, from, to, state, runtime))
            {
                continue;
            }
            return ToOutcome(rule);
        }
        return null;
    }

    private static bool Matches(DoorRule rule, int from, int to,
                                GameState state, RuleRuntime runtime)
    {
        if (rule.From != -1 && rule.From != from)
        {
            return false;
        }
        if (rule.To != -1 && rule.To != to)
        {
            return false;
        }
        return StateCondition.Holds(rule.Flag, rule.Op, rule.Value, state,
                                    runtime);
    }

    private static DoorOutcome ToOutcome(DoorRule rule)
    {
        switch (rule.Action)
        {
            case "block":
                int? text = rule.Data is null ? null : int.Parse(rule.Data);
                return new DoorOutcome(true, text, [], rule.Note)
                {
                    Texts = text is int t ? [t] : [],
                };
            case "load":
                string[] parts = rule.Data!.Split(':');
                return new DoorOutcome(false, null,
                    [(parts[0],
                      parts.Length > 1 ? Convert.ToInt32(parts[1], 16) : 0,
                      parts.Length > 2 ? int.Parse(parts[2]) : 0)],
                    rule.Note);
            case "teleport":
                string[] xy = rule.Data!.Split(',');
                return new DoorOutcome(false, null, [], rule.Note)
                {
                    Teleport = (int.Parse(xy[0]), int.Parse(xy[1])),
                };
            default:
                return new DoorOutcome(false, null, [], rule.Note);
        }
    }
}
