using AtomCrm.ContactsDemo.Models;

namespace AtomCrm.ContactsDemo.Services;

/// <summary>Campos destino a los que se puede mapear una columna del archivo.</summary>
public enum ImportField
{
    Ignore,
    Name,
    Name2,
    Alias,
    Company,
    Department,
    Birthday,
    Disc,
    Phone,
    Email,
    IM,
    Address,
    Notes,
    Type
}

public class ColumnMapping
{
    public int Index { get; set; }
    public string Header { get; set; } = "";
    public string Sample { get; set; } = "";
    public ImportField Field { get; set; } = ImportField.Ignore;
    public bool AutoMatched { get; set; }
}

public class ColumnMapper
{
    public static string Label(ImportField f) => f switch
    {
        ImportField.Ignore => "— Do not import —",
        ImportField.Name => "Name",
        ImportField.Name2 => "Additional name",
        ImportField.Alias => "Alias",
        ImportField.Company => "Company",
        ImportField.Department => "Department",
        ImportField.Birthday => "Birthday",
        ImportField.Disc => "DISC Profile",
        ImportField.Phone => "Phone",
        ImportField.Email => "Email",
        ImportField.IM => "IM (WhatsApp/Slack)",
        ImportField.Address => "Address",
        ImportField.Notes => "Notes",
        ImportField.Type => "Contact type",
        _ => f.ToString()
    };

    /// <summary>Campos que se pueden repetir (varias columnas → lista).</summary>
    public static bool AllowsMany(ImportField f) => f is ImportField.Phone or ImportField.Email or ImportField.IM or ImportField.Ignore;

    // Claves ya normalizadas con TextUtil.Key (sin tildes, minúsculas, sin espacios)
    private static readonly Dictionary<string, ImportField> Synonyms = new()
    {
        ["name"] = ImportField.Name, ["nombre"] = ImportField.Name, ["fullname"] = ImportField.Name,
        ["nombrecompleto"] = ImportField.Name, ["contacto"] = ImportField.Name, ["contactname"] = ImportField.Name,
        ["name2"] = ImportField.Name2, ["nombre2"] = ImportField.Name2, ["othername"] = ImportField.Name2, ["englishname"] = ImportField.Name2,
        ["alias"] = ImportField.Alias, ["apodo"] = ImportField.Alias, ["nickname"] = ImportField.Alias,
        ["birthday"] = ImportField.Birthday, ["birthdate"] = ImportField.Birthday, ["cumpleanos"] = ImportField.Birthday,
        ["fechanacimiento"] = ImportField.Birthday, ["fechadenacimiento"] = ImportField.Birthday,
        ["disc"] = ImportField.Disc, ["discprofile"] = ImportField.Disc, ["perfildisc"] = ImportField.Disc,

        ["company"] = ImportField.Company, ["empresa"] = ImportField.Company, ["compania"] = ImportField.Company,
        ["organization"] = ImportField.Company, ["organizacion"] = ImportField.Company,
        ["department"] = ImportField.Department, ["departamento"] = ImportField.Department, ["area"] = ImportField.Department, ["dept"] = ImportField.Department,
        ["phone"] = ImportField.Phone, ["phones"] = ImportField.Phone, ["telefono"] = ImportField.Phone, ["telefonos"] = ImportField.Phone,
        ["tel"] = ImportField.Phone, ["celular"] = ImportField.Phone, ["mobile"] = ImportField.Phone, ["movil"] = ImportField.Phone,
        ["email"] = ImportField.Email, ["emails"] = ImportField.Email, ["mail"] = ImportField.Email, ["correo"] = ImportField.Email,
        ["correos"] = ImportField.Email, ["correoelectronico"] = ImportField.Email,
        ["im"] = ImportField.IM, ["whatsapp"] = ImportField.IM, ["slack"] = ImportField.IM, ["teams"] = ImportField.IM,
        ["address"] = ImportField.Address, ["direccion"] = ImportField.Address, ["domicilio"] = ImportField.Address,
        ["notes"] = ImportField.Notes, ["notas"] = ImportField.Notes, ["comentarios"] = ImportField.Notes, ["observaciones"] = ImportField.Notes,
        ["type"] = ImportField.Type, ["tipo"] = ImportField.Type, ["contacttype"] = ImportField.Type, ["tipocontacto"] = ImportField.Type,
    };

    public List<ColumnMapping> AutoMap(TabularData data)
    {
        var result = new List<ColumnMapping>();
        var used = new HashSet<ImportField>();

        for (int i = 0; i < data.Headers.Count; i++)
        {
            var header = data.Headers[i];
            var sample = data.Rows.Select(r => i < r.Length ? r[i] : "").FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "";
            var field = Guess(header);

            // Un campo simple solo puede venir de una columna; Phone/Email aceptan varias (Teléfono 2, Email2…)
            if (field != ImportField.Ignore && !AllowsMany(field) && used.Contains(field)) field = ImportField.Ignore;
            if (field != ImportField.Ignore) used.Add(field);

            result.Add(new ColumnMapping { Index = i, Header = header, Sample = sample, Field = field, AutoMatched = field != ImportField.Ignore });
        }
        return result;
    }

    /// <summary>
    /// Análisis automático al subir un archivo: encabezados y, para Email/Phone sin columna, el contenido de las celdas.
    /// No usa ningún modelo; para conectar IA real, reemplazar este método por una llamada a un backend.
    /// </summary>
    public List<ColumnMapping> SmartMap(TabularData data)
    {
        var mappings = AutoMap(data);
        DetectByContent(data, mappings, ImportField.Email, v => v.Contains('@') && v.Contains('.'));
        DetectByContent(data, mappings, ImportField.Phone, LooksLikePhone);
        return mappings;
    }

    private static void DetectByContent(TabularData data, List<ColumnMapping> mappings, ImportField field, Func<string, bool> matches)
    {
        if (mappings.Any(m => m.Field == field)) return;

        foreach (var m in mappings.Where(m => m.Field == ImportField.Ignore))
        {
            var values = data.Rows.Select(r => m.Index < r.Length ? r[m.Index].Trim() : "").Where(v => v.Length > 0).ToList();
            if (values.Count > 0 && values.Count(matches) * 10 >= values.Count * 7) // al menos 70 %
            {
                m.Field = field;
                m.AutoMatched = true;
            }
        }
    }

    // Exige '+', espacios o paréntesis: un número suelto puede ser un código o un ID
    private static bool LooksLikePhone(string v) =>
        v.Count(char.IsDigit) >= 7
        && v.All(c => char.IsDigit(c) || "+ -().".Contains(c))
        && (v.StartsWith('+') || v.Contains(' ') || v.Contains('('));

    public static ImportField Guess(string header)
    {
        var key = TextUtil.Key(header);
        if (key.Length == 0) return ImportField.Ignore;
        if (Synonyms.TryGetValue(key, out var f)) return f;

        // "Teléfono 2", "Email_alt", "phone1" → quitar dígitos finales
        var noDigits = key.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        if (Synonyms.TryGetValue(noDigits, out f) && AllowsMany(f)) return f;

        if (key.Contains("mail") || key.Contains("correo")) return ImportField.Email;
        if (key.Contains("phone") || key.Contains("telefono") || key.Contains("celular")) return ImportField.Phone;
        return ImportField.Ignore;
    }
}
