namespace Darkseed.Core;

/// <summary>
/// Interaccion de un objeto: sala, id del conector (campo `dest`), cadena de
/// textos de TOSTEXT.BIN y, opcionalmente, el conjunto de sprites que carga el
/// original (MIRROR.NSP, BEAMER.NSP, ...).
/// </summary>
public readonly record struct Interaction(
    int Room, int Id, string Name, int TextStart, int TextEnd,
    string? SpriteSet, string? Note);

/// <summary>
/// Tabla de interacciones. El formato del fichero es TSV:
///   sala \t id \t texto_ini \t texto_fin [sprite.nsp] [nota]
/// </summary>
public sealed class InteractionTable
{
    public List<Interaction> Items { get; } = [];

    public static InteractionTable LoadFromFile(string path)
    {
        var table = new InteractionTable();
        foreach (string raw in File.ReadAllLines(path))
        {
            string line = raw.TrimEnd();
            if (line.Trim().Length == 0 || line.TrimStart().StartsWith('#'))
            {
                continue;
            }
            string[] fields = line.Split('\t');
            if (fields.Length < 5)
            {
                continue;
            }
            table.Items.Add(new Interaction(
                int.Parse(fields[0]),
                int.Parse(fields[1]),
                fields[2],
                int.Parse(fields[3]),
                int.Parse(fields[4]),
                fields.Length > 5 && fields[5].Length > 0 ? fields[5] : null,
                fields.Length > 6 && fields[6].Length > 0 ? fields[6] : null));
        }
        return table;
    }

    public Interaction? Find(int room, int id)
    {
        foreach (Interaction item in Items)
        {
            if (item.Room == room && item.Id == id)
            {
                return item;
            }
        }
        return null;
    }

    /// <summary>Tabla embebida con las interacciones portadas.</summary>
    public static InteractionTable LoadDefault()
    {
        using var stream = typeof(InteractionTable).Assembly
            .GetManifestResourceStream("Darkseed.Core.data.interactions.tsv")
            ?? throw new InvalidOperationException("falta el recurso de interacciones");
        using var reader = new StreamReader(stream);
        var table = new InteractionTable();
        while (reader.ReadLine() is string raw)
        {
            string line = raw.TrimEnd();
            if (line.Trim().Length == 0 || line.TrimStart().StartsWith('#'))
            {
                continue;
            }
            string[] fields = line.Split('\t');
            if (fields.Length < 5)
            {
                continue;
            }
            table.Items.Add(new Interaction(
                int.Parse(fields[0]),
                int.Parse(fields[1]),
                fields[2],
                int.Parse(fields[3]),
                int.Parse(fields[4]),
                fields.Length > 5 && fields[5].Length > 0 ? fields[5] : null,
                fields.Length > 6 && fields[6].Length > 0 ? fields[6] : null));
        }
        return table;
    }
}
