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
    public IActionResult Index()
    {
        if (User.IsInRole("Paciente")) return RedirectToAction("Index", "PacientePortal");
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction(nameof(Dashboard));
        return View();
    }

    public async Task<IActionResult> Dashboard()
    {
        var upcoming = new List<cita>();
        ViewBag.DbConnected = false;
        try
        {
            var today = ClinicTime.ToUtc(ClinicTime.Now.Date);
            ViewBag.TotalPacientes = await _context.pacientes.CountAsync();
            ViewBag.CitasHoy = await _context.citas.CountAsync(c => c.fecha_hora_inicio >= today && c.fecha_hora_inicio < today.AddDays(1) && c.estado != "CANCELADA");
            ViewBag.CitasPendientes = await _context.citas.CountAsync(c => c.estado == "PENDIENTE" || c.estado == "CONFIRMADA");
            ViewBag.TotalOdontologos = await _context.odontologos.CountAsync(o => o.activo);
            ViewBag.TratamientosPendientes = await _context.tratamientos.CountAsync(t => t.estado == "PENDIENTE" || t.estado == "EN PROCESO");
            upcoming = await _context.citas.Include(c => c.paciente_navigation).Include(c => c.odontologo_navigation).Include(c => c.servicio_navigation)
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
