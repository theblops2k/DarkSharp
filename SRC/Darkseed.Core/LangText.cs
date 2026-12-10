namespace Darkseed.Core;

/// <summary>
/// Textos i18n del motor (`I18nText` de langtext.h, columna inglesa). Son los
/// mensajes que el original no saca de TOSTEXT: respuestas genericas de
/// usecode, descripciones de lookCode escritas en el codigo, menus, etc.
/// </summary>
public sealed class LangText
{
    private readonly Dictionary<string, string> _texts;

    private LangText(Dictionary<string, string> texts) => _texts = texts;

    public string Get(string key) =>
        _texts.TryGetValue(key, out string? value) ? value : "";

    /// <summary>
    /// Sustituye los "%s" de un texto por los argumentos, igual que
    /// formatInjectStrings. Se sustituye de izquierda a derecha.
    /// </summary>
    public string Format(string key, params string[] args)
    {
        string text = Get(key);
        foreach (string arg in args)
        {
            int index = text.IndexOf("%s", StringComparison.Ordinal);
            if (index < 0)
            {
                break;
            }
            text = string.Concat(text.AsSpan(0, index), arg, text.AsSpan(index + 2));
        }
        return text;
    }

    public static LangText LoadDefault()
    {
        const string resource = "Darkseed.Core.data.langtext_en.tsv";
        using var stream = typeof(LangText).Assembly
            .GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"falta el recurso {resource}");
        using var reader = new StreamReader(stream);
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            int tab = line.IndexOf('\t');
            if (tab <= 0)
            {
                continue;
            }
            texts[line[..tab]] = line[(tab + 1)..];
        }
        return new LangText(texts);
    }
}
