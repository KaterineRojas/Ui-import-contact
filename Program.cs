using AtomCrm.ContactsDemo;
using AtomCrm.ContactsDemo.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Demo: todo vive en memoria. En ATOM CRM reemplazar ContactStore por el servicio real (API/Mongo).
builder.Services.AddSingleton<ContactStore>();
builder.Services.AddSingleton<TabularFileReader>();
builder.Services.AddSingleton<ColumnMapper>();
builder.Services.AddSingleton<ContactImportService>();

await builder.Build().RunAsync();
