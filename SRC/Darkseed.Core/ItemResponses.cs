namespace Darkseed.Core;

/// <summary>
/// Tablas de respuesta por objeto para los modos de inventario
/// (`glovesTextTbl`, `moneyTextTbl`, `crowBarTextTbl`... de
/// usecode_tos_tables.h). Cada tabla tiene 199 entradas: 0 = silencio,
/// 1..978 = indice de TOSTEXT, 979..998 = respuesta generica de un objeto,
/// 999 = respuesta generica de dos objetos (usecode.cpp:genericResponse).
/// </summary>
public sealed class ItemResponses
{
    private readonly Dictionary<string, int[]> _tables =
        new(StringComparer.Ordinal);

    public int Get(string table, int objNum)
    {
        if (!_tables.TryGetValue(table, out int[]? values) ||
            objNum < 0 || objNum >= values.Length)
        {
            return 0;
        }
        return values[objNum];
    }

    public bool Has(string table) => _tables.ContainsKey(table);

    public static ItemResponses LoadDefault()
    {
        const string resource = "Darkseed.Core.data.item_responses.tsv";
        using var stream = typeof(ItemResponses).Assembly
            .GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"falta el recurso {resource}");
        using var reader = new StreamReader(stream);
        var result = new ItemResponses();
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }
            string[] parts = line.Split('\t');
            if (parts.Length != 3)
            {
                continue;
            }
            string name = parts[0];
            int obj = int.Parse(parts[1]);
            int value = int.Parse(parts[2]);
            if (!result._tables.TryGetValue(name, out int[]? values))
            {
                values = new int[199];
                result._tables[name] = values;
            }
            if (obj >= 0 && obj < values.Length)
            {
                values[obj] = value;
            }
        }
        return result;
    }
}
