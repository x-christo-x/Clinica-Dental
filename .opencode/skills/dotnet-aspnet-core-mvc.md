---
id: dotnet-aspnet-core-mvc
name: ASP.NET Core MVC + C# + EF Core
description: Convenciones y patrones de desarrollo para el stack .NET del proyecto ClínicaDental.
---

# Skill: ASP.NET Core MVC + C# + EF Core

## Controladores (Controllers/)
- Heredan de `Microsoft.AspNetCore.Mvc.Controller`.
- Acciones devuelven `IActionResult` o `Task<IActionResult>`.
- Nombres de acciones verbales: `Index`, `Details`, `Create`, `Edit`, `Delete`.
- Usar atributos HTTP explícitos: `[HttpGet]`, `[HttpPost]`.
- Proteger acciones de escritura con `[ValidateAntiForgeryToken]`.
- Ejemplo de patrón para crear:

```csharp
[HttpPost]
[ValidateAntiForgeryToken]
public IActionResult Create(Paciente paciente)
{
    if (!ModelState.IsValid)
        return View(paciente);

    _context.Pacientes.Add(paciente);
    _context.SaveChanges();
    return RedirectToAction(nameof(Index));
}
```

## Vistas (Views/)
- Extensión `.cshtml` (Razor).
- Usar layout compartido (`Views/Shared/_Layout.cshtml`).
- Modelo fuertemente tipado al inicio: `@model ClinicaDental.Models.Entities.Paciente`.
- Tag helpers de ASP.NET Core: `asp-action`, `asp-controller`, `asp-for`, `asp-validation-for`.
- Partials para formularios repetibles (ej. campos de paciente).

## ViewModels (Models/)
- Cuando un formulario combina datos de varias entidades, crear un ViewModel en `Models/`.
- Ejemplo existente: `TratamientoCreateViewModel.cs`.
- Mantener nombres descriptivos: `<Entidad><Acción>ViewModel`.

## Entity Framework Core (ClinicaDbContext.cs)
- Cada entidad expuesta como `public DbSet<Entidad> Entidades { get; set; }`.
- Configurar relaciones y restricciones en `OnModelCreating` si es necesario.
- Lecturas de solo consulta: usar `AsNoTracking()` para mejorar rendimiento.
- Evitar cargar innecesariamente colecciones grandes; usar `.Include()` solo cuando se necesiten datos relacionados.
- Migraciones:
  - `dotnet ef migrations add NombreMigracion`
  - `dotnet ef database update`

## Inyección de dependencias y configuración
- Servicios registrados en `Program.cs` (o `Startup.cs` si existe).
- Connection strings y ajustes en `appsettings.json` / `appsettings.Development.json`.
- Inyectar `ClinicaDbContext` por constructor en los controladores.

## Validaciones y manejo de errores
- Data Annotations en entidades y ViewModels (`[Required]`, `[StringLength]`, `[EmailAddress]`, `[Range]`, etc.).
- Verificar `ModelState.IsValid` antes de persistir.
- Envolver operaciones de base de datos en `try/caste` y registrar errores con logging.
- Usar `ErrorViewModel` para páginas de error existentes.

## Seguridad básica
- Nunca pasar identificadores sensibles de pacientes en URL de forma expuesta sin validación.
- Usar `[Authorize]` cuando se implemente autenticación/autorización.
- Sanitizar entradas de usuario; confiar en la vinculación de modelos de ASP.NET Core pero validar siempre.
- No escribir datos de salud (diagnósticos, tratamientos) en logs de consola o archivos sin máscara.

## Cómo invocar esta skill
Úsala cuando necesites escribir un controlador, una vista Razor, un ViewModel, configurar EF Core, agregar una migración o revisar que el código siga los patrones .NET del proyecto.