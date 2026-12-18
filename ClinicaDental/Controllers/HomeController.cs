using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace ClinicaDental.Controllers;

public class HomeController : Controller
{
    private readonly ClinicaDbContext _context;
    private readonly ILogger<HomeController> _logger;
    private readonly IWebHostEnvironment _environment;
    public HomeController(ClinicaDbContext context, ILogger<HomeController> logger, IWebHostEnvironment environment)
    {
        _context = context;
        _logger = logger;
        _environment = environment;
    }

    [AllowAnonymous]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (User.IsInRole("Paciente")) return RedirectToAction("Index", "PacientePortal");
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction(nameof(Dashboard));
        var model = new PortalHomeViewModel();
        try
        {
            var content = await _context.portal_contenidos.AsNoTracking().Where(x => x.visible)
                .Include(x => x.odontologo_navigation).ThenInclude(x => x!.especialidad_navigation)
                .Include(x => x.servicio_navigation)
                .OrderBy(x => x.orden).ThenBy(x => x.titulo).ToListAsync(cancellationToken);
            model = new PortalHomeViewModel
            {
                Specialists = content.Where(x => x.tipo == "ESPECIALISTA" && x.odontologo_navigation != null)
                    .Select(x => new PortalHomeCardViewModel
                    {
                        Id = x.id_portal_contenido,
                        Title = string.IsNullOrWhiteSpace(x.titulo) ? $"{x.odontologo_navigation!.nombres} {x.odontologo_navigation.apellidos}" : x.titulo,
                        Description = x.descripcion ?? string.Empty,
                        ImageUrl = x.imagen_url,
                        Subtitle = x.odontologo_navigation!.especialidad_navigation?.nombre
                    }).ToList(),
                Services = content.Where(x => x.tipo == "SERVICIO" && x.servicio_navigation != null)
                    .Select(x => new PortalHomeCardViewModel
                    {
                        Id = x.id_portal_contenido,
                        Title = string.IsNullOrWhiteSpace(x.titulo) ? x.servicio_navigation!.nombre : x.titulo,
                        Description = x.descripcion ?? string.Empty,
                        ImageUrl = x.imagen_url,
                        Subtitle = x.servicio_navigation!.area
                    }).ToList()
            };
        }
        catch (Exception ex)
        {
            // Keep the public landing page available even before the admin runs
            // the optional portal-content schema script in Supabase.
            _logger.LogWarning(ex, "No fue posible cargar el contenido administrable de la portada.");
        }
        return View(model);
    }

    public async Task<IActionResult> Dashboard()
    {
        var upcoming = new List<cita>();
        ViewBag.DbConnected = false;
        try
        {
            var today = ClinicTime.ToUtc(ClinicTime.Now.Date);
            // Read the dashboard counters in one database round-trip instead of
            // five sequential COUNT queries (the hosted database may be cold).
            var connection = _context.Database.GetDbConnection();
            var closeConnection = connection.State != System.Data.ConnectionState.Open;
            if (closeConnection) await connection.OpenAsync(HttpContext.RequestAborted);
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandTimeout = 15;
                command.CommandText = """
                    SELECT
                        (SELECT COUNT(*)::int FROM public.paciente),
                        (SELECT COUNT(*)::int FROM public.cita WHERE fecha_hora_inicio >= @today AND fecha_hora_inicio < @tomorrow AND estado IS DISTINCT FROM 'CANCELADA'),
                        (SELECT COUNT(*)::int FROM public.cita WHERE estado IN ('PENDIENTE', 'CONFIRMADA')),
                        (SELECT COUNT(*)::int FROM public.odontologo WHERE activo = TRUE),
                        (SELECT COUNT(*)::int FROM public.tratamiento WHERE estado IN ('PENDIENTE', 'EN PROCESO'))
                    """;
                var todayParameter = command.CreateParameter();
                todayParameter.ParameterName = "today";
                todayParameter.Value = today;
                command.Parameters.Add(todayParameter);
                var tomorrowParameter = command.CreateParameter();
                tomorrowParameter.ParameterName = "tomorrow";
                tomorrowParameter.Value = today.AddDays(1);
                command.Parameters.Add(tomorrowParameter);
                await using var reader = await command.ExecuteReaderAsync(HttpContext.RequestAborted);
                if (await reader.ReadAsync(HttpContext.RequestAborted))
                {
                    ViewBag.TotalPacientes = reader.GetInt32(0);
                    ViewBag.CitasHoy = reader.GetInt32(1);
                    ViewBag.CitasPendientes = reader.GetInt32(2);
                    ViewBag.TotalOdontologos = reader.GetInt32(3);
                    ViewBag.TratamientosPendientes = reader.GetInt32(4);
                }
            }
            finally
            {
                if (closeConnection) await connection.CloseAsync();
            }

            upcoming = await _context.citas.AsNoTracking().Include(c => c.paciente_navigation).Include(c => c.odontologo_navigation).Include(c => c.servicio_navigation)
                .Where(c => c.fecha_hora_inicio >= DateTime.UtcNow && c.estado != "CANCELADA" && c.estado != "NO ASISTIÓ" && c.estado != "FINALIZADA")
                .OrderBy(c => c.fecha_hora_inicio).Take(8).ToListAsync();
            ViewBag.DbConnected = true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo cargar el resumen del panel clínico.");
            ViewBag.DbError = _environment.IsDevelopment()
                ? $"{ex.GetType().Name}: {ex.Message}"
                : "No fue posible cargar el resumen. Verifique la conexión y la estructura de la base de datos.";
            ViewBag.TotalPacientes = ViewBag.CitasHoy = ViewBag.CitasPendientes = ViewBag.TotalOdontologos = ViewBag.TratamientosPendientes = 0;
        }
        return View("~/Views/Dashboard/Index.cshtml", upcoming);
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
