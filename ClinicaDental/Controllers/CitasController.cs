using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using ClinicaDental.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ClinicaDental.Controllers;

public class CitasController : Controller
{
    private readonly ClinicaDbContext _context;
    private readonly AppointmentEligibility _eligibility;
    private readonly AppointmentNotificationQueue _notifications;
    public CitasController(ClinicaDbContext context, AppointmentEligibility eligibility, AppointmentNotificationQueue notifications)
    { _context = context; _eligibility = eligibility; _notifications = notifications; }

    public static readonly string[] EstadosValidos = { "PENDIENTE", "CONFIRMADA", "EN ESPERA", "EN ATENCIÓN", "FINALIZADA", "CANCELADA", "NO ASISTIÓ" };
    private static readonly IReadOnlyDictionary<string, string[]> Transiciones = new Dictionary<string, string[]>
    {
        ["PENDIENTE"] = new[] { "CONFIRMADA", "CANCELADA" },
        ["CONFIRMADA"] = new[] { "EN ESPERA", "EN ATENCIÓN", "CANCELADA", "NO ASISTIÓ" },
        ["EN ESPERA"] = new[] { "EN ATENCIÓN", "CANCELADA", "NO ASISTIÓ" },
        ["EN ATENCIÓN"] = new[] { "FINALIZADA", "CANCELADA" },
        ["FINALIZADA"] = Array.Empty<string>(),
        ["CANCELADA"] = Array.Empty<string>(),
        ["NO ASISTIÓ"] = Array.Empty<string>()
    };

    public async Task<IActionResult> Index(string? estado, DateTime? fecha, int? mes, int? anio)
    {
        var today = ClinicTime.Now.Date;
        var month = mes is >= 1 and <= 12 && anio is >= 1900 and <= 9998
            ? new DateTime(anio.Value, mes.Value, 1) : new DateTime(today.Year, today.Month, 1);
        var selectedDate = fecha?.Date ?? (month.Year == today.Year && month.Month == today.Month ? today : month);
        if (selectedDate.Year != month.Year || selectedDate.Month != month.Month)
            month = new DateTime(selectedDate.Year, selectedDate.Month, 1);
        var utcStart = ClinicTime.ToUtc(month);
        var utcEnd = ClinicTime.ToUtc(month.AddMonths(1));
        var appointments = await _context.citas
            .Include(c => c.paciente_navigation).Include(c => c.odontologo_navigation).Include(c => c.servicio_navigation)
            .Where(c => c.fecha_hora_inicio >= utcStart && c.fecha_hora_inicio < utcEnd &&
                (estado != null || (c.estado != "CANCELADA" && c.estado != "NO ASISTIÓ")))
            .OrderBy(c => c.fecha_hora_inicio).ToListAsync();
        var localByDay = appointments.GroupBy(c => ClinicTime.FromUtc(c.fecha_hora_inicio).Date)
            .ToDictionary(g => g.Key, g => g.ToList());
        var firstDay = month.AddDays(-(((int)month.DayOfWeek + 6) % 7));
        var days = Enumerable.Range(0, 42).Select(offset =>
        {
            var date = firstDay.AddDays(offset);
            var count = localByDay.TryGetValue(date, out var items) ? items.Count(c => c.estado is "PENDIENTE" or "CONFIRMADA") : 0;
            return new CalendarDay(date, date.Month == month.Month, date == today, date == selectedDate, count);
        }).ToList();
        var selected = localByDay.TryGetValue(selectedDate, out var selectedItems)
            ? selectedItems.Where(c => EstadosValidos.Contains(estado ?? string.Empty)
                ? c.estado == estado
                : c.estado is "PENDIENTE" or "CONFIRMADA" or "EN ESPERA" or "EN ATENCIÓN").ToList()
            : [];
        return View(new AppointmentCalendarViewModel
        {
            Month = month, SelectedDate = selectedDate, Days = days,
            SelectedAppointments = selected,
            States = EstadosValidos, StateFilter = estado
        });
    }

    public async Task<IActionResult> Create()
    {
        var start = ClinicTime.Now.AddHours(1);
        var model = new cita { fecha_hora_inicio = start, fecha_hora_fin = start.AddMinutes(30), origen = "RECEPCION", estado = "PENDIENTE" };
        await LoadOptions(model);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(cita model)
    {
        model.fecha_hora_inicio = ClinicTime.ToUtc(model.fecha_hora_inicio);
        model.fecha_hora_fin = ClinicTime.ToUtc(model.fecha_hora_fin);
        model.origen = "RECEPCION";
        model.estado = "PENDIENTE";
        model.creado_en = DateTime.UtcNow;
        model.actualizado_en = DateTime.UtcNow;
        await ValidateAppointment(model);
        if (!ModelState.IsValid)
        {
            await LoadOptions(model);
            return View(model);
        }
        _context.citas.Add(model);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Cita agendada.";
        return RedirectToAction(nameof(Details), new { id = model.id_cita });
    }

    public async Task<IActionResult> Details(int id)
    {
        var item = await _context.citas.Include(c => c.paciente_navigation).Include(c => c.odontologo_navigation).Include(c => c.servicio_navigation).FirstOrDefaultAsync(c => c.id_cita == id);
        if (item == null) return NotFound();
        ViewBag.Consulta = await _context.consultas.FirstOrDefaultAsync(c => c.id_cita == id);
        return View(item);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var item = await _context.citas.FindAsync(id);
        if (item == null) return NotFound();
        await LoadOptions(item);
        return View(item);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, cita model)
    {
        if (id != model.id_cita) return BadRequest();
        var current = await _context.citas.FirstOrDefaultAsync(c => c.id_cita == id);
        if (current == null) return NotFound();
        model.fecha_hora_inicio = ClinicTime.ToUtc(model.fecha_hora_inicio);
        model.fecha_hora_fin = ClinicTime.ToUtc(model.fecha_hora_fin);
        if (await _context.consultas.AnyAsync(c => c.id_cita == id) &&
            (model.id_paciente != current.id_paciente || model.id_odontologo != current.id_odontologo || model.id_servicio != current.id_servicio))
        {
            ModelState.AddModelError(string.Empty, "Esta cita ya tiene atención clínica y no se pueden cambiar sus participantes o servicio.");
            model.estado = current.estado;
            await LoadOptions(model);
            return View(model);
        }
        model.origen = current.origen;
        model.creado_en = current.creado_en;
        model.actualizado_en = DateTime.UtcNow;
        if (model.estado != current.estado && !CanTransition(current.estado, model.estado))
            ModelState.AddModelError(nameof(model.estado), $"No se permite cambiar de {current.estado} a {model.estado}.");
        await ValidateAppointment(model, id);
        if (!ModelState.IsValid)
        {
            await LoadOptions(model);
            return View(model);
        }
        current.id_paciente = model.id_paciente;
        current.id_odontologo = model.id_odontologo;
        current.id_servicio = model.id_servicio;
        current.fecha_hora_inicio = model.fecha_hora_inicio;
        current.fecha_hora_fin = model.fecha_hora_fin;
        var previousState = current.estado;
        current.estado = model.estado;
        current.motivo_cancelacion = model.estado == "CANCELADA" ? model.motivo_cancelacion?.Trim() : null;
        current.actualizado_en = DateTime.UtcNow;
        await _notifications.StateChangedAsync(current, previousState);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Cita actualizada.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarEstado(int id, string nuevoEstado)
    {
        if (!EstadosValidos.Contains(nuevoEstado)) return BadRequest();
        var item = await _context.citas.FindAsync(id);
        if (item == null) return NotFound();
        if (!CanTransition(item.estado, nuevoEstado))
        {
            TempData["Error"] = $"No se permite cambiar de {item.estado} a {nuevoEstado}.";
            return RedirectToAction(nameof(Details), new { id });
        }
        var previousState = item.estado;
        item.estado = nuevoEstado;
        item.actualizado_en = DateTime.UtcNow;
        item.motivo_cancelacion = nuevoEstado == "CANCELADA" ? "Cancelada desde la agenda." : null;
        await _notifications.StateChangedAsync(item, previousState);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Estado de la cita actualizado.";
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.citas.Include(c => c.paciente_navigation).Include(c => c.odontologo_navigation).Include(c => c.servicio_navigation).FirstOrDefaultAsync(c => c.id_cita == id);
        return item == null ? NotFound() : View(item);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var item = await _context.citas.FindAsync(id);
        if (item == null) return NotFound();
        if (await _context.consultas.AnyAsync(c => c.id_cita == id))
        {
            TempData["Error"] = "No se puede eliminar una cita que ya tiene una consulta clínica.";
            return RedirectToAction(nameof(Details), new { id });
        }
        _context.citas.Remove(item);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Cita eliminada.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateAppointment(cita model, int? excludeId = null)
    {
        if (model.estado != "CANCELADA" && model.id_paciente > 0 && model.id_odontologo > 0 && model.id_servicio > 0 && model.fecha_hora_inicio != default)
        {
            var eligibility = await _eligibility.CheckAsync(model.id_paciente, model.id_odontologo, model.id_servicio, model.fecha_hora_inicio);
            if (eligibility.Error != null)
                ModelState.AddModelError(string.Empty, eligibility.Error);
            else
                model.fecha_hora_fin = model.fecha_hora_inicio.AddMinutes(eligibility.Minutes);
        }
        if (model.fecha_hora_fin <= model.fecha_hora_inicio)
            ModelState.AddModelError(nameof(model.fecha_hora_fin), "La hora de fin debe ser posterior al inicio.");
        if (!EstadosValidos.Contains(model.estado))
            ModelState.AddModelError(nameof(model.estado), "Seleccione un estado válido.");
        if (model.estado == "CANCELADA" && string.IsNullOrWhiteSpace(model.motivo_cancelacion))
            ModelState.AddModelError(nameof(model.motivo_cancelacion), "Indique el motivo de cancelación.");

        var patientExists = await _context.pacientes.AnyAsync(p => p.id_paciente == model.id_paciente);
        var dentistExists = await _context.odontologos.AnyAsync(o => o.id_odontologo == model.id_odontologo && o.activo);
        var serviceExists = await _context.servicios.AnyAsync(s => s.id_servicio == model.id_servicio && s.activo);
        if (!patientExists) ModelState.AddModelError(nameof(model.id_paciente), "Seleccione un paciente válido.");
        if (!dentistExists) ModelState.AddModelError(nameof(model.id_odontologo), "Seleccione un odontólogo activo.");
        if (!serviceExists) ModelState.AddModelError(nameof(model.id_servicio), "Seleccione un servicio activo.");
        if (model.estado == "CANCELADA" || model.fecha_hora_fin <= model.fecha_hora_inicio || !dentistExists) return;

        var overlaps = await _context.citas.AnyAsync(c => c.id_odontologo == model.id_odontologo && c.id_cita != excludeId && c.estado != "CANCELADA" && c.estado != "NO ASISTIÓ" && model.fecha_hora_inicio < c.fecha_hora_fin && c.fecha_hora_inicio < model.fecha_hora_fin);
        if (overlaps) ModelState.AddModelError(nameof(model.fecha_hora_inicio), "El odontólogo ya tiene una cita en ese horario.");
        var patientOverlaps = await _context.citas.AnyAsync(c => c.id_paciente == model.id_paciente && c.id_cita != excludeId && c.estado != "CANCELADA" && c.estado != "NO ASISTIÓ" && model.fecha_hora_inicio < c.fecha_hora_fin && c.fecha_hora_inicio < model.fecha_hora_fin);
        if (patientOverlaps) ModelState.AddModelError(nameof(model.fecha_hora_inicio), "El paciente ya tiene una cita en ese horario.");
        var blocked = await _context.bloqueos_agenda.AnyAsync(b => (b.id_odontologo == null || b.id_odontologo == model.id_odontologo) && model.fecha_hora_inicio < b.fecha_fin && b.fecha_inicio < model.fecha_hora_fin);
        if (blocked) ModelState.AddModelError(nameof(model.fecha_hora_inicio), "El odontólogo tiene un bloqueo de agenda en ese horario.");
    }

    private async Task LoadOptions(cita model)
    {
        var patients = await _context.pacientes.OrderBy(p => p.apellidos).ThenBy(p => p.nombres)
            .Select(p => new { p.id_paciente, Label = p.apellidos + ", " + p.nombres + " | " + p.documento }).ToListAsync();
        ViewBag.Pacientes = new SelectList(patients, "id_paciente", "Label", model.id_paciente);
        var dentists = await _context.odontologos.Where(o => o.activo).OrderBy(o => o.apellidos).Select(o => new { o.id_odontologo, Label = "Dr(a). " + o.apellidos + ", " + o.nombres }).ToListAsync();
        ViewBag.Odontologos = new SelectList(dentists, "id_odontologo", "Label", model.id_odontologo);
        ViewBag.Servicios = new SelectList(await _context.servicios.Where(s => s.activo).OrderBy(s => s.nombre).ToListAsync(), "id_servicio", "nombre", model.id_servicio);
        ViewBag.Estados = new SelectList(EstadosValidos, model.estado);
    }

    public static IReadOnlyList<string> EstadosSiguientes(string estado) =>
        Transiciones.TryGetValue(estado, out var siguiente) ? siguiente : Array.Empty<string>();

    private static bool CanTransition(string actual, string nuevo) =>
        actual == nuevo || (Transiciones.TryGetValue(actual, out var siguientes) && siguientes.Contains(nuevo));
}
