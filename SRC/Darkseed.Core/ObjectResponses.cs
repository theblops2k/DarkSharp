namespace Darkseed.Core;

/// <summary>
/// Respuestas por objeto de las acciones mano y mirar. Salen de las tablas de
/// la version TOS: `handDescriptionsTbl` (usecode_tos_tables.h, usada por
/// `UseCode::useCode`) y `eyeDescriptionsTbl` (objects.cpp, usada por
/// `DarkseedEngine::lookCode`). 0 = sin respuesta; 999 = respuesta generica
/// (se usa el puntero del catalogo de objetos).
/// </summary>
public sealed class ObjectResponses
{
    public const int NoText = 0;
    public const int Generic = 999;

    private readonly int[] _hand;
    private readonly int[] _look;

    private ObjectResponses(int[] hand, int[] look)
    {
        _hand = hand;
        _look = look;
    }

    public int Hand(int objNum) => Index(_hand, objNum);

    public int Look(int objNum) => Index(_look, objNum);

    private static int Index(int[] table, int objNum) =>
        objNum >= 0 && objNum < table.Length ? table[objNum] : NoText;

    public static ObjectResponses LoadDefault() => new(
        LoadColumn("Darkseed.Core.data.usecode_hand.tsv"),
        LoadColumn("Darkseed.Core.data.usecode_look.tsv"));

    private static int[] LoadColumn(string resource)
    {
        using var stream = typeof(ObjectResponses).Assembly
            .GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"falta el recurso {resource}");
        using var reader = new StreamReader(stream);
        var values = new List<(int Id, int Value)>();
        while (reader.ReadLine() is string raw)
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }
            string[] fields = line.Split('\t');
            if (fields.Length < 2)
            {
                continue;
            }
            values.Add((int.Parse(fields[0]), int.Parse(fields[1])));
        }
        int[] table = new int[values.Count];
        foreach ((int id, int value) in values)
        {
            if (id >= 0 && id < table.Length)
            {
                table[id] = value;
            }
        }
        return table;
    }
}
