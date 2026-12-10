namespace Darkseed.Core;

/// <summary>
/// Punto al que camina el jugador al hacer clic en un area y direccion que
/// toma al llegar. Sale de FUN_1e10_74b9: tablas estaticas por id de area
/// (X en DS:0x349F, Y en DS:0x362D, direccion en DS:0x36F4) mas los casos
/// especiales que el dispatcher resuelve a mano. Id = objeto del conector (o
/// campo Room del area). Cada fila admite dos condiciones (flag/op/valor y
/// flag2/op2/valor2); las dos tienen que cumplirse. Ver <see cref="StateCondition"/>.
/// </summary>
public readonly record struct WalkTarget(
    int Id, int Room, string? Flag, string? Op, int? Value,
    string X, int Y, int Face, string? Note,
    string? Flag2, string? Op2, int? Value2);

public sealed class WalkTargets
{
    public List<WalkTarget> Entries { get; } = [];

    public static WalkTargets LoadDefault()
    {
        using var stream = typeof(WalkTargets).Assembly
            .GetManifestResourceStream("Darkseed.Core.data.walk_targets.tsv")
            ?? throw new InvalidOperationException("falta el recurso de puntos de caminata");
        using var reader = new StreamReader(stream);
        return Parse(reader);
    }

    public static WalkTargets Parse(TextReader reader)
    {
        var table = new WalkTargets();
        while (reader.ReadLine() is string raw)
        {
            string line = raw.TrimEnd();
            if (line.Length == 0 || line.TrimStart().StartsWith('#'))
            {
                continue;
            }
            string[] fields = line.Split('\t');
            if (fields.Length < 8)
            {
                continue;
            }
            table.Entries.Add(new WalkTarget(
                int.Parse(fields[0]),
                int.Parse(fields[1]),
                Field(fields, 2),
                Field(fields, 3),
                Number(fields, 4),
                fields[5],
                Convert.ToInt32(fields[6], 16),
                int.Parse(fields[7]),
                Field(fields, 8),
                Field(fields, 9),
                Field(fields, 10),
                Number(fields, 11)));
        }
        return table;

        static string? Field(string[] fields, int index) =>
            fields.Length > index && fields[index].Length > 0 && fields[index] != "-"
                ? fields[index]
                : null;

        static int? Number(string[] fields, int index) =>
            fields.Length > index && fields[index].Length > 0 && fields[index] != "-"
                ? int.Parse(fields[index])
                : null;
    }

    /// <summary>
    /// Busca el punto de aproximacion del objeto/area <paramref name="id"/>.
    /// Las filas especiales van primero; si ninguna cumple se usa la tabla
    /// estatica. "ax+30" en X significa "X del area seleccionada + 30" (0x1e).
    /// <paramref name="room"/> es la sala actual (`0x90CC`), que es lo que
    /// consultan los casos especiales de 74b9. <paramref name="runtime"/> aporta
    /// el raton (77F6/77F8) y el modo (7DA2) para las filas que los consultan.
    /// </summary>
    public (int X, int Y, int Face)? Find(int id, int room, GameState state,
                                         int areaX = 0,
                                         RuleRuntime runtime = default)
    {
        foreach (WalkTarget entry in Entries)
        {
            if (entry.Id != id)
            {
                continue;
            }
            if (entry.Room != -1 && entry.Room != room)
            {
                continue;
            }
            if (!StateCondition.Holds(entry.Flag, entry.Op, entry.Value, state, runtime))
            {
                continue;
            }
            if (!StateCondition.Holds(entry.Flag2, entry.Op2, entry.Value2, state, runtime))
            {
                continue;
            }

            int x = entry.X.StartsWith("ax+", StringComparison.Ordinal)
                ? areaX + int.Parse(entry.X[3..])
                : Convert.ToInt32(entry.X, entry.X.StartsWith("0x", StringComparison.Ordinal) ? 16 : 10);
            return (x, entry.Y, entry.Face);
        }
        return null;
    }
}
