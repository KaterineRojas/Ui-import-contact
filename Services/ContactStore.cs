using System.Globalization;
using AtomCrm.ContactsDemo.Models;

namespace AtomCrm.ContactsDemo.Services;

/// <summary>Repositorio en memoria para la demo. En ATOM CRM: llamar a la API/Mongo.</summary>
public class ContactStore
{
    private readonly List<Contact> _contacts = new();

    public event Action? Changed;

    // Usuario "logueado" de la demo
    public string CurrentUserId { get; } = "10";
    public string CurrentDepartment { get; } = "C01000";

    public ContactStore()
    {
        Seed("Alicia Demo", "alicia.demo@demo.example.com", "+886000000001", "DEMO", ContactTypes.Customer, "2017-01-17", "2026-09-04");
        Seed("Víctor Ficticio", "victor.ficticio@acme.example.com", "+10000000003", "ACME-US", ContactTypes.Customer, "2017-01-05", "2026-11-16");
        Seed("Andrés Test", "andres.test@demo.example.com", "+886000000003", "DEMO", ContactTypes.Customer, "2016-12-25", "2026-08-11");
        var jw = Seed("Julia Ejemplo", "julia.ejemplo@acme.example.com", "+886000000002", "ACME-US", ContactTypes.Customer, "2016-12-01", "2026-07-01");
        jw.Emails.Add("julia@acme.example.com");
        jw.Pinned = true;
        Seed("Javier Simulado", "Javier.Simulado@acme.example.com", "+886000000005", "ACME-TW", ContactTypes.Supplier, "2016-11-25", "2026-09-04");
    }

    private Contact Seed(string name, string email, string phone, string company, string type, string created, string edited)
    {
        var c = new Contact
        {
            Name = name,
            Emails = new() { email },
            Phones = new() { phone },
            Company = company,
            Type = type,
            Owner = CurrentUserId,
            OwnDepartment = CurrentDepartment,
            Created = DateTime.Parse(created, CultureInfo.InvariantCulture),
            LastUpdated = DateTime.Parse(edited, CultureInfo.InvariantCulture)
        };
        _contacts.Add(c);
        return c;
    }

    public IReadOnlyList<Contact> All => _contacts;

    public IEnumerable<Contact> Search(string? term)
    {
        IEnumerable<Contact> q = _contacts;
        if (!string.IsNullOrWhiteSpace(term))
        {
            var t = term.Trim();
            q = q.Where(c => c.Name.Contains(t, StringComparison.OrdinalIgnoreCase)
                          || c.Company.Contains(t, StringComparison.OrdinalIgnoreCase)
                          || c.Emails.Any(e => e.Contains(t, StringComparison.OrdinalIgnoreCase))
                          || c.Phones.Any(p => p.Contains(t)));
        }
        return q.OrderByDescending(c => c.Created);
    }

    public Contact? FindByEmail(string email) =>
        _contacts.FirstOrDefault(c => c.Emails.Any(e => string.Equals(e.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase)));

    public void Add(Contact c)
    {
        _contacts.Add(c);
        Changed?.Invoke();
    }

    public void AddRange(IEnumerable<Contact> contacts)
    {
        _contacts.AddRange(contacts);
        Changed?.Invoke();
    }
}
