using System.Security.Claims;
using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using ClinicaDental.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ClinicaDental.Controllers;

[Authorize(Roles = "Paciente")]
public class PacientePortalController : Controller
{
    private readonly ClinicaDbContext _context;
    private readonly PatientFilesService _files;
    private readonly ILogger<PacientePortalController> _logger;
    private readonly AppointmentEligibility _eligibility;

    public PacientePortalController(ClinicaDbContext context, PatientFilesService files, ILogger<PacientePortalController> logger, AppointmentEligibility eligibility)
    { _context = context; _files = files; _logger = logger; _eligibility = eligibility; }

    public async Task<IActionResult> Index()
    {
        var userId = await CurrentUserIdAsync();
        if (userId == null) return Challenge();

        var ct = HttpContext.RequestAborted;
        var relatedPatients = RelatedPatientsQuery(userId.Value);
        var patients = await relatedPatients
            .AsNoTracking()
            .OrderBy(p => p.fecha_nacimiento)
            .ThenBy(p => p.apellidos)
            .ToListAsync(ct);

        var viewModel = new PatientPortalViewModel();
        if (patients.Count == 0) return View(viewModel);

        // Filtrar usando la subconsulta escalar por userId para evitar N+1 sin pasar arreglos
        // de IDs al proveedor Npgsql configurado en este entorno.
        var nowUtc = DateTime.UtcNow;
        var appointments = await _context.citas
            .AsNoTracking()
            .Include(c => c.odontologo_navigation)
            .Include(c => c.servicio_navigation)
            .Where(c => c.fecha_hora_inicio >= nowUtc &&
                c.estado != "CANCELADA" && c.estado != "NO ASISTIÓ" &&
                relatedPatients.Any(p => p.id_paciente == c.id_paciente))
            .OrderBy(c => c.fecha_hora_inicio)
            .ToListAsync(ct);

        var guardians = await _context.paciente_responsables
            .AsNoTracking()
            .Include(pr => pr.responsable_navigation)
            .Where(pr => relatedPatients.Any(p => p.id_paciente == pr.id_paciente))
            .OrderByDescending(pr => pr.es_principal)
            .ToListAsync(ct);

        var odontogramRecords = await _context.odontogramas_registro
            .AsNoTracking()
            .Where(o => o.historia_clinica_navigation != null &&
                o.historia_clinica_navigation.activo &&
                relatedPatients.Any(p => p.id_paciente == o.historia_clinica_navigation.id_paciente))
            .OrderByDescending(o => o.fecha_registro)
            .Select(o => new
            {
                PatientId = o.historia_clinica_navigation!.id_paciente,
                Record = o
            })
            .ToListAsync(ct);

        var appointmentsByPatient = appointments.ToLookup(a => a.id_paciente);
        var guardiansByPatient = guardians.ToLookup(g => g.id_paciente);
        var odontogramsByPatient = odontogramRecords
            .GroupBy(x => x.PatientId)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Select(x => x.Record)
                    .GroupBy(o => new { o.tipo_denticion, o.pieza_fdi })
                    .Select(toothGroup => toothGroup.First())
                    .ToList());

        foreach (var patient in patients)
        {
            var patientId = patient.id_paciente;
            var age = CalculateAge(patient.fecha_nacimiento);
            patient.es_menor = age < 18;
            viewModel.Patients.Add(new PortalPatientViewModel
            {
                Patient = patient,
                Age = age,
                Guardians = guardiansByPatient[patientId].ToList(),
                Appointments = appointmentsByPatient[patientId].ToList(),
                Files = await _files.ListAsync(patientId, ct),
                Odontogram = odontogramsByPatient.TryGetValue(patientId, out var odontogram)
                    ? odontogram
                    : new List<odontograma_registro>()
            });
        }
        return View(viewModel);
    }

    [HttpGet]
    public async Task<IActionResult> RequestAppointment(int? patientId = null)
    {
        var userId = await CurrentUserIdAsync();
        if (userId == null) return Challenge();
        var model = new PatientAppointmentRequestViewModel { PatientId = patientId ?? 0, PreferredStart = ClinicTime.Now.AddDays(1).Date.AddHours(9) };
        await LoadAppointmentOptionsAsync(model, userId.Value);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> AppointmentOptions(int patientId, int? dentistId = null)
    {
        var userId = await CurrentUserIdAsync();
        if (userId == null) return Unauthorized();

        var patient = await RelatedPatientsQuery(userId.Value)
            .Where(p => p.id_paciente == patientId)
            .Select(p => new { p.fecha_nacimiento })
            .FirstOrDefaultAsync(HttpContext.RequestAborted);
        if (patient == null) return Forbid();

        var minor = AppointmentEligibility.IsMinor(patient.fecha_nacimiento, ClinicTime.Now.Date);
        var dentists = await _context.odontologos.AsNoTracking()
            .Include(o => o.especialidad_navigation)
            .Where(o => o.activo)
            .OrderBy(o => o.apellidos).ThenBy(o => o.nombres)
            .ToListAsync(HttpContext.RequestAborted);
        dentists = dentists
            .Where(o => AppointmentEligibility.IsPediatric(o.especialidad_navigation?.nombre) == minor)
            .ToList();

        var validDentistId = dentistId is > 0 && dentists.Any(o => o.id_odontologo == dentistId)
            ? dentistId.Value : (int?)null;
        var servicesQuery = _context.servicios.AsNoTracking().Where(s => s.activo);
        if (validDentistId.HasValue)
        {
            var assignedServiceIds = await _context.odontologo_servicios.AsNoTracking()
                .Where(os => os.id_odontologo == validDentistId.Value && os.habilitado)
                .Select(os => os.id_servicio).ToListAsync(HttpContext.RequestAborted);
            var hasAssignments = await _context.odontologo_servicios.AsNoTracking()
                .AnyAsync(os => os.id_odontologo == validDentistId.Value, HttpContext.RequestAborted);
            if (hasAssignments) servicesQuery = servicesQuery.Where(s => assignedServiceIds.Contains(s.id_servicio));
        }

        var services = await servicesQuery.OrderBy(s => s.nombre)
            .Select(s => new { id = s.id_servicio, text = s.nombre })
            .ToListAsync(HttpContext.RequestAborted);
        return Json(new
        {
            dentists = dentists.Select(o => new { id = o.id_odontologo, text = "Dr(a). " + o.apellidos + ", " + o.nombres }),
            services
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestAppointment(PatientAppointmentRequestViewModel model)
    {
        var userId = await CurrentUserIdAsync();
        if (userId == null) return Challenge();
        if (model.PatientId <= 0)
        {
            ModelState.AddModelError(nameof(model.PatientId), "Selecciona el paciente para quien solicitas la cita.");
            await LoadAppointmentOptionsAsync(model, userId.Value);
            return View(model);
        }
        var patient = await RelatedPatientsQuery(userId.Value)
            .FirstOrDefaultAsync(p => p.id_paciente == model.PatientId);
        if (patient == null) return Forbid();

        var dentist = await _context.odontologos.FirstOrDefaultAsync(o => o.id_odontologo == model.DentistId && o.activo);
        var service = await _context.servicios.FirstOrDefaultAsync(s => s.id_servicio == model.ServiceId && s.activo);
        if (dentist == null) ModelState.AddModelError(nameof(model.DentistId), "Selecciona un profesional disponible.");
        if (service == null) ModelState.AddModelError(nameof(model.ServiceId), "Selecciona un servicio disponible.");
        if (model.PreferredStart == default || model.PreferredStart <= ClinicTime.Now)
            ModelState.AddModelError(nameof(model.PreferredStart), "Selecciona una fecha y hora futura.");

        var startUtc = model.PreferredStart == default ? DateTime.UtcNow : ClinicTime.ToUtc(model.PreferredStart);
        var eligibility = await _eligibility.CheckAsync(patient.id_paciente, model.DentistId, model.ServiceId, startUtc);
        if (eligibility.Error != null) ModelState.AddModelError(nameof(model.DentistId), eligibility.Error);
        var duration = eligibility.Minutes > 0 ? eligibility.Minutes : 30;
        var endUtc = startUtc.AddMinutes(duration);
        if (dentist != null && service != null && model.PreferredStart > ClinicTime.Now)
        {
            var dentistBusy = await _context.citas.AnyAsync(c => c.id_odontologo == model.DentistId &&
                c.estado != "CANCELADA" && c.estado != "NO ASISTIÓ" && startUtc < c.fecha_hora_fin && c.fecha_hora_inicio < endUtc);
            var patientBusy = await _context.citas.AnyAsync(c => c.id_paciente == model.PatientId &&
                c.estado != "CANCELADA" && c.estado != "NO ASISTIÓ" && startUtc < c.fecha_hora_fin && c.fecha_hora_inicio < endUtc);
            var blocked = await _context.bloqueos_agenda.AnyAsync(b => (b.id_odontologo == null || b.id_odontologo == model.DentistId) &&
                startUtc < b.fecha_fin && b.fecha_inicio < endUtc);
            if (dentistBusy || patientBusy || blocked)
                ModelState.AddModelError(nameof(model.PreferredStart), "Ese horario no está disponible. Prueba otra hora; la cita quedará pendiente de confirmación de recepción.");
        }

        if (!ModelState.IsValid)
        {
            await LoadAppointmentOptionsAsync(model, userId.Value);
            return View(model);
        }

        var guardian = await _context.responsables.FirstOrDefaultAsync(r => r.id_usuario == userId.Value);
        _context.citas.Add(new cita
        {
            id_paciente = patient.id_paciente,
            id_odontologo = dentist!.id_odontologo,
            id_servicio = service!.id_servicio,
            id_responsable_reserva = guardian?.id_responsable,
            fecha_hora_inicio = startUtc,
            fecha_hora_fin = endUtc,
            // Keep the source aligned with the database CHECK constraint and the entity default.
            origen = "WEB",
            estado = "PENDIENTE",
            creado_en = DateTime.UtcNow,
            actualizado_en = DateTime.UtcNow
        });
        try { await _context.SaveChangesAsync(HttpContext.RequestAborted); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23P01" })
        {
            ModelState.AddModelError(nameof(model.PreferredStart), "Ese horario acaba de ocuparse. Selecciona otra hora.");
            await LoadAppointmentOptionsAsync(model, userId.Value);
            return View(model);
        }
        TempData["Success"] = "Tu solicitud fue enviada. La cita está pendiente y recepción debe confirmarla.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> AddDependent()
    {
        ViewBag.HasGuardianProfile = await GetGuardianAsync() != null;
        return View(new AddDependentViewModel { FechaNacimiento = ClinicTime.Now.Date.AddYears(-10) });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddDependent(AddDependentViewModel model)
    {
        model.Nombres = (model.Nombres ?? string.Empty).Trim();
        model.Apellidos = (model.Apellidos ?? string.Empty).Trim();
        model.Documento = (model.Documento ?? string.Empty).Trim();
        var age = model.FechaNacimiento == default ? 0 : CalculateAge(model.FechaNacimiento.Date);
        if (model.FechaNacimiento == default || model.FechaNacimiento.Date > ClinicTime.Now.Date || age >= 18)
            ModelState.AddModelError(nameof(model.FechaNacimiento), "El dependiente debe ser menor de 18 años y tener una fecha válida.");
        if (!new[] { "Padre", "Madre", "Tutor Legal", "Otro" }.Contains(model.Parentesco))
            ModelState.AddModelError(nameof(model.Parentesco), "Selecciona el parentesco.");
        if (!model.Consentimiento) ModelState.AddModelError(nameof(model.Consentimiento), "Confirma que autorizas el registro del menor.");
        if (model.Documento.Length > 0 && await _context.pacientes.AnyAsync(p => p.documento == model.Documento))
            ModelState.AddModelError(nameof(model.Documento), "Ya existe un paciente con ese documento.");

        var userId = await CurrentUserIdAsync();
        if (userId == null) return Challenge();
        var guardian = await _context.responsables.FirstOrDefaultAsync(r => r.id_usuario == userId.Value);
        if (guardian == null)
        {
            model.ResponsableNombres = model.ResponsableNombres?.Trim();
            model.ResponsableApellidos = model.ResponsableApellidos?.Trim();
            model.ResponsableDocumento = model.ResponsableDocumento?.Trim();
            model.ResponsableTelefono = model.ResponsableTelefono?.Trim();
            if (string.IsNullOrWhiteSpace(model.ResponsableNombres)) ModelState.AddModelError(nameof(model.ResponsableNombres), "Indica tus nombres como responsable.");
            if (string.IsNullOrWhiteSpace(model.ResponsableApellidos)) ModelState.AddModelError(nameof(model.ResponsableApellidos), "Indica tus apellidos.");
            if (string.IsNullOrWhiteSpace(model.ResponsableDocumento)) ModelState.AddModelError(nameof(model.ResponsableDocumento), "Indica tu documento.");
            if (string.IsNullOrWhiteSpace(model.ResponsableTelefono)) ModelState.AddModelError(nameof(model.ResponsableTelefono), "Indica un teléfono de contacto.");
        }
        if (!ModelState.IsValid)
        {
            ViewBag.HasGuardianProfile = guardian != null;
            return View(model);
        }

        var user = await _context.usuarios.SingleAsync(u => u.id_usuario == userId.Value);
        if (guardian == null)
        {
            guardian = await _context.responsables.FirstOrDefaultAsync(r => r.documento == model.ResponsableDocumento);
            if (guardian == null)
            {
                guardian = new responsable
                {
                    id_usuario = user.id_usuario,
                    nombres = model.ResponsableNombres!,
                    apellidos = model.ResponsableApellidos!,
                    documento = model.ResponsableDocumento!,
                    telefono = model.ResponsableTelefono!,
                    email = user.email
                };
                _context.responsables.Add(guardian);
            }
            else
            {
                if (guardian.id_usuario != null && guardian.id_usuario != user.id_usuario)
                {
                    ModelState.AddModelError(nameof(model.ResponsableDocumento), "Ese documento ya está asociado a otro perfil responsable. Contacta a recepción.");
                    ViewBag.HasGuardianProfile = false;
                    return View(model);
                }
                guardian.id_usuario = user.id_usuario;
                guardian.nombres = model.ResponsableNombres!;
                guardian.apellidos = model.ResponsableApellidos!;
                guardian.telefono = model.ResponsableTelefono!;
                guardian.email = user.email;
            }
        }
        var dependent = new paciente
        {
            id_usuario = null,
            nombres = model.Nombres,
            apellidos = model.Apellidos,
            documento = model.Documento,
            fecha_nacimiento = DateTime.SpecifyKind(model.FechaNacimiento.Date, DateTimeKind.Utc),
            telefono = model.Telefono?.Trim(),
            email = null,
            direccion = model.Direccion?.Trim(),
            es_menor = true,
            creado_en = DateTime.UtcNow
        };
        _context.pacientes.Add(dependent);
        _context.paciente_responsables.Add(new paciente_responsable
        {
            paciente_navigation = dependent,
            responsable_navigation = guardian,
            parentesco = model.Parentesco,
            consentimiento_firmado = true,
            es_principal = true
        });
        _context.historias_clinicas.Add(new historia_clinica { paciente_navigation = dependent, activo = true, creado_en = DateTime.UtcNow });
        await _context.SaveChangesAsync(HttpContext.RequestAborted);
        TempData["Success"] = "El menor quedó agregado a tu grupo familiar.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateNotifications(int patientId, bool whatsapp, string? phone)
    {
        var userId = await CurrentUserIdAsync();
        if (userId == null) return Challenge();
        var patient = await RelatedPatientsQuery(userId.Value).FirstOrDefaultAsync(p => p.id_paciente == patientId);
        if (patient == null) return Forbid();
        phone = phone?.Trim();
        var digits = new string((phone ?? "").Where(char.IsDigit).ToArray());
        if (whatsapp && (digits.Length < 8 || digits.Length > 15))
        {
            TempData["Error"] = "Indica un teléfono válido para recibir avisos por WhatsApp.";
            return RedirectToAction(nameof(Index));
        }
        if (AppointmentEligibility.IsMinor(patient.fecha_nacimiento, ClinicTime.Now.Date))
        {
            var guardian = await _context.responsables.FirstOrDefaultAsync(r => r.id_usuario == userId.Value &&
                _context.paciente_responsables.Any(link => link.id_paciente == patientId && link.id_responsable == r.id_responsable));
            if (guardian == null)
            {
                TempData["Error"] = "Recepción debe vincular al responsable antes de activar WhatsApp.";
                return RedirectToAction(nameof(Index));
            }
            if (!string.IsNullOrWhiteSpace(phone)) guardian.telefono = phone;
        }
        else if (!string.IsNullOrWhiteSpace(phone)) patient.telefono = phone;
        patient.notificaciones_whatsapp = whatsapp;
        await _context.SaveChangesAsync();
        TempData["Success"] = "Preferencias de avisos guardadas.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadFile(int patientId, IFormFile? file, string categoria)
    {
        var userId = await CurrentUserIdAsync();
        if (userId == null) return Challenge();
        if (!await RelatedPatientsQuery(userId.Value).AnyAsync(p => p.id_paciente == patientId)) return Forbid();
        if (file == null) TempData["Error"] = "Selecciona un archivo antes de subirlo.";
        else
        {
            try
            {
                await _files.UploadAsync(patientId, userId.Value, file, categoria, HttpContext.RequestAborted);
                TempData["Success"] = "El archivo se guardó de forma privada en la ficha.";
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo guardar un archivo del portal del paciente.");
                TempData["Error"] = ex is InvalidOperationException ? ex.Message : "No se pudo guardar el archivo. Inténtalo de nuevo.";
            }
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteFile(int patientId, int fileId)
    {
        var userId = await CurrentUserIdAsync();
        if (userId == null) return Challenge();
        if (!await RelatedPatientsQuery(userId.Value).AnyAsync(p => p.id_paciente == patientId)) return Forbid();
        try
        {
            await _files.DeleteAsync(fileId, patientId, HttpContext.RequestAborted);
            TempData["Success"] = "Archivo eliminado.";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo borrar un archivo del portal.");
            TempData["Error"] = "No se pudo eliminar el archivo.";
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task<int?> CurrentUserIdAsync() => await _files.GetUserIdAsync(User, HttpContext.RequestAborted);

    private async Task LoadAppointmentOptionsAsync(PatientAppointmentRequestViewModel model, int userId)
    {
        var patientOptions = await RelatedPatientsQuery(userId).OrderBy(p => p.apellidos).ThenBy(p => p.nombres)
            .Select(p => new { p.id_paciente, p.apellidos, p.nombres }).ToListAsync();
        model.Patients = patientOptions.Select(p => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
            { Value = p.id_paciente.ToString(), Text = p.apellidos + ", " + p.nombres, Selected = p.id_paciente == model.PatientId }).ToList();
        var dentistOptions = await _context.odontologos.Where(o => o.activo).OrderBy(o => o.apellidos)
            .Select(o => new { o.id_odontologo, o.apellidos, o.nombres }).ToListAsync();
        model.Dentists = dentistOptions.Select(o => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
            { Value = o.id_odontologo.ToString(), Text = "Dr(a). " + o.apellidos + ", " + o.nombres, Selected = o.id_odontologo == model.DentistId }).ToList();
        var serviceOptions = await _context.servicios.Where(s => s.activo).OrderBy(s => s.nombre)
            .Select(s => new { s.id_servicio, s.nombre }).ToListAsync();
        model.Services = serviceOptions.Select(s => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
            { Value = s.id_servicio.ToString(), Text = s.nombre, Selected = s.id_servicio == model.ServiceId }).ToList();
    }

    private IQueryable<paciente> RelatedPatientsQuery(int userId) => _context.pacientes.Where(p =>
        p.id_usuario == userId || _context.paciente_responsables.Any(pr => pr.id_paciente == p.id_paciente &&
            pr.responsable_navigation != null && pr.responsable_navigation.id_usuario == userId));

    private async Task<responsable?> GetGuardianAsync()
    {
        var userId = await CurrentUserIdAsync();
        return userId == null ? null : await _context.responsables.FirstOrDefaultAsync(r => r.id_usuario == userId.Value);
    }

    private static int CalculateAge(DateTime birthDate)
    {
        var today = ClinicTime.Now.Date;
        var age = today.Year - birthDate.Year;
        if (birthDate.Date > today.AddYears(-age)) age--;
        return age;
    }
}
