using System.Text;

namespace AtomCrm.ContactsDemo.Models;

public static class TextUtil
{
    /// <summary>Clave para comparar encabezados: minúsculas, sin tildes, solo letras y números.</summary>
    public static string Key(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s.Trim().ToLowerInvariant())
        {
            var c = ch switch
            {
                'á' or 'à' or 'ä' or 'â' => 'a',
                'é' or 'è' or 'ë' or 'ê' => 'e',
                'í' or 'ì' or 'ï' or 'î' => 'i',
                'ó' or 'ò' or 'ö' or 'ô' => 'o',
                'ú' or 'ù' or 'ü' or 'û' => 'u',
                'ñ' => 'n',
                _ => ch
            };
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>"a; b , c" → ["a","b","c"] (acepta ; , | y saltos de línea).</summary>
    public static List<string> SplitMulti(string? s) =>
        string.IsNullOrWhiteSpace(s)
            ? new List<string>()
            : s.Split(new[] { ';', ',', '|', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
               .Where(x => x.Length > 0)
               .Distinct(StringComparer.OrdinalIgnoreCase)
               .ToList();

    public static string AppendMulti(string current, string value)
    {
        value = value.Trim();
        if (value.Length == 0) return current;
        return string.IsNullOrWhiteSpace(current) ? value : current + "; " + value;
    }

    public static string CsvEscape(string? s)
    {
        s ??= "";
        return s.IndexOfAny(new[] { ',', '"', '\n', '\r', ';' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }
}
