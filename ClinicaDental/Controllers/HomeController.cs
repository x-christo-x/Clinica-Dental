using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace ClinicaDental.Controllers;

public class HomeController : Controller
{
    private readonly ClinicaDbContext _context;
    private readonly ILogger<HomeController> _logger;
    private readonly IWebHostEnvironment _environment;
    private readonly IMemoryCache _cache;
    public HomeController(ClinicaDbContext context, ILogger<HomeController> logger, IWebHostEnvironment environment, IMemoryCache cache)
    {
        _context = context;
        _logger = logger;
        _environment = environment;
        _cache = cache;
    }

    [AllowAnonymous]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (User.IsInRole("Paciente")) return RedirectToAction("Index", "PacientePortal");
        if (User.IsInRole("Administrador")) return RedirectToAction(nameof(Dashboard));
        if (User.IsInRole("Odontologo") || User.IsInRole("Secretaria")) return RedirectToAction("Index", "Citas");
        var model = new PortalHomeViewModel();
        try
        {
            var content = await _cache.GetOrCreateAsync("public-portal-content", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60);
                return await _context.portal_contenidos.AsNoTracking().Where(x => x.visible)
                .Include(x => x.odontologo_navigation).ThenInclude(x => x!.especialidad_navigation)
                .Include(x => x.servicio_navigation)
                .OrderBy(x => x.orden).ThenBy(x => x.titulo).ToListAsync(cancellationToken);
            }) ?? [];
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

    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> Dashboard()
    {
        var upcoming = new List<cita>();
        ViewBag.DbConnected = false;
        try
        {
            var today = ClinicTime.ToUtc(ClinicTime.Now.Date);
            var tomorrow = today.AddDays(1);
            var counts = (await _context.Database.SqlQuery<DashboardCounts>($"""
                SELECT (SELECT count(*) FROM public.paciente) AS "TotalPacientes",
                       (SELECT count(*) FROM public.cita WHERE fecha_hora_inicio >= {today} AND fecha_hora_inicio < {tomorrow} AND estado <> 'CANCELADA') AS "CitasHoy",
                       (SELECT count(*) FROM public.cita WHERE estado IN ('PENDIENTE', 'CONFIRMADA')) AS "CitasPendientes",
                       (SELECT count(*) FROM public.odontologo WHERE activo) AS "TotalOdontologos",
                       (SELECT count(*) FROM public.tratamiento WHERE estado IN ('PENDIENTE', 'EN PROCESO')) AS "TratamientosPendientes"
                """).ToListAsync(HttpContext.RequestAborted)).Single();
            ViewBag.TotalPacientes = counts.TotalPacientes;
            ViewBag.CitasHoy = counts.CitasHoy;
            ViewBag.CitasPendientes = counts.CitasPendientes;
            ViewBag.TotalOdontologos = counts.TotalOdontologos;
            ViewBag.TratamientosPendientes = counts.TratamientosPendientes;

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

public sealed class DashboardCounts
{
    public long TotalPacientes { get; set; }
    public long CitasHoy { get; set; }
    public long CitasPendientes { get; set; }
    public long TotalOdontologos { get; set; }
    public long TratamientosPendientes { get; set; }
}
