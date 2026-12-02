using System.Text;
using System.Text.RegularExpressions;
using AtomCrm.ContactsDemo.Models;

namespace AtomCrm.ContactsDemo.Services;

public class ContactImportService
{
    public const int MaxRows = 1000;
    public const long MaxFileBytes = 5 * 1024 * 1024;

    private static readonly Regex EmailRegex = new(@"^[^\s@;,]+@[^\s@;,]+\.[^\s@;,]{2,}$", RegexOptions.Compiled);
    private static readonly Regex PhoneRegex = new(@"^\+?[0-9\s\-().]{6,20}$", RegexOptions.Compiled);

    private readonly ContactStore _store;

    public ContactImportService(ContactStore store) => _store = store;

    /// <summary>Convierte cada fila en un borrador usando el mapeo elegido por el usuario.</summary>
    public List<ContactDraft> BuildDrafts(TabularData data, IReadOnlyList<ColumnMapping> mappings)
    {
        var drafts = new List<ContactDraft>();
        int headerOffset = 2; // fila 1 = encabezados, la primera fila de datos es la 2

        for (int r = 0; r < data.Rows.Count && r < MaxRows; r++)
        {
            var row = data.Rows[r];
            var d = new ContactDraft { RowNumber = r + headerOffset };

            foreach (var m in mappings)
            {
                if (m.Field == ImportField.Ignore || m.Index >= row.Length) continue;
                var v = (row[m.Index] ?? "").Trim();
                if (v.Length == 0) continue;

                switch (m.Field)
                {
                    case ImportField.Name: d.Names[0] = v; break;
                    case ImportField.Name2:
                        if (d.Names.Count < 2) d.Names.Add(v); else d.Names[1] = v;
                        break;
                    case ImportField.Alias: d.Alias = v; break;
                    case ImportField.Company: d.Company = v; break;
                    case ImportField.Department: d.Department = v; break;
                    case ImportField.Birthday: d.Birthday = ContactDraft.NormalizeDate(v); break;
                    case ImportField.Disc: d.Disc = v.ToUpperInvariant(); break;
                    case ImportField.Phone: ContactDraft.AddValues(d.Phones, v); break;
                    case ImportField.Email: ContactDraft.AddValues(d.Emails, v); break;
                    case ImportField.IM: ContactDraft.AddValues(d.Ims, v); break;

                    case ImportField.Address: d.Address = v; break;
                    case ImportField.Notes: d.Notes = v; break;
                    case ImportField.Type: d.Type = ContactTypes.Normalize(v); break;
                }
            }
            drafts.Add(d);
        }
        return drafts;
    }

    /// <summary>Errores que bloquean la aprobación (mismas reglas al crear uno por uno).</summary>
    public List<string> Validate(ContactDraft d)
    {
        var e = new List<string>();
        if (string.IsNullOrWhiteSpace(d.Name)) e.Add("Name is required");
        else if (d.Names.Any(n => n.Trim().Length > ContactDraft.MaxName)) e.Add($"Name max {ContactDraft.MaxName} characters");
        if (d.Names.Count > ContactDraft.LimitNames) e.Add($"Max {ContactDraft.LimitNames} names");

        if (HasError(d, nameof(ContactDraft.Alias))) e.Add($"Alias max {ContactDraft.MaxAlias} characters");
        if (HasError(d, nameof(ContactDraft.Company))) e.Add($"Company max {ContactDraft.MaxCompany} characters");
        if (HasError(d, nameof(ContactDraft.Department))) e.Add($"Department max {ContactDraft.MaxDepartment} characters");
        if (HasError(d, nameof(ContactDraft.Address))) e.Add($"Address max {ContactDraft.MaxAddress} characters");
        if (d.Notes.Trim().Length > ContactDraft.MaxNotes) e.Add($"Notes max {ContactDraft.MaxNotes} characters");
        if (HasError(d, nameof(ContactDraft.Birthday))) e.Add($"Birthday “{d.Birthday}” is not a valid date");
        if (HasError(d, nameof(ContactDraft.Disc))) e.Add($"DISC profile “{d.Disc}” is not valid");

        var phones = d.PhoneList;
        if (phones.Count == 0) e.Add("Phone is required");
        else if (phones.Any(p => !IsPhone(p))) e.Add("Phone format is not valid");
        if (phones.Count > ContactDraft.LimitPhones) e.Add($"Max {ContactDraft.LimitPhones} phones");

        var emails = d.EmailList;
        if (emails.Count == 0) e.Add("Email is required");
        else if (emails.Any(m => !IsEmail(m))) e.Add("Email format is not valid");
        if (emails.Count > ContactDraft.LimitEmails) e.Add($"Max {ContactDraft.LimitEmails} emails");

        var ims = d.ImList;
        if (ims.Any(i => i.Length > ContactDraft.MaxIM)) e.Add($"IM max {ContactDraft.MaxIM} characters");
        if (ims.Count > ContactDraft.LimitIms) e.Add($"Max {ContactDraft.LimitIms} IM");

        return e;
    }

    private static bool IsPhone(string p) => p.Length <= ContactDraft.MaxPhone && PhoneRegex.IsMatch(p);
    private static bool IsEmail(string m) => m.Length <= ContactDraft.MaxEmail && EmailRegex.IsMatch(m);

    public bool HasError(ContactDraft d, string field) => field switch
    {
        nameof(ContactDraft.Names) => string.IsNullOrWhiteSpace(d.Name) || d.Names.Count > ContactDraft.LimitNames
            || d.Names.Any(n => n.Trim().Length > ContactDraft.MaxName),
        nameof(ContactDraft.Phones) => d.PhoneList.Count == 0 || d.PhoneList.Count > ContactDraft.LimitPhones || d.PhoneList.Any(p => !IsPhone(p)),
        nameof(ContactDraft.Emails) => d.EmailList.Count == 0 || d.EmailList.Count > ContactDraft.LimitEmails || d.EmailList.Any(m => !IsEmail(m)),
        nameof(ContactDraft.Ims) => d.ImList.Count > ContactDraft.LimitIms || d.ImList.Any(i => i.Length > ContactDraft.MaxIM),
        nameof(ContactDraft.Alias) => d.Alias.Trim().Length > ContactDraft.MaxAlias,
        nameof(ContactDraft.Company) => d.Company.Trim().Length > ContactDraft.MaxCompany,
        nameof(ContactDraft.Department) => d.Department.Trim().Length > ContactDraft.MaxDepartment,
        nameof(ContactDraft.Address) => d.Address.Trim().Length > ContactDraft.MaxAddress,
        nameof(ContactDraft.Birthday) => d.Birthday.Length > 0 && !d.TryGetBirthday(out _),
        nameof(ContactDraft.Disc) => d.Disc.Length > 0 && !ContactDraft.DiscProfiles.Contains(d.Disc),
        _ => false
    };

    /// <summary>Advertencia (no bloquea): el email ya existe en ATOM o se repite dentro del mismo archivo.</summary>
    // El índice por email se arma una sola vez: comparar cada fila contra todas congela el navegador con cientos de filas.
    // La función devuelta refleja el estado de los borradores al momento de crearla.
    public Func<ContactDraft, string?> DuplicateChecker(IReadOnlyList<ContactDraft> all)
    {
        var inFile = new Dictionary<string, List<ContactDraft>>(StringComparer.OrdinalIgnoreCase);
        foreach (var o in all)
        {
            if (o.Status == DraftStatus.Skipped) continue;
            foreach (var email in o.EmailList)
            {
                if (!inFile.TryGetValue(email, out var list)) inFile[email] = list = new();
                list.Add(o);
            }
        }

        return d =>
        {
            foreach (var email in d.EmailList)
            {
                var existing = _store.FindByEmail(email);
                if (existing != null)
                    return $"{existing.Name} already exists in ATOM with {email} (edited {existing.LastUpdated:M/d/yyyy}).";

                var other = inFile.TryGetValue(email, out var list) ? list.Find(o => !ReferenceEquals(o, d)) : null;
                if (other != null)
                    return $"Row {other.RowNumber} in this file uses the same email ({email}).";
            }
            return null;
        };
    }

    public List<Contact> Commit(IEnumerable<ContactDraft> approved)
    {
        var contacts = approved.Select(d => d.ToContact(_store.CurrentUserId, _store.CurrentDepartment)).ToList();
        _store.AddRange(contacts);
        return contacts;
    }

    public string SkippedCsv(IEnumerable<ContactDraft> skipped)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Row,Type,Name,Name 2,Alias,Company,Department,Birthday,DISC,Phones,Emails,IM,Address,Notes,Errors");
        foreach (var d in skipped)
        {
            var cols = new[]
            {
                d.RowNumber.ToString(), d.Type, d.Name, string.Join("; ", d.Names.Skip(1)), d.Alias, d.Company, d.Department,
                d.Birthday, d.Disc, string.Join("; ", d.PhoneList), string.Join("; ", d.EmailList), string.Join("; ", d.ImList),
                d.Address, d.Notes, string.Join(" | ", Validate(d))
            };
            sb.AppendLine(string.Join(",", cols.Select(TextUtil.CsvEscape)));
        }

        return sb.ToString();
    }

    public static string TemplateCsv() =>
        "Name,Name 2,Alias,Company,Department,Birthday,DISC,Phone,Phone 2,Email,Email 2,WhatsApp,IM 2,Address,Type,Notes\r\n" +
        "Ana Prueba,,,DEMO-CHILE,GM Office,1990-05-21,D,100000000001,,ana.prueba@demo.example.com,,,,\"Oficina 000, Edificio Demo, Ciudad Ficticia\",Customer,\r\n";
}
