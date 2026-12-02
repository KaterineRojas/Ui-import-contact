# ATOM CRM · Contacts + Importar CSV/XLSX (demo Blazor WebAssembly)

Réplica del módulo **Contacts** y del modal **Register New Contact** de ATOM CRM, con la nueva función
**Import**: subir un `.csv` o `.xlsx`, detectar columnas automáticamente (ajustables), **revisar contacto por contacto** (editar → aprobar / omitir)
y crear N contactos de una vez.

Todo es Razor + C#, así que los componentes se pueden copiar a la app MAUI Blazor.
Los datos viven en memoria (`ContactStore`); al recargar la página vuelven los 5 contactos de ejemplo.

## Probar en local

Requisitos: .NET 8 SDK.

```bash
dotnet run
# abre la URL que imprime (p. ej. http://localhost:5000)
```

Para probar la importación usa los archivos de `wwwroot/samples/` (también se descargan desde el modal):
`contactos_demo.xlsx` y `contactos_demo.csv` (separado por `;`, como exporta Excel en español). Ambos traen errores y
duplicados a propósito: Lucía sin teléfono, Bruno con un email inválido, una fila sin nombre, Víctor Ficticio ya existe en
ATOM, y Marco y Diego comparten email.

## Desplegar en Netlify

**Opción A: arrastrar y soltar (lo más rápido)**

```bash
dotnet publish -c Release -o out
```

Arrastra la carpeta `out/wwwroot` a https://app.netlify.com/drop. El archivo `_redirects` (ruteo SPA) ya va incluido.

**Opción B: desde Git (build automático)**

1. Sube esta carpeta a un repo de GitHub.
2. En Netlify: *Add new site → Import an existing project →* elige el repo.
3. Netlify lee `netlify.toml`: instala .NET 8 con el script oficial, ejecuta `dotnet publish` y publica `out/wwwroot`.
   No hay que configurar nada más.

## Estructura

| Archivo | Qué hace |
|---|---|
| `Pages/Contacts.razor` | Lista + detalle (réplica). Botón **Import** junto a *New Contact*. |
| `Components/NewContactModal.razor` | Modal *Register New Contact* (crea de verdad; mismas validaciones que la importación). Enlace “¿Muchos contactos? Importar…”. |
| `Components/Import/ImportContactsModal.razor` | Asistente: 1 subir → 2 revisar (panel *Columns* para ajustar el mapeo) → 3 resumen / crear. |
| `Components/Import/ImportReview.razor` | Revisión uno por uno: cola con estados, formulario editable, *Approve & next*, *Skip*, *Approve all valid*, filtro. |
| `Components/DraftField.razor` | Input con etiqueta, contador y estado de error (reutilizable). |
| `Services/TabularFileReader.cs` | Lee CSV (detecta `,` `;` tab) y XLSX **sin librerías** (zip + XML). `.xls` antiguo no soportado. |
| `Services/ColumnMapper.cs` | Mapeo automático de encabezados ES/EN (Nombre, Teléfono 2, Correo…). |
| `Services/ContactImportService.cs` | Filas → borradores, validaciones, duplicados (BD y dentro del archivo), CSV de omitidos, commit. |
| `Models/Contact.cs` | Misma forma que el documento de Mongo (`Phones`/`Emails` como listas, `Owner`, `OwnDepartment`, etc.). |

## Llevarlo a ATOM CRM (MAUI Blazor)

- Copia `Components/Import/*`, `Components/DraftField.razor`, `Services/TabularFileReader.cs`, `Services/ColumnMapper.cs`,
  `Services/ContactImportService.cs` y `Models/ContactDraft.cs` / `TextUtil.cs`.
- Cambia `ContactStore` por tu servicio real:
  - `FindByEmail` → consulta a Mongo (`Emails` contiene el email, sin distinguir mayúsculas).
  - `AddRange` → `InsertMany` o un endpoint `POST /contacts/bulk`. Lo ideal es que el servidor revalide y asigne
    `Owner`, `OwnDepartment`, `Created` y `LastUpdated`.
- `atomDownload` (en `index.html`) descarga el CSV de omitidos. En MAUI puedes reemplazarlo por `FileSaver` o compartir el archivo.
- Tailwind se carga por CDN solo para la demo. En ATOM usa tu build de Tailwind; las clases son las estándar.
