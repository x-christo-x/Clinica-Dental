using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ClinicaDental.Services;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace ClinicaDental.Controllers
{
    [Authorize(Roles = "Odontologo,Administrador")]
    public class ConsultasController : Controller
    {
        private readonly ClinicaDbContext _context;

        public ConsultasController(ClinicaDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var scope = await GetDentistScopeAsync();
            var query = _context.consultas
                .Include(c => c.cita_navigation)
                .Include(c => c.odontologo_navigation)
                .Include(c => c.historia_clinica_navigation!)
                    .ThenInclude(h => h.paciente_navigation).AsQueryable();
            if (scope.Restricted) query = query.Where(c => c.id_odontologo == scope.DentistId);
            var list = await query.OrderByDescending(c => c.fecha_atencion).ToListAsync();

            return View(list);
        }

        public async Task<IActionResult> Details(int id)
        {
            var scope = await GetDentistScopeAsync();
            var consultaQuery = _context.consultas
                .Include(c => c.cita_navigation)
                .Include(c => c.odontologo_navigation)
                .Include(c => c.historia_clinica_navigation!)
                    .ThenInclude(h => h.paciente_navigation).Where(c => c.id_consulta == id);
            if (scope.Restricted) consultaQuery = consultaQuery.Where(c => c.id_odontologo == scope.DentistId);
            var consulta = await consultaQuery.FirstOrDefaultAsync();

            if (consulta == null) return NotFound();

            ViewBag.Diagnosticos = await _context.diagnosticos
                .Where(d => d.id_consulta == id)
                .ToListAsync();

            ViewBag.Odontograma = await _context.odontogramas_registro
                .Where(o => o.id_consulta == id)
                .OrderByDescending(o => o.fecha_registro)
                .ToListAsync();

            var historyEntries = await _context.odontogramas_registro
                .Where(o => o.id_historia_clinica == consulta.id_historia_clinica)
                .OrderByDescending(o => o.fecha_registro).ToListAsync();
            ViewBag.OdontogramaActual = historyEntries
                .GroupBy(o => $"{o.tipo_denticion}-{o.pieza_fdi}")
                .ToDictionary(group => group.Key, group => group.First());
            var patientId = consulta.historia_clinica_navigation?.paciente_navigation?.id_paciente;
            ViewBag.DientesProgramados = patientId.HasValue
                ? await _context.detalle_tratamientos
                    .Where(d => d.pieza_fdi != null && d.tratamiento_navigation != null && d.tratamiento_navigation.id_paciente == patientId.Value &&
                        (d.tratamiento_navigation.estado == "PENDIENTE" || d.tratamiento_navigation.estado == "EN PROCESO"))
                    .Select(d => d.pieza_fdi!).Distinct().ToListAsync()
                : new List<string>();

            ViewBag.Tratamiento = await _context.tratamientos
                .FirstOrDefaultAsync(t => t.id_consulta == id);

            return View(consulta);
        }

        public async Task<IActionResult> Create(int? citaId)
        {
            var scope = await GetDentistScopeAsync();
            var model = new consulta { fecha_atencion = ClinicTime.Now };
            if (citaId.HasValue)
            {
                var citaQuery = _context.citas.Where(c => c.id_cita == citaId.Value);
                if (scope.Restricted) citaQuery = citaQuery.Where(c => c.id_odontologo == scope.DentistId);
                var cita = await citaQuery.FirstOrDefaultAsync();
                if (cita != null)
                {
                    model.id_cita = cita.id_cita;
                    model.id_odontologo = cita.id_odontologo;
                    var historia = await _context.historias_clinicas
                        .FirstOrDefaultAsync(h => h.id_paciente == cita.id_paciente);
                    if (historia != null)
                    {
                        model.id_historia_clinica = historia.id_historia_clinica;
                    }
                }
            }

            await LoadDropdowns(model.id_cita, model.id_historia_clinica, model.id_odontologo);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(consulta model)
        {
            var scope = await GetDentistScopeAsync();
            var cita = await _context.citas.Include(c => c.paciente_navigation)
                .Include(c => c.odontologo_navigation).ThenInclude(o => o!.especialidad_navigation)
                .FirstOrDefaultAsync(c => c.id_cita == model.id_cita);
            if (scope.Restricted && (!scope.DentistId.HasValue || cita?.id_odontologo != scope.DentistId.Value))
                return Forbid();
            if (cita == null)
                ModelState.AddModelError(nameof(model.id_cita), "Seleccione una cita válida.");
            else
            {
                model.id_odontologo = cita.id_odontologo;
                if (cita.paciente_navigation != null &&
                    AppointmentEligibility.IsPediatric(cita.odontologo_navigation?.especialidad_navigation?.nombre) &&
                    !AppointmentEligibility.IsMinor(cita.paciente_navigation.fecha_nacimiento, ClinicTime.FromUtc(cita.fecha_hora_inicio).Date))
                    ModelState.AddModelError(nameof(model.id_cita), "Odontopediatría atiende únicamente a menores de 18 años.");
                if (cita.paciente_navigation != null &&
                    AppointmentEligibility.IsMinor(cita.paciente_navigation.fecha_nacimiento, ClinicTime.FromUtc(cita.fecha_hora_inicio).Date) &&
                    !AppointmentEligibility.IsPediatric(cita.odontologo_navigation?.especialidad_navigation?.nombre))
                    ModelState.AddModelError(nameof(model.id_cita), "El menor debe ser atendido por Odontopediatría.");
                if (cita.paciente_navigation != null &&
                    AppointmentEligibility.IsMinor(cita.paciente_navigation.fecha_nacimiento, ClinicTime.FromUtc(cita.fecha_hora_inicio).Date) &&
                    !AppointmentEligibility.IsPediatric(cita.odontologo_navigation?.especialidad_navigation?.nombre))
                    ModelState.AddModelError(nameof(model.id_cita), "El menor debe ser atendido por Odontopediatría.");
                if (cita.estado is "PENDIENTE" or "CANCELADA" or "NO ASISTIÓ")
                    ModelState.AddModelError(nameof(model.id_cita), "Confirma la cita antes de registrar la atención.");
                var historia = await _context.historias_clinicas.FirstOrDefaultAsync(h => h.id_paciente == cita.id_paciente && h.activo);
                if (historia == null)
                    ModelState.AddModelError(nameof(model.id_cita), "El paciente de esta cita no tiene una historia clínica activa.");
                else model.id_historia_clinica = historia.id_historia_clinica;
            }

            if (await _context.consultas.AnyAsync(c => c.id_cita == model.id_cita))
            {
                ModelState.AddModelError(nameof(model.id_cita), "Esta cita ya tiene una consulta registrada.");
            }

            if (!ModelState.IsValid)
            {
                await LoadDropdowns(model.id_cita, model.id_historia_clinica, model.id_odontologo);
                return View(model);
            }

            model.fecha_atencion = ClinicTime.ToUtc(model.fecha_atencion);
            _context.consultas.Add(model);

            // Actualizar estado de la cita a FINALIZADA si corresponde
            if (cita != null && cita.estado != "FINALIZADA")
            {
                cita.estado = "FINALIZADA";
                cita.actualizado_en = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = "Consulta clínica registrada.";
            return RedirectToAction(nameof(Details), new { id = model.id_consulta });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AgregarDiagnostico(int id_consulta, string? codigo_cie, string descripcion)
        {
            var scope = await GetDentistScopeAsync();
            var ownsConsultation = await _context.consultas.AnyAsync(c => c.id_consulta == id_consulta && (!scope.Restricted || c.id_odontologo == scope.DentistId));
            if (!ownsConsultation) return NotFound();
            if (string.IsNullOrWhiteSpace(descripcion))
            {
                TempData["Error"] = "La descripción del diagnóstico es obligatoria.";
                return RedirectToAction(nameof(Details), new { id = id_consulta });
            }
            if (descripcion.Trim().Length > 250 || (!string.IsNullOrWhiteSpace(codigo_cie) && codigo_cie.Trim().Length > 20))
            {
                TempData["Error"] = "La descripción admite hasta 250 caracteres y el código CIE hasta 20.";
                return RedirectToAction(nameof(Details), new { id = id_consulta });
            }

            _context.diagnosticos.Add(new diagnostico
            {
                id_consulta = id_consulta,
                codigo_cie = string.IsNullOrWhiteSpace(codigo_cie) ? null : codigo_cie.Trim(),
                descripcion = descripcion.Trim()
            });
            await _context.SaveChangesAsync();
            TempData["Success"] = "Diagnóstico agregado.";
            return RedirectToAction(nameof(Details), new { id = id_consulta });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AgregarOdontograma(int id_consulta, int id_historia_clinica, string tipo_denticion, string pieza_fdi, string zona_cara, string estado_pieza, string prioridad, string? observacion)
        {
            var scope = await GetDentistScopeAsync();
            var consultaQuery = _context.consultas.Where(c => c.id_consulta == id_consulta);
            if (scope.Restricted) consultaQuery = consultaQuery.Where(c => c.id_odontologo == scope.DentistId);
            var consulta = await consultaQuery.FirstOrDefaultAsync();
            if (consulta == null) return NotFound();
            if (consulta.id_historia_clinica != id_historia_clinica)
            {
                TempData["Error"] = "La historia clínica no corresponde a esta consulta.";
                return RedirectToAction(nameof(Details), new { id = id_consulta });
            }
            var permanentTeeth = new HashSet<string>("18 17 16 15 14 13 12 11 21 22 23 24 25 26 27 28 48 47 46 45 44 43 42 41 31 32 33 34 35 36 37 38".Split(' '));
            var primaryTeeth = new HashSet<string>("55 54 53 52 51 61 62 63 64 65 85 84 83 82 81 71 72 73 74 75".Split(' '));
            var validTooth = tipo_denticion == "PERMANENTE" ? permanentTeeth.Contains(pieza_fdi) : tipo_denticion == "TEMPORAL" && primaryTeeth.Contains(pieza_fdi);
            var validFaces = new[] { "GENERAL", "VESTIBULAR", "PALATINA", "LINGUAL", "MESIAL", "DISTAL", "OCLUSAL" };
            var validStates = new[] { "SANO", "CARIES", "RESTAURADO", "EN_TRATAMIENTO", "ENDODONCIA", "CORONA", "EXTRACCION", "AUSENTE", "SELLANTE" };
            var validPriorities = new[] { "RUTINA", "PROGRAMAR", "URGENTE" };
            if (!validTooth || !validFaces.Contains(zona_cara) || !validStates.Contains(estado_pieza) || !validPriorities.Contains(prioridad))
            {
                TempData["Error"] = "Revise la dentición, pieza, zona, estado y color seleccionados.";
                return RedirectToAction(nameof(Details), new { id = id_consulta });
            }
            if (estado_pieza is "SANO" or "RESTAURADO" or "SELLANTE" or "AUSENTE") prioridad = "RUTINA";
            else if (prioridad == "RUTINA") prioridad = "PROGRAMAR";
            _context.odontogramas_registro.Add(new odontograma_registro
            {
                id_consulta = id_consulta,
                id_historia_clinica = id_historia_clinica,
                tipo_denticion = tipo_denticion,
                pieza_fdi = pieza_fdi,
                zona_cara = zona_cara,
                estado_pieza = estado_pieza,
                prioridad = prioridad,
                color_hex = prioridad == "URGENTE" ? "#C74440" : prioridad == "PROGRAMAR" ? "#E9AE26" : estado_pieza == "AUSENTE" ? "#9AA6A8" : "#2E8B57",
                observacion = string.IsNullOrWhiteSpace(observacion) ? null : observacion.Trim(),
                fecha_registro = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            TempData["Success"] = $"Pieza {pieza_fdi} registrada en el odontograma.";
            return RedirectToAction(nameof(Details), new { id = id_consulta });
        }

        private async Task LoadDropdowns(int? citaId = null, int? historiaId = null, int? odontologoId = null)
        {
            var scope = await GetDentistScopeAsync();
            var nowUtc = ClinicTime.ToUtc(ClinicTime.Now);
            var citasSinConsulta = await _context.citas
            .AsNoTracking()
            .Include(c => c.paciente_navigation)
            .Where(c => c.fecha_hora_inicio <= nowUtc &&
                c.estado != "CANCELADA" && c.estado != "NO ASISTIÓ" &&
                (!scope.Restricted || c.id_odontologo == scope.DentistId) &&
                (!_context.consultas.Any(x => x.id_cita == c.id_cita) || c.id_cita == citaId))
            .OrderByDescending(c => c.fecha_hora_inicio)
            .ToListAsync();

        var citaOptions = citasSinConsulta.Select(c => new SelectListItem
        {
            Value = c.id_cita.ToString(),
            Text = $"#{c.id_cita} - {c.paciente_navigation?.apellidos} {c.paciente_navigation?.nombres} ({ClinicTime.FromUtc(c.fecha_hora_inicio):dd/MM/yyyy HH:mm})",
            Selected = c.id_cita == citaId
        }).ToList();

        ViewBag.Citas = citaOptions;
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
    }
}
