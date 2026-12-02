using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace AtomCrm.ContactsDemo.Services;

public class TabularData
{
    public string FileName { get; set; } = "";
    public string SheetName { get; set; } = "";
    public List<string> Headers { get; set; } = new();
    public List<string[]> Rows { get; set; } = new();
}

/// <summary>
/// Lee CSV/TXT/TSV y XLSX sin dependencias externas (funciona en Blazor WebAssembly y en MAUI).
/// XLSX = zip con XML: se lee la primera hoja del libro y los textos compartidos.
/// .xls (Excel 97-2003, binario) no está soportado: pedir "Guardar como .xlsx o .csv".
/// </summary>
public class TabularFileReader
{
    public static readonly string[] SupportedExtensions = { ".csv", ".txt", ".tsv", ".xlsx" };

    public TabularData Read(Stream stream, string fileName, bool firstRowIsHeader = true)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        var sheetName = "";
        List<string[]> raw;
        switch (ext)
        {
            case ".xlsx":
                raw = ReadXlsx(stream, out sheetName);
                break;
            case ".csv":
            case ".txt":
            case ".tsv":
                raw = ReadCsv(stream);
                break;
            case ".xls":
                throw new NotSupportedException("Los archivos .xls (Excel 97-2003) no están soportados. Guárdalo como .xlsx o .csv.");
            default:
                throw new NotSupportedException($"Formato '{ext}' no soportado. Usa .csv o .xlsx.");
        }

        var data = new TabularData { FileName = fileName, SheetName = sheetName };

        // quitar filas totalmente vacías
        raw = raw.Where(r => r.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
        if (raw.Count == 0) return data;

        var width = raw.Max(r => r.Length);
        raw = raw.Select(r => r.Length == width ? r : r.Concat(Enumerable.Repeat("", width - r.Length)).ToArray()).ToList();

        if (firstRowIsHeader)
        {
            data.Headers = raw[0].Select((h, i) => string.IsNullOrWhiteSpace(h) ? $"Column {ColumnName(i)}" : h.Trim()).ToList();
            data.Rows = raw.Skip(1).ToList();
        }
        else
        {
            data.Headers = Enumerable.Range(0, width).Select(i => $"Column {ColumnName(i)}").ToList();
            data.Rows = raw;
        }
        return data;
    }

    // ---------------- CSV ----------------

    public static List<string[]> ReadCsv(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var text = reader.ReadToEnd();
        var delimiter = DetectDelimiter(text);

        var rows = new List<string[]>();
        var row = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else field.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == delimiter) { row.Add(field.ToString()); field.Clear(); }
            else if (c == '\r') { /* ignorar, \n cierra la fila */ }
            else if (c == '\n')
            {
                row.Add(field.ToString()); field.Clear();
                rows.Add(row.ToArray()); row = new List<string>();
            }
            else field.Append(c);
        }
        if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); rows.Add(row.ToArray()); }
        return rows;
    }

    /// <summary>Excel en español exporta con ';'. Se elige el separador más frecuente fuera de comillas en la primera línea.</summary>
    public static char DetectDelimiter(string text)
    {
        var candidates = new[] { ',', ';', '\t', '|' };
        var counts = candidates.ToDictionary(c => c, _ => 0);
        bool inQuotes = false;
        foreach (var c in text)
        {
            if (c == '"') inQuotes = !inQuotes;
            else if (!inQuotes && c == '\n') break;
            else if (!inQuotes && counts.ContainsKey(c)) counts[c]++;
        }
        var best = counts.OrderByDescending(kv => kv.Value).First();
        return best.Value == 0 ? ',' : best.Key;
    }

    // ---------------- XLSX ----------------

    private static readonly XmlReaderSettings XmlSettings = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreWhitespace = false };

    public static List<string[]> ReadXlsx(Stream stream, out string sheetName)
    {
        // ZipArchive necesita un stream con Seek
        Stream seekable = stream;
        if (!stream.CanSeek)
        {
            var ms = new MemoryStream();
            stream.CopyTo(ms);
            ms.Position = 0;
            seekable = ms;
        }

        using var zip = new ZipArchive(seekable, ZipArchiveMode.Read, leaveOpen: true);
        var shared = ReadSharedStrings(zip);
        var (sheetPath, name) = FirstSheet(zip);
        sheetName = name;

        var entry = zip.GetEntry(sheetPath) ?? throw new InvalidDataException("El archivo .xlsx no tiene hojas.");
        var rows = new SortedDictionary<int, Dictionary<int, string>>();
        int maxCol = -1;

        using (var s = entry.Open())
        using (var xr = XmlReader.Create(s, XmlSettings))
        {
            int autoRow = 0;
            int currentRow = 0;
            int autoCol = 0;
            while (xr.Read())
            {
                if (xr.NodeType != XmlNodeType.Element) continue;
                if (xr.LocalName == "row")
                {
                    var r = xr.GetAttribute("r");
                    currentRow = r != null && int.TryParse(r, out var rn) ? rn : autoRow + 1;
                    autoRow = currentRow;
                    autoCol = 0;
                }
                else if (xr.LocalName == "c")
                {
                    var refAttr = xr.GetAttribute("r");
                    var type = xr.GetAttribute("t");
                    int col = refAttr != null ? ColumnIndex(refAttr) : autoCol;
                    autoCol = col + 1;

                    string value = "";
                    if (!xr.IsEmptyElement)
                    {
                        var depth = xr.Depth;
                        var sb = new StringBuilder();
                        string? v = null;
                        while (xr.Read() && xr.Depth > depth)
                        {
                            if (xr.NodeType != XmlNodeType.Element) continue;
                            if (xr.LocalName == "v") v = xr.ReadElementContentAsString();
                            else if (xr.LocalName == "t") sb.Append(xr.ReadElementContentAsString()); // inlineStr
                            if (xr.Depth <= depth) break;
                        }
                        value = type switch
                        {
                            "s" => v != null && int.TryParse(v, out var idx) && idx >= 0 && idx < shared.Count ? shared[idx] : "",
                            "inlineStr" => sb.ToString(),
                            "b" => v == "1" ? "TRUE" : "FALSE",
                            "str" or "e" => v ?? "",
                            _ => FormatNumber(v)
                        };
                    }

                    if (!rows.TryGetValue(currentRow, out var cells)) rows[currentRow] = cells = new();
                    cells[col] = value;
                    if (col > maxCol) maxCol = col;
                }
            }
        }

        var result = new List<string[]>();
        foreach (var (_, cells) in rows)
        {
            var arr = new string[maxCol + 1];
            for (int i = 0; i <= maxCol; i++) arr[i] = cells.TryGetValue(i, out var v) ? v : "";
            result.Add(arr);
        }
        return result;
    }

    /// <summary>Teléfonos guardados como número (187611991651, 1.87611991651E+11) → texto sin notación científica.</summary>
    private static string FormatNumber(string? v)
    {
        if (string.IsNullOrEmpty(v)) return "";
        if ((v.Contains('E') || v.Contains('e')) &&
            decimal.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
            return d.ToString("0.############", CultureInfo.InvariantCulture);
        return v;
    }

    private static List<string> ReadSharedStrings(ZipArchive zip)
    {
        var list = new List<string>();
        var entry = zip.GetEntry("xl/sharedStrings.xml");
        if (entry == null) return list;

        using var s = entry.Open();
        using var xr = XmlReader.Create(s, XmlSettings);
        StringBuilder? current = null;
        int phoneticDepth = -1;
        while (xr.Read())
        {
            if (xr.NodeType == XmlNodeType.Element)
            {
                if (xr.LocalName == "si") { current = new StringBuilder(); if (xr.IsEmptyElement) { list.Add(""); current = null; } }
                else if (xr.LocalName == "rPh" && !xr.IsEmptyElement) phoneticDepth = xr.Depth; // guías fonéticas (japonés): ignorar
                else if (xr.LocalName == "t" && current != null && phoneticDepth < 0) current.Append(xr.ReadElementContentAsString());
            }
            else if (xr.NodeType == XmlNodeType.EndElement)
            {
                if (xr.LocalName == "rPh" && xr.Depth == phoneticDepth) phoneticDepth = -1;
                else if (xr.LocalName == "si" && current != null) { list.Add(current.ToString()); current = null; }
            }
        }
        return list;
    }

    private static (string path, string name) FirstSheet(ZipArchive zip)
    {
        string? rid = null, name = null;
        var wb = zip.GetEntry("xl/workbook.xml");
        if (wb != null)
        {
            using var s = wb.Open();
            using var xr = XmlReader.Create(s, XmlSettings);
            while (xr.Read())
            {
                if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "sheet")
                {
                    name = xr.GetAttribute("name");
                    rid = xr.GetAttribute("id", "http://schemas.openxmlformats.org/officeDocument/2006/relationships");
                    break;
                }
            }
        }

        if (rid != null)
        {
            var rels = zip.GetEntry("xl/_rels/workbook.xml.rels");
            if (rels != null)
            {
                using var s = rels.Open();
                using var xr = XmlReader.Create(s, XmlSettings);
                while (xr.Read())
                {
                    if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "Relationship" && xr.GetAttribute("Id") == rid)
                    {
                        var target = (xr.GetAttribute("Target") ?? "").Replace('\\', '/');
                        var path = target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target;
                        if (zip.GetEntry(path) != null) return (path, name ?? "Sheet1");
                    }
                }
            }
        }

        var fallback = zip.Entries
            .Where(e => e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase) && e.FullName.EndsWith(".xml"))
            .OrderBy(e => e.FullName.Length).ThenBy(e => e.FullName)
            .FirstOrDefault()
            ?? throw new InvalidDataException("El archivo .xlsx no tiene hojas.");
        return (fallback.FullName, name ?? "Sheet1");
    }

    /// <summary>"B12" → 1 ; "AA3" → 26</summary>
    public static int ColumnIndex(string cellRef)
    {
        int col = 0;
        foreach (var ch in cellRef)
        {
            if (ch >= 'A' && ch <= 'Z') col = col * 26 + (ch - 'A' + 1);
            else if (ch >= 'a' && ch <= 'z') col = col * 26 + (ch - 'a' + 1);
            else break;
        }
        return Math.Max(0, col - 1);
    }

    public static string ColumnName(int index)
    {
        var sb = new StringBuilder();
        index++;
        while (index > 0) { int m = (index - 1) % 26; sb.Insert(0, (char)('A' + m)); index = (index - 1) / 26; }
        return sb.ToString();
    }
}
