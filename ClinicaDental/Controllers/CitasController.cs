using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using ClinicaDental.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Globalization;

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

    [HttpGet]
    public async Task<IActionResult> HorariosDisponibles(int odontologoId, int servicioId, string fecha, int? citaId, int? pacienteId)
    {
        if (!DateTime.TryParseExact(fecha, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            || odontologoId <= 0 || servicioId <= 0) return Json(Array.Empty<string>());
        if (pacienteId is > 0)
        {
            var birth = await _context.pacientes.AsNoTracking().Where(p => p.id_paciente == pacienteId)
                .Select(p => (DateTime?)p.fecha_nacimiento).FirstOrDefaultAsync();
            var specialty = await _context.odontologos.AsNoTracking().Where(o => o.id_odontologo == odontologoId)
                .Select(o => o.especialidad_navigation != null ? o.especialidad_navigation.nombre : null).FirstOrDefaultAsync();
            if (birth == null || AppointmentEligibility.IsMinor(birth.Value, day) != AppointmentEligibility.IsPediatric(specialty))
                return Json(Array.Empty<string>());
        }
        var dentistActive = await _context.odontologos.AsNoTracking().AnyAsync(o => o.id_odontologo == odontologoId && o.activo);
        var duration = await _context.servicios.AsNoTracking().Where(s => s.id_servicio == servicioId && s.activo)
            .Select(s => (int?)s.duracion_minutos).FirstOrDefaultAsync();
        if (!dentistActive || duration == null) return Json(Array.Empty<string>());
        var assignments = await _context.odontologo_servicios.AsNoTracking().Where(s => s.id_odontologo == odontologoId)
            .Select(s => new { s.id_servicio, s.habilitado, s.duracion_personalizada }).ToListAsync();
        var assignment = assignments.FirstOrDefault(s => s.id_servicio == servicioId);
        if ((assignments.Count > 0 && assignment == null) || assignment is { habilitado: false }) return Json(Array.Empty<string>());
        var minutes = assignment?.duracion_personalizada ?? duration.Value;
        if (minutes <= 0) minutes = 30;
        var weekday = (short)day.DayOfWeek;
        var schedules = await _context.horarios.AsNoTracking().Where(h => h.id_odontologo == odontologoId && h.activo && h.dia_semana == weekday)
            .OrderBy(h => h.hora_inicio).Select(h => new { h.hora_inicio, h.hora_fin }).ToListAsync();
        var from = ClinicTime.ToUtc(day);
        var until = ClinicTime.ToUtc(day.AddDays(1));
        var occupied = await _context.citas.AsNoTracking().Where(c => c.id_cita != citaId &&
            (c.id_odontologo == odontologoId || (pacienteId != null && c.id_paciente == pacienteId)) &&
            c.estado != "CANCELADA" && c.estado != "NO ASISTIÓ" && c.fecha_hora_inicio < until && c.fecha_hora_fin > from)
            .Select(c => new { c.fecha_hora_inicio, c.fecha_hora_fin }).ToListAsync();
        var blocks = await _context.bloqueos_agenda.AsNoTracking().Where(b => (b.id_odontologo == null || b.id_odontologo == odontologoId) &&
            b.fecha_inicio < until && b.fecha_fin > from).Select(b => new { b.fecha_inicio, b.fecha_fin }).ToListAsync();
        var slots = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var schedule in schedules)
        {
            var end = day.Add(schedule.hora_fin);
            for (var start = day.Add(schedule.hora_inicio); start.AddMinutes(minutes) <= end; start = start.AddMinutes(15))
            {
                var startUtc = ClinicTime.ToUtc(start);
                var endUtc = startUtc.AddMinutes(minutes);
                if (startUtc < DateTime.UtcNow && (citaId == null || citaId == 0)) continue;
                if (occupied.Any(c => startUtc < c.fecha_hora_fin && c.fecha_hora_inicio < endUtc) ||
                    blocks.Any(b => startUtc < b.fecha_fin && b.fecha_inicio < endUtc)) continue;
                slots.Add(start.ToString("HH:mm", CultureInfo.InvariantCulture));
            }
        }
        return Json(slots);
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
        try { await _context.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23P01" })
        {
            ModelState.AddModelError(string.Empty, "El horario ya está ocupado. Seleccione otra hora o profesional.");
            await LoadOptions(model);
            return View(model);
        }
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
        try { await _context.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23P01" })
        {
            ModelState.AddModelError(string.Empty, "El horario ya está ocupado. Seleccione otra hora o profesional.");
            await LoadOptions(model);
            return View(model);
        }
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
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is PostgresException { SqlState: "23505", ConstraintName: "recordatorio_cita_id_cita_canal_key" })
        {
            // Compatible with Supabase before NotificacionesCitas.sql is reapplied.
            // Persist the status and leave the already existing reminder untouched.
            _context.ChangeTracker.Clear();
            var retry = await _context.citas.FindAsync(id);
            if (retry == null) return NotFound();
            retry.estado = nuevoEstado;
            retry.actualizado_en = DateTime.UtcNow;
            retry.motivo_cancelacion = nuevoEstado == "CANCELADA" ? "Cancelada desde la agenda." : null;
            await _context.SaveChangesAsync();
            TempData["Success"] = "Estado actualizado. El aviso existente se conservará.";
            return RedirectToAction(nameof(Details), new { id });
        }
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
        try { await _context.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23503" })
        {
            TempData["Error"] = "La cita tiene registros relacionados. Puede cancelarla desde la agenda.";
            return RedirectToAction(nameof(Details), new { id });
        }
        TempData["Success"] = "Cita eliminada.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateAppointment(cita model, int? excludeId = null)
    {
        if (model.id_paciente <= 0) ModelState.AddModelError(nameof(model.id_paciente), "Seleccione un paciente válido.");
        if (model.id_odontologo <= 0) ModelState.AddModelError(nameof(model.id_odontologo), "Seleccione un odontólogo válido.");
        if (model.id_servicio <= 0) ModelState.AddModelError(nameof(model.id_servicio), "Seleccione un servicio válido.");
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

        if (model.estado == "CANCELADA" || model.fecha_hora_fin <= model.fecha_hora_inicio || !ModelState.IsValid) return;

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
