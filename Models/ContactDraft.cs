using System.Globalization;

namespace AtomCrm.ContactsDemo.Models;

public enum DraftStatus { Pending, Approved, Skipped }

/// <summary>
/// Un contacto "borrador" editable (creación uno por uno o fila importada).
/// En las listas el primer elemento es el principal.
/// </summary>
public class ContactDraft
{
    public int RowNumber { get; set; }
    public DraftStatus Status { get; set; } = DraftStatus.Pending;

    public string Type { get; set; } = ContactTypes.Customer;
    public List<string> Names { get; } = new() { "" };
    public string Alias { get; set; } = "";
    public string Company { get; set; } = "";
    public string Department { get; set; } = "";
    public string Birthday { get; set; } = ""; // yyyy-MM-dd
    public string Disc { get; set; } = "";
    public List<string> Phones { get; } = new() { "" };
    public List<string> Emails { get; } = new() { "" };
    public List<string> Ims { get; } = new() { "" };
    public string Address { get; set; } = "";
    public string Notes { get; set; } = "";

    public static readonly int MaxName = 100, MaxAlias = 50, MaxCompany = 100, MaxDepartment = 100,
        MaxPhone = 20, MaxEmail = 254, MaxIM = 50, MaxAddress = 200, MaxNotes = 2000;

    public static readonly int LimitNames = 2, LimitPhones = 5, LimitEmails = 5, LimitIms = 2;

    public static readonly string[] DiscProfiles = { "D", "I", "S", "C" };

    public string Name => Names.Count > 0 ? Names[0] : "";

    public List<string> PhoneList => Clean(Phones);
    public List<string> EmailList => Clean(Emails);
    public List<string> ImList => Clean(Ims);

    private static List<string> Clean(IEnumerable<string> values) =>
        values.Select(v => v.Trim()).Where(v => v.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>Agrega valores de una columna importada, reemplazando el hueco vacío inicial.</summary>
    public static void AddValues(List<string> list, string cell)
    {
        var merged = Clean(list.Concat(TextUtil.SplitMulti(cell)));
        list.Clear();
        list.AddRange(merged);
        if (list.Count == 0) list.Add("");
    }

    public bool TryGetBirthday(out DateTime date) =>
        DateTime.TryParseExact(Birthday.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    /// <summary>Convierte la fecha de un archivo a yyyy-MM-dd. Si no se reconoce, la deja igual para que se corrija.</summary>
    public static string NormalizeDate(string raw)
    {
        raw = raw.Trim();
        string[] formats = { "yyyy-MM-dd", "yyyy/MM/dd", "d/M/yyyy", "d-M-yyyy" };
        if (DateTime.TryParseExact(raw, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        // Excel guarda las fechas como número de días
        if (int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var serial) && serial is > 1000 and < 80000)
            return DateTime.FromOADate(serial).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        return raw;
    }

    public string Initials
    {
        get
        {
            var parts = Name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var ini = string.Concat(parts.Take(2).Select(p => char.ToUpperInvariant(p[0])));
            return ini.Length == 0 ? "?" : ini;
        }
    }

    public Contact ToContact(string owner, string ownDepartment)
    {
        var now = DateTime.UtcNow;
        var ims = ImList;
        return new Contact
        {
            Type = Type,
            Name = Name.Trim(),
            Name2 = Names.Count > 1 ? Names[1].Trim() : "",
            Alias = Alias.Trim(),
            Company = Company.Trim(),
            Department = Department.Trim(),
            Birthday = TryGetBirthday(out var birthday) ? birthday : null,
            DISC = Disc,
            Phones = PhoneList,
            Emails = EmailList,
            IM = ims.ElementAtOrDefault(0) ?? "",
            IM2 = ims.ElementAtOrDefault(1) ?? "",
            Address = Address.Trim(),
            Notes = Notes.Trim(),
            Status = "ACTIVE",
            Owner = owner,
            OwnDepartment = ownDepartment,
            Created = now,
            LastUpdated = now
        };
    }
}
