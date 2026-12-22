using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace ClinicaDental.Controllers;

[Authorize(Roles = "Odontologo,Administrador")]
public class TratamientosController : Controller
{
    private readonly ClinicaDbContext _context;
    public TratamientosController(ClinicaDbContext context) => _context = context;

    public async Task<IActionResult> Index()
    {
        var scope = await GetDentistScopeAsync();
        var query = _context.tratamientos
            .AsNoTracking()
            .Include(t => t.paciente_navigation)
            .Include(t => t.cita_navigation)
            .AsQueryable();
        if (scope.Restricted) query = query.Where(t => t.cita_navigation != null && t.cita_navigation.id_odontologo == scope.DentistId);
        var items = await query.OrderByDescending(t => t.creado_en).ToListAsync();
        var paidByTreatment = await _context.pagos.AsNoTracking()
            .GroupBy(p => p.id_tratamiento)
            .Select(g => new { Id = g.Key, Total = g.Sum(p => p.monto) })
            .ToDictionaryAsync(x => x.Id, x => x.Total);
        foreach (var item in items)
        {
            if (item.estado != "ANULADO")
                item.estado = PaymentStatus(item.total_a_pagar, paidByTreatment.GetValueOrDefault(item.id_tratamiento));
        }
        ViewBag.PaidByTreatment = paidByTreatment;
        return View(items);
    }

    internal static string PaymentStatus(decimal total, decimal paid)
    {
        if (total <= 0 || paid >= total) return "COMPLETADO";
        return paid > 0 ? "EN PROCESO" : "PENDIENTE";
    }

    public async Task<IActionResult> Create(int? consultaId)
    {
        var model = new TratamientoCreateViewModel();
        if (consultaId.HasValue) model.id_consulta = consultaId.Value;
        await LoadCreateOptions(model.id_consulta, model.id_servicio, model.pieza_fdi);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TratamientoCreateViewModel model)
    {
        var scope = await GetDentistScopeAsync();
        var consulta = await _context.consultas
            .Include(c => c.cita_navigation)
            .FirstOrDefaultAsync(c => c.id_consulta == model.id_consulta);
        if (scope.Restricted && (!scope.DentistId.HasValue || consulta?.id_odontologo != scope.DentistId.Value))
            return Forbid();
        var servicio = await _context.servicios.FirstOrDefaultAsync(s => s.id_servicio == model.id_servicio && s.activo);

        if (consulta == null || consulta.cita_navigation == null)
            ModelState.AddModelError(nameof(model.id_consulta), "La consulta seleccionada no tiene una cita válida.");
        if (servicio == null)
            ModelState.AddModelError(nameof(model.id_servicio), "Seleccione un servicio activo.");
        if (await _context.tratamientos.AnyAsync(t => t.id_consulta == model.id_consulta))
            ModelState.AddModelError(nameof(model.id_consulta), "Esta consulta ya tiene un plan de tratamiento.");

        if (!ModelState.IsValid || consulta?.cita_navigation == null || servicio == null)
        {
            await LoadCreateOptions(model.id_consulta, model.id_servicio, model.pieza_fdi);
            return View(model);
        }

        var subtotal = decimal.Round(servicio.precio_referencial * model.cantidad, 2, MidpointRounding.AwayFromZero);
        var descuento = decimal.Round(subtotal * model.porcentaje_desc / 100m, 2, MidpointRounding.AwayFromZero);
        var treatment = new tratamiento
        {
            id_consulta = consulta.id_consulta,
            id_paciente = consulta.cita_navigation.id_paciente,
            descripcion = servicio.nombre,
            subtotal = subtotal,
            porcentaje_desc = model.porcentaje_desc,
            descuento = descuento,
            total_a_pagar = subtotal - descuento,
            estado = "PENDIENTE",
            creado_en = DateTime.UtcNow
        };

        var strategy = _context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            _context.tratamientos.Add(treatment);
            await _context.SaveChangesAsync();
            _context.detalle_tratamientos.Add(new detalle_tratamiento
            {
                id_tratamiento = treatment.id_tratamiento,
                id_servicio = servicio.id_servicio,
                pieza_fdi = string.IsNullOrWhiteSpace(model.pieza_fdi) ? null : model.pieza_fdi.Trim(),
                cantidad = model.cantidad,
                precio_unitario = servicio.precio_referencial,
                subtotal_linea = subtotal,
                observaciones = string.IsNullOrWhiteSpace(model.observaciones) ? null : model.observaciones.Trim()
            });
            await _context.SaveChangesAsync();
            await RecalculateTotalsAsync(treatment);
            await transaction.CommitAsync();
        });

        TempData["Success"] = "Plan y detalle de tratamiento registrados.";
        return RedirectToAction(nameof(Details), new { id = treatment.id_tratamiento });
    }

    public async Task<IActionResult> Details(int id)
    {
        var scope = await GetDentistScopeAsync();
        var treatmentQuery = _context.tratamientos
            .Include(t => t.paciente_navigation)
            .Include(t => t.cita_navigation)
            .Where(t => t.id_tratamiento == id);
        if (scope.Restricted) treatmentQuery = treatmentQuery.Where(t => t.cita_navigation != null && t.cita_navigation.id_odontologo == scope.DentistId);
        var treatment = await treatmentQuery.FirstOrDefaultAsync();
        if (treatment == null) return NotFound();

        ViewBag.Detalles = await _context.detalle_tratamientos
            .Include(d => d.servicio_navigation)
            .Where(d => d.id_tratamiento == id)
            .OrderBy(d => d.id_detalle_tratamiento)
            .ToListAsync();
        ViewBag.Pagos = await _context.pagos.Where(p => p.id_tratamiento == id)
            .OrderByDescending(p => p.fecha_pago).ToListAsync();
        ViewBag.TotalPagado = await _context.pagos.Where(p => p.id_tratamiento == id).SumAsync(p => (decimal?)p.monto) ?? 0m;
        var expectedStatus = PaymentStatus(treatment.total_a_pagar, (decimal)ViewBag.TotalPagado);
        if (treatment.estado != "ANULADO" && treatment.estado != expectedStatus)
        {
            treatment.estado = expectedStatus;
            await _context.SaveChangesAsync();
        }
        ViewBag.Saldo = treatment.total_a_pagar - (decimal)ViewBag.TotalPagado;
        ViewBag.Servicios = new SelectList(await _context.servicios.Where(s => s.activo).OrderBy(s => s.nombre).ToListAsync(), "id_servicio", "nombre");
        return View(treatment);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AgregarDetalle(int id_tratamiento, int id_servicio, int cantidad, string? pieza_fdi, decimal descuento_item)
    {
        var scope = await GetDentistScopeAsync();
        var treatmentQuery = _context.tratamientos.Include(t => t.cita_navigation).Where(t => t.id_tratamiento == id_tratamiento);
        if (scope.Restricted) treatmentQuery = treatmentQuery.Where(t => t.cita_navigation != null && t.cita_navigation.id_odontologo == scope.DentistId);
        var treatment = await treatmentQuery.FirstOrDefaultAsync();
        var service = await _context.servicios.FirstOrDefaultAsync(s => s.id_servicio == id_servicio && s.activo);
        if (treatment == null) return NotFound();
        if (treatment.estado == "ANULADO" || treatment.estado == "COMPLETADO")
        {
            TempData["Error"] = "No se pueden cambiar los servicios de un tratamiento cerrado o anulado.";
            return RedirectToAction(nameof(Details), new { id = id_tratamiento });
        }
        if (service == null || cantidad < 1 || cantidad > 100 || descuento_item < 0)
        {
            TempData["Error"] = "Revise el servicio, la cantidad y el descuento.";
            return RedirectToAction(nameof(Details), new { id = id_tratamiento });
        }
        if (await _context.pagos.AnyAsync(p => p.id_tratamiento == id_tratamiento))
        {
            TempData["Error"] = "No se pueden cambiar los servicios después de registrar pagos.";
            return RedirectToAction(nameof(Details), new { id = id_tratamiento });
        }
        var lineGross = decimal.Round(service.precio_referencial * cantidad, 2);
        if (descuento_item > lineGross)
        {
            TempData["Error"] = "El descuento no puede superar el subtotal de la línea.";
            return RedirectToAction(nameof(Details), new { id = id_tratamiento });
        }

        await _context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            _context.detalle_tratamientos.Add(new detalle_tratamiento
            {
                id_tratamiento = id_tratamiento, id_servicio = id_servicio,
                pieza_fdi = string.IsNullOrWhiteSpace(pieza_fdi) ? null : pieza_fdi.Trim(),
                cantidad = cantidad, precio_unitario = service.precio_referencial,
                descuento_item = descuento_item, subtotal_linea = lineGross - descuento_item
            });
            await _context.SaveChangesAsync();
            await RecalculateTotalsAsync(treatment);
            await transaction.CommitAsync();
        });
        TempData["Success"] = "Servicio agregado al tratamiento.";
        return RedirectToAction(nameof(Details), new { id = id_tratamiento });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EliminarDetalle(int id_detalle, int id_tratamiento)
    {
        var detail = await _context.detalle_tratamientos.FirstOrDefaultAsync(d => d.id_detalle_tratamiento == id_detalle && d.id_tratamiento == id_tratamiento);
        if (detail == null) return NotFound();
        var scope = await GetDentistScopeAsync();
        var treatmentQuery = _context.tratamientos.Include(t => t.cita_navigation).Where(t => t.id_tratamiento == id_tratamiento);
        if (scope.Restricted) treatmentQuery = treatmentQuery.Where(t => t.cita_navigation != null && t.cita_navigation.id_odontologo == scope.DentistId);
        var treatment = await treatmentQuery.FirstOrDefaultAsync();
        if (treatment == null) return NotFound();
        if (treatment.estado == "ANULADO" || treatment.estado == "COMPLETADO")
        {
            TempData["Error"] = "No se pueden cambiar los servicios de un tratamiento cerrado o anulado.";
            return RedirectToAction(nameof(Details), new { id = id_tratamiento });
        }
        if (await _context.pagos.AnyAsync(p => p.id_tratamiento == id_tratamiento))
        {
            TempData["Error"] = "No se pueden cambiar los servicios después de registrar pagos.";
            return RedirectToAction(nameof(Details), new { id = id_tratamiento });
        }
        await _context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            _context.detalle_tratamientos.Remove(detail);
            await _context.SaveChangesAsync();
            await RecalculateTotalsAsync(treatment);
            await transaction.CommitAsync();
        });
        TempData["Success"] = "Servicio retirado del tratamiento.";
        return RedirectToAction(nameof(Details), new { id = id_tratamiento });
    }

    private async Task LoadCreateOptions(int? consultaId, int? servicioId, string? selectedTooth = null)
    {
        var scope = await GetDentistScopeAsync();
        var nowUtc = ClinicTime.ToUtc(ClinicTime.Now);
        var consultas = await _context.consultas
            .AsNoTracking()
            .Include(c => c.cita_navigation).ThenInclude(c => c!.paciente_navigation)
            .Where(c => c.fecha_atencion <= nowUtc &&
                (!scope.Restricted || c.id_odontologo == scope.DentistId) &&
                (!_context.tratamientos.Any(t => t.id_consulta == c.id_consulta) || c.id_consulta == consultaId))
            .OrderByDescending(c => c.fecha_atencion)
            .ToListAsync();
        var services = await _context.servicios.Where(s => s.activo).OrderBy(s => s.nombre).ToListAsync();
        var consultaOptions = consultas.Select(c => new SelectListItem
        {
            Value = c.id_consulta.ToString(),
            Text = $"Consulta #{c.id_consulta} | {c.cita_navigation?.paciente_navigation?.apellidos}, {c.cita_navigation?.paciente_navigation?.nombres} | {ClinicTime.FromUtc(c.fecha_atencion):dd/MM/yyyy HH:mm}",
            Selected = c.id_consulta == consultaId
        }).ToList();
        ViewBag.Consultas = consultaOptions;
        ViewBag.Servicios = new SelectList(services, "id_servicio", "nombre", servicioId);
        var teeth = new List<SelectListItem>();
        if (consultaId.HasValue)
        {
            var consultation = await _context.consultas.Include(c => c.historia_clinica_navigation)
                .FirstOrDefaultAsync(c => c.id_consulta == consultaId.Value);
            if (consultation != null)
            {
                var history = await _context.odontogramas_registro.AsNoTracking()
                    .Where(o => o.id_historia_clinica == consultation.id_historia_clinica)
                    .OrderByDescending(o => o.fecha_registro).ToListAsync();
                teeth = history.GroupBy(o => o.pieza_fdi).Select(g => g.First())
                    .Where(o => o.estado_pieza is "CARIES" or "EN_TRATAMIENTO" or "ENDODONCIA" or "CORONA" or "EXTRACCION")
                    .Select(o => new SelectListItem { Value = o.pieza_fdi, Text = $"Pieza {o.pieza_fdi} · {o.estado_pieza.Replace('_', ' ')} · {o.prioridad}" })
                    .ToList();
            }
        }
        ViewBag.Piezas = new SelectList(teeth, "Value", "Text", selectedTooth);
    }

    private async Task<(bool Restricted, int? DentistId)> GetDentistScopeAsync()
    {
        if (!User.IsInRole("Odontologo") || User.IsInRole("Administrador")) return (false, null);
        var authIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(authIdValue, out var authId)) return (true, null);
        var dentistId = await _context.odontologos.AsNoTracking()
            .Where(o => o.usuario_navigation != null && o.usuario_navigation.auth_id == authId && o.activo)
            .Select(o => (int?)o.id_odontologo).FirstOrDefaultAsync();
        return (true, dentistId);
    }

    private async Task RecalculateTotalsAsync(tratamiento treatment)
    {
        var subtotal = await _context.detalle_tratamientos
            .Where(d => d.id_tratamiento == treatment.id_tratamiento)
            .SumAsync(d => (decimal?)d.subtotal_linea) ?? 0m;
        var descuento = decimal.Round(subtotal * treatment.porcentaje_desc / 100m, 2, MidpointRounding.AwayFromZero);
        treatment.subtotal = subtotal;
        treatment.descuento = descuento;
        treatment.total_a_pagar = subtotal - descuento;
        await _context.SaveChangesAsync();
    }
}
