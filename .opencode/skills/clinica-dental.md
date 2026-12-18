---
id: clinica-dental
name: Clínica Dental - Contexto del Proyecto
description: Contexto, estructura de carpetas y convenciones del proyecto ClínicaDental (ASP.NET Core MVC, C#, Entity Framework Core). Idioma de comentarios y mensajes: español.
---

# Skill: Clínica Dental - Contexto del Proyecto

## Resumen
Proyecto de gestión para una clínica dental desarrollado con **ASP.NET Core MVC**, **C#** y **Entity Framework Core**. Permite administrar pacientes, citas, odontólogos, tratamientos, servicios, historias clínicas, odontogramas, pagos y recordatorios.

## Estructura de carpetas
```
ClinicaDental/
├── Controllers/              # Controladores MVC (PacientesController, CitasController, OdontologosController, etc.)
├── Models/
│   ├── Entities/             # Entidades de dominio (paciente.cs, cita.cs, odontologo.cs, tratamiento.cs, ...)
│   ├── ClinicaDbContext.cs   # Contexto de EF Core con DbSet de cada entidad
│   ├── ClinicTime.cs         # Clase de apoyo para horarios de clínica
│   └── *.cs                  # ViewModels y clases de soporte (ej. TratamientoCreateViewModel)
├── Views/                    # Vistas Razor organizadas por controlador
├── wwwroot/                  # Archivos estáticos (CSS, JS, imágenes)
├── Properties/               # launchSettings.json
├── appsettings.json          # Configuración (connection strings, etc.)
├── appsettings.Development.json
├── ClinicaDental.csproj
└── Program.cs                # Punto de entrada y configuración de servicios
```

## Entidades principales (Models/Entities/)
- `paciente.cs`
- `cita.cs`
- `odontologo.cs`
- `tratamiento.cs`
- `servicio.cs`
- `especialidad.cs`
- `historia_clinica.cs`
- `odontograma_registro.cs`
- `pago.cs`
- `consulta.cs`
- `recordatorio_cita.cs`
- `detalle_tratamiento.cs`
- `diagnostico.cs`
- `usuario.cs`, `rol.cs`, `empleado.cs`, `responsable.cs`
- `paciente_responsable.cs`, `odontologo_servicio.cs`
- `bloqueo_agenda.cs`, `auditoria.cs`

## Reglas y convenciones
1. **Idioma:** comentarios de código, mensajes de error y etiquetas de UI en **español**.
2. **Entidades:** archivos en `Models/Entities/` con nombre en minúscula y guion bajo (ej. `recordatorio_cita.cs`). Clase en PascalCase (`RecordatorioCita`).
3. **Controladores:** terminan en `Controller`, heredan de `Controller`, acciones con nombres verbales (`Index`, `Details`, `Create`, `Edit`, `Delete`).
4. **Acceso a datos:** usar siempre `ClinicaDbContext` y sus `DbSet<T>`. Consultas con LINQ.
5. **Migraciones EF Core:** `dotnet ef migrations add <Nombre>` y `dotnet ef database update`.
6. **No tocar:** directorios `bin/` y `obj/`.
7. **ViewModels:** colocar en `Models/` cuando un formulario necesite campos combinados de varias entidades.

## Flujo para agregar una funcionalidad
1. Definir/ajustar la entidad en `Models/Entities/`.
2. Agregar `DbSet<T>` en `ClinicaDbContext.cs` si es nuevo.
3. Crear migración y actualizar la base de datos.
4. Crear o modificar el controlador en `Controllers/`.
5. Crear las vistas Razor en `Views/<Controlador>/`.
6. Validar con `dotnet build` y `dotnet run`.

## Cómo invocar esta skill
Cárgala cuando necesites recordar la estructura del proyecto, las convenciones de nombres o cómo agregar una nueva entidad/controlador sin romper el patrón existente.