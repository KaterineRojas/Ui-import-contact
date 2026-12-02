namespace AtomCrm.ContactsDemo.Models;

/// <summary>Misma forma que el documento de Mongo de ATOM CRM (colección de contactos).</summary>
public class Contact
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string EmployeeId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Name2 { get; set; } = "";
    public string Alias { get; set; } = "";
    public string Company { get; set; } = "";
    public string Department { get; set; } = "";
    public List<string> Phones { get; set; } = new();
    public string IM { get; set; } = "";
    public string IM2 { get; set; } = "";
    public List<string> Emails { get; set; } = new();
    public string Address { get; set; } = "";
    public string Apartment { get; set; } = "";
    public string Notes { get; set; } = "";
    public string ProfPath { get; set; } = "";
    public string Type { get; set; } = ContactTypes.Customer;
    public string Status { get; set; } = "ACTIVE";
    public string DISC { get; set; } = "";
    public DateTime? Birthday { get; set; }
    public string Owner { get; set; } = "";
    public string OwnDepartment { get; set; } = "";
    public bool PublicToAll { get; set; } = true;
    public bool Shared { get; set; } = true;
    public List<string> SharedUsers { get; set; } = new();
    public List<string> LstReferrals { get; set; } = new();
    public DateTime Created { get; set; } = DateTime.UtcNow;
    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
    public DateTime? LastDialog { get; set; }
    public bool Pinned { get; set; }

    public string Initials
    {
        get
        {
            var parts = Name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var ini = string.Concat(parts.Take(2).Select(p => char.ToUpperInvariant(p[0])));
            return ini.Length == 0 ? "?" : ini;
        }
    }

    public string PrimaryEmail => Emails.FirstOrDefault() ?? "";
    public string PrimaryPhone => Phones.FirstOrDefault() ?? "";
}

public static class ContactTypes
{
    public const string Customer = "Customer";
    public const string Supplier = "Supplier";

    public static readonly string[] All = { Customer, Supplier };

    /// <summary>Normaliza lo que venga en el archivo ("cliente", "proveedor"...). Lo no reconocido queda como Customer.</summary>
    public static string Normalize(string? raw)
    {
        var k = TextUtil.Key(raw);
        return k switch
        {
            "customer" or "cliente" or "client" => Customer,
            "supplier" or "proveedor" or "vendor" => Supplier,
            _ => Customer
        };
    }
}
