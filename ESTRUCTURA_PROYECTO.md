# Más Sonrisa — guía de estructura y funcionamiento

Este documento describe cómo está organizada la aplicación de la clínica dental y dónde debe realizarse cada tipo de cambio. La aplicación es ASP.NET Core MVC y usa Supabase como proveedor de PostgreSQL, autenticación y almacenamiento de archivos.

## 1. Vista general

```text
ClinicaDental/                         raíz del repositorio
├── ClinicaDental.slnx                 solución
├── Dockerfile                         imagen de producción para Render
├── entrypoint.sh                      arranque y puerto de Render
├── docker-compose.yml                 ejecución local opcional
├── .dockerignore / .gitignore
└── ClinicaDental/                     proyecto ASP.NET Core
    ├── Program.cs                     configuración de la aplicación
    ├── appsettings*.json              configuración no secreta y plantillas de variables
    ├── Controllers/                   rutas HTTP y reglas de cada módulo
    ├── Models/                        entidades, DbContext y ViewModels
    ├── Services/                      integraciones y reglas reutilizables
    ├── Views/                         páginas Razor (.cshtml)
    ├── wwwroot/                       CSS, JavaScript, imágenes y librerías estáticas
    └── Database/                      scripts que se ejecutan manualmente en Supabase
```

Las carpetas `bin/` y `obj/` son resultados de compilación. No contienen código que deba editarse ni deben subirse al repositorio.

## 2. Flujo técnico de una petición

```text
Navegador
   │  GET/POST
   ▼
Controller ── valida usuario, rol y datos
   │
   ├── ViewModel ── recibe los datos de un formulario
   ├── ClinicaDbContext ── consulta o guarda tablas de Supabase/PostgreSQL
   └── Service ── autenticación, Storage, archivos, disponibilidad o avisos
   │
   ▼
View Razor + CSS/JS ── respuesta HTML y comportamiento visual
```

Los formularios se envían a una acción del controlador mediante `asp-action`. El controlador es el lugar donde se valida autorización y coherencia de negocio; la vista no debe ser la única barrera de seguridad.

## 3. `Program.cs`: punto de entrada y configuración global

`Program.cs` crea la aplicación y registra las dependencias:

- MVC con vistas (`AddControllersWithViews`).
- `ClinicaDbContext` con Npgsql para conectarse a PostgreSQL de Supabase.
- Autenticación mediante cookie de sesión de ASP.NET Core.
- Autorización global: las rutas requieren usuario autenticado y un rol válido.
- `HttpClient` para Supabase Auth y Supabase Storage.
- Compresión de respuestas y caché de archivos estáticos.
- Protección antifalsificación para formularios POST.
- Limitador de solicitudes para reducir abuso en autenticación.
- Servicio en segundo plano para procesar avisos de citas.

### Base de datos

La aplicación usa EF Core como **mapeador de consultas y cambios**, no como administrador del esquema en producción. `Program.cs` no ejecuta `Database.Migrate()` al iniciar. El esquema, tablas, índices y políticas se administran manualmente en Supabase mediante los scripts de `ClinicaDental/Database/`.

EF Core sí utiliza `ClinicaDbContext` para generar SQL `SELECT`, `INSERT`, `UPDATE` y `DELETE`, y para materializar resultados en objetos C#.

### Variables de entorno

Los valores reales deben configurarse en Render, nunca escribirse en el repositorio:

- `SUPABASE_URL`
- `SUPABASE_ANON_KEY`
- `SUPABASE_SERVICE_ROLE_KEY`
- `ConnectionStrings__ClinicaDbConnection`
- Variables opcionales de Gmail y WhatsApp para avisos

`appsettings.json` contiene marcadores `${...}`. En producción, las variables de Render sustituyen esos valores a través de la configuración de .NET.

## 4. `Models/`: datos y contratos

### `Models/ClinicaDbContext.cs`

Es el catálogo de tablas que la aplicación puede consultar. Cada `DbSet` representa una tabla del esquema público de Supabase:

| Grupo | Tablas principales | Uso |
|---|---|---|
| Identidad | `rol`, `usuario` | Rol local, nombre de usuario, correo, `auth_id` y estado |
| Personal | `empleado`, `odontologo`, `especialidad` | Profesionales, cargos y especialidades |
| Agenda | `cita`, `horario`, `bloqueo_agenda`, `odontologo_servicio` | Citas, jornadas, bloqueos y servicios habilitados |
| Pacientes | `paciente`, `responsable`, `paciente_responsable` | Paciente titular, menores y tutores |
| Atención clínica | `historia_clinica`, `consulta`, `diagnostico` | Evaluación y diagnóstico |
| Odontograma | `odontograma_registro` | Estado de cada pieza dental |
| Tratamientos | `tratamiento`, `detalle_tratamiento` | Plan, líneas, importes y estado de cobro |
| Pagos | `pago` | Abonos, método, comprobante y observaciones |
| Archivos | `archivo_paciente` | Metadatos de radiografías y documentos |
| Avisos | `recordatorio_cita` | Cola de confirmaciones, cancelaciones y recordatorios |
| Portal público | `portal_contenido` | Profesionales y servicios que se muestran en la portada |
| Auditoría | `auditoria` | Registro de acciones administrativas |

Además de mapear nombres y relaciones, el `DbContext` documenta restricciones e índices. Esas configuraciones no reemplazan los scripts ejecutados en Supabase.

### `Models/Entities/`

Contiene las clases que representan directamente las tablas. Si se cambia el nombre o el tipo de una propiedad, deben revisarse simultáneamente:

1. La columna real en Supabase.
2. El archivo de entidad.
3. El mapeo de `ClinicaDbContext`.
4. Los controladores y vistas que usan esa propiedad.

### ViewModels

Los ViewModels no son tablas. Son modelos específicos para una pantalla o flujo:

- `AccountViewModels.cs`: login, registro, OTP, recuperación de contraseña, portal y solicitud de cita.
- `PortalContentViewModels.cs`: administración del contenido público.
- `TratamientoCreateViewModel.cs`: formulario de creación de tratamientos.
- `ClinicTime.cs`: conversión entre UTC de la base de datos y hora local de Bolivia.
- `ErrorViewModel.cs`: datos mínimos de la página de error.

Usar un ViewModel evita enviar a la vista campos que no necesita y evita enlazar directamente propiedades sensibles de una entidad.

## 5. `Controllers/`: módulos y responsabilidades

### Cuenta y seguridad

**`AccountController`** gestiona:

- Inicio y cierre de sesión.
- Registro de pacientes.
- Verificación de correo mediante OTP.
- Reenvío del código.
- Solicitud y cambio de contraseña.
- Acceso denegado.

El registro crea o relaciona el usuario local y el paciente después de la respuesta de Supabase Auth. Los roles nuevos de registro son de paciente; el administrador cambia roles desde el módulo de usuarios.

### Portal del paciente

**`PacientePortalController`** está limitado al rol `Paciente` y gestiona:

- Citas propias y de menores vinculados.
- Tutores y responsables.
- Solicitud de citas.
- Preferencias de teléfono y WhatsApp.
- Carga, consulta y eliminación de archivos clínicos.
- Visualización del odontograma.

El portal solo muestra el odontograma; la edición corresponde al personal odontológico.

### Agenda

**`CitasController`** gestiona:

- Calendario y listado de citas.
- Creación, edición y eliminación por recepción/administración.
- Cambio de estado: pendiente, confirmada, en espera, en atención, finalizada, cancelada o no asistió.
- Detalles de una cita.
- Endpoint `HorariosDisponibles` para consultar horarios válidos.

`HorariosDisponibles` combina la jornada del odontólogo, el servicio habilitado, la duración personalizada, bloqueos y citas ocupadas. La validación se repite al guardar la cita para protegerse contra dos usuarios que seleccionen el mismo horario a la vez.

### Atención clínica

**`ConsultasController`** está limitado a `Odontologo` y `Administrador`:

- Lista las consultas del odontólogo autenticado.
- Crea una consulta desde una cita atendida.
- Agrega diagnósticos.
- Registra piezas y estados del odontograma.

**`TratamientosController`** está limitado a `Odontologo` y `Administrador`:

- Lista tratamientos relacionados con consultas permitidas.
- Crea el plan de tratamiento.
- Agrega o elimina detalles por servicio y pieza FDI.
- Recalcula subtotal, descuento y total.

El odontólogo trabaja sobre sus pacientes, citas, consultas y tratamientos; el administrador tiene alcance global.

### Pacientes y responsables

**`PacientesController`** permite consultar pacientes a secretaría, odontología y administración. Crear, editar y eliminar pacientes está reservado para secretaría y administración. También gestiona responsables, tutores y archivos clínicos desde la ficha interna.

### Personal y catálogos

- **`OdontologosController`**: alta, edición, baja, perfil profesional, horarios y servicios habilitados.
- **`ServiciosController`**: catálogo de servicios, duración, precio y estado.
- **`EspecialidadesController`**: catálogo de especialidades.
- **`AdminController`**: listado de usuarios, cambio de rol y eliminación de cuentas.
- **`PortalController`**: contenido que aparece en la portada: especialistas, servicios, texto, orden e imágenes.

Estos módulos son de administración. El portal sube imágenes al bucket público de Supabase y guarda la URL en `portal_contenido`.

### Cobros y avisos

**`PagosController`** está limitado a secretaría y administración:

- Lista tratamientos y saldos.
- Registra abonos.
- Actualiza automáticamente el estado del tratamiento según total pagado.
- Elimina pagos cuando corresponde.
- Genera el comprobante PDF.

Los pagos se realizan contra el tratamiento/consulta, no contra la reserva de la cita. La cita sirve para organizar la atención; el tratamiento contiene el importe cobrable.

**`RecordatoriosController`** muestra la cola de avisos y permite reintentos administrativos.

## 6. Servicios reutilizables

### `SupabaseAuthService`

Cliente HTTP para Supabase Auth: registro, login, OTP, recuperación, actualización de contraseña y eliminación de usuarios mediante la clave de servicio. Nunca debe exponerse la `SUPABASE_SERVICE_ROLE_KEY` al navegador.

### `SupabaseStorageService`

Sube, elimina y genera URL firmadas para archivos en Supabase Storage. Valida bucket, tamaño, extensión y tipo de operación.

### `PatientFilesService`

Coordina el flujo completo de un archivo clínico:

1. Valida tamaño, extensión y firma binaria.
2. Sube el archivo al bucket.
3. Guarda sus metadatos en `archivo_paciente`.
4. Si falla la base de datos, intenta eliminar el archivo que quedó en Storage.
5. Genera enlaces firmados temporales para abrir documentos privados.

### `AppointmentEligibility`

Centraliza reglas de elegibilidad:

- Menores de 18 años deben ser atendidos por Odontopediatría.
- Odontopediatría no debe recibir adultos.
- El profesional debe estar activo.
- El servicio debe estar activo y habilitado para el odontólogo.
- El horario debe estar dentro de la jornada configurada.

### `AppointmentNotifications`

Encola avisos de confirmación, cancelación y recordatorio del día. El trabajador en segundo plano revisa la cola periódicamente y envía por Gmail API/SMTP disponible o WhatsApp Business Cloud si están configurados.

### `DatabaseWriteFeedback`

Ayuda a traducir errores comunes de escritura de PostgreSQL a mensajes comprensibles para la interfaz.

## 7. `Views/`: interfaz Razor

Cada carpeta corresponde normalmente a un controlador:

- `Views/Account`: login, registro, OTP y recuperación.
- `Views/PacientePortal`: portal del paciente y solicitud de cita.
- `Views/Citas`: calendario, crear, editar, detalles y eliminar.
- `Views/Consultas`: consultas, diagnóstico y odontograma.
- `Views/Tratamientos`: planes, detalles y cobros asociados.
- `Views/Pagos`: listado, registro de pago y comprobante.
- `Views/Pacientes`: ficha, responsables y archivos.
- `Views/Odontologos`, `Views/Servicios`, `Views/Especialidades`: catálogos administrativos.
- `Views/Portal`: administración de contenido de la portada.
- `Views/Admin`: usuarios y roles.
- `Views/Shared`: layout global, errores y validaciones.

`Views/Shared/_Layout.cshtml` contiene navbar, identidad visual, mensajes globales, footer, Bootstrap y los scripts comunes. Si se cambia una ruta, un `asp-action` o un nombre de campo, se puede romper el enlace entre formulario y controlador; por eso esos nombres deben conservarse.

## 8. `wwwroot/`: archivos del navegador

- `css/site.css`: paleta, tarjetas, tablas, formularios, responsive y estados hover.
- `js/site.js`: comportamiento global.
- `js/appointment-slots.js`: horarios dinámicos para formularios internos de citas.
- `js/portal-appointment-slots.js`: horarios dinámicos del portal del paciente.
- `js/portal-files.js`: arrastrar y soltar archivos del portal.
- `images/`: logo local y recursos visuales.
- `lib/`: librerías estáticas incluidas por el proyecto.

El JavaScript mejora la experiencia, pero no reemplaza las validaciones de los controladores. Un usuario puede enviar una petición manual, por lo que el servidor siempre debe comprobar permisos, fechas, conflictos y relaciones.

## 9. Flujo real de la clínica

1. **Registro:** el paciente se registra, confirma el correo con OTP y queda con rol paciente.
2. **Solicitud:** desde su portal elige paciente, profesional, servicio, fecha y horario disponible. La solicitud entra como `PENDIENTE`.
3. **Recepción:** la secretaría revisa la agenda, confirma, cambia o cancela la cita.
4. **Aviso:** al confirmar o cancelar se encola un correo/WhatsApp si el canal está configurado y autorizado.
5. **Atención:** el odontólogo ve sus propias citas y crea la consulta de la atención realizada.
6. **Odontograma:** durante la consulta registra piezas, estado, prioridad y observaciones. El paciente solo lo consulta.
7. **Tratamiento:** el odontólogo crea el plan desde la consulta y agrega servicios/piezas; el sistema calcula importes.
8. **Pago:** secretaría registra abonos contra el tratamiento. El estado pasa de pendiente a en proceso o completado según el saldo.
9. **Comprobante:** pagos genera un PDF descargable.
10. **Administración:** el administrador gestiona usuarios, roles, odontólogos, horarios, servicios, especialidades y contenido de la portada.

## 10. Matriz resumida de permisos

| Módulo | Paciente | Secretaría | Odontólogo | Administrador |
|---|---:|---:|---:|---:|
| Portal propio | Sí | No | No | No |
| Solicitar cita propia/familiar | Sí | — | — | — |
| Gestionar agenda | Propia | Sí | Solo propia/consulta | Sí |
| Registrar pacientes | — | Sí | No | Sí |
| Crear consulta y odontograma | No | No | Solo sus pacientes | Sí |
| Crear tratamiento | No | No | Solo sus consultas | Sí |
| Registrar pagos | No | Sí | No | Sí |
| Usuarios y roles | No | No | No | Sí |
| Catálogos y portal público | No | No | No | Sí |
| Reportes | No | Limitados según vista | Limitados según vista | Globales |

La autorización del servidor es la fuente real de seguridad. Ocultar un enlace en el navbar solo mejora la experiencia y no debe considerarse un control de acceso suficiente.

## 11. Dónde hacer cada cambio

| Necesidad | Archivo o carpeta recomendada |
|---|---|
| Cambiar colores, espaciado o responsive | `wwwroot/css/site.css` |
| Cambiar texto o estructura de una pantalla | `Views/<Modulo>/*.cshtml` |
| Añadir un botón que envía datos | Vista + acción POST del controlador |
| Validar permisos o reglas de negocio | Controlador y/o servicio reutilizable |
| Añadir una consulta a Supabase | Controlador usando `ClinicaDbContext` |
| Cambiar nombre/tipo de una columna | Supabase + entidad + `ClinicaDbContext` + código consumidor |
| Añadir una tabla o índice | Script SQL en `Database/`, ejecutado manualmente en Supabase |
| Integrar una API externa | `Services/` y variables de entorno |
| Subir imágenes públicas | `SupabaseStorageService` + `PortalController` |
| Subir archivos clínicos privados | `PatientFilesService` + `PacientePortalController` |
| Cambiar zona horaria | `Models/ClinicTime.cs` |
| Cambiar correos/WhatsApp | `Services/AppointmentNotifications.cs` y variables de Render |

## 12. Reglas para mantener el proyecto estable

- No guardar claves de Supabase, Gmail, WhatsApp ni contraseñas en código o Git.
- No aplicar migraciones automáticas al iniciar; el esquema se cambia desde Supabase con SQL revisado.
- Mantener la conversión de fechas mediante `ClinicTime`; PostgreSQL almacena las citas en UTC y la interfaz las muestra en hora de Bolivia.
- Mantener validaciones de servidor aunque exista validación JavaScript.
- Evitar consultas sin filtros cuando el rol sea odontólogo o secretaría.
- Usar `AsNoTracking()` en listados que solo se muestran.
- Mantener `CancellationToken` en operaciones de red y base de datos.
- Al tocar una entidad, revisar también las relaciones y restricciones de `ClinicaDbContext`.
- Probar cada flujo con al menos un paciente, una secretaria, un odontólogo y un administrador.

