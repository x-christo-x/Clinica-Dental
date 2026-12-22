using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace ClinicaDental.Controllers
{
    [Authorize(Roles = "Secretaria,Odontologo,Administrador")]
    public class PacientesController : Controller
    {
        private readonly ClinicaDbContext _context;
        private readonly PatientFilesService _patientFiles;

        public PacientesController(ClinicaDbContext context, PatientFilesService patientFiles)
        {
            _context = context;
            _patientFiles = patientFiles;
        }

        public async Task<IActionResult> Index(string? buscar)
        {
            var query = _context.pacientes.AsQueryable();
            var scope = await GetDentistScopeAsync();
            if (scope.Restricted)
                query = query.Where(p => _context.citas.Any(c => c.id_paciente == p.id_paciente && c.id_odontologo == scope.DentistId));

            if (!string.IsNullOrWhiteSpace(buscar))
            {
                var term = buscar.Trim();
                query = query.Where(p =>
                    (p.nombres != null && EF.Functions.ILike(p.nombres, $"%{term}%")) ||
                    (p.apellidos != null && EF.Functions.ILike(p.apellidos, $"%{term}%")) ||
                    (p.documento != null && EF.Functions.ILike(p.documento, $"%{term}%")));
            }

            ViewBag.Buscar = buscar;
            var pacientes = await query.OrderBy(p => p.apellidos).ThenBy(p => p.nombres).ToListAsync();
            foreach (var patient in pacientes) patient.es_menor = CalcularEsMenor(patient.fecha_nacimiento);
            var patientIds = pacientes.Select(p => p.id_paciente).ToArray();
            // Avoid passing a captured array into the provider query. Load principal links,
            // then match them against the already materialized patient list in memory.
            var guardianLinks = patientIds.Length == 0 ? new List<paciente_responsable>()
                : (await _context.paciente_responsables
                    .Include(pr => pr.responsable_navigation)
                    .Where(pr => pr.es_principal && pr.responsable_navigation != null)
                    .ToListAsync())
                    .Where(pr => patientIds.Contains(pr.id_paciente))
                    .ToList();
            ViewBag.TutoresPrincipales = guardianLinks.GroupBy(pr => pr.id_paciente)
                .ToDictionary(group => group.Key, group => group.First().responsable_navigation!);
            return View(pacientes);
        }

        public async Task<IActionResult> Details(int id)
        {
            var scope = await GetDentistScopeAsync();
            var patientQuery = _context.pacientes.Where(p => p.id_paciente == id);
            if (scope.Restricted)
                patientQuery = patientQuery.Where(p => _context.citas.Any(c => c.id_paciente == p.id_paciente && c.id_odontologo == scope.DentistId));
            var paciente = await patientQuery.FirstOrDefaultAsync();
            if (paciente == null) return NotFound();

            ViewBag.HistoriaClinica = await _context.historias_clinicas
                .FirstOrDefaultAsync(h => h.id_paciente == id);

            ViewBag.Citas = await _context.citas
                .Include(c => c.odontologo_navigation)
                .Include(c => c.servicio_navigation)
                .Where(c => c.id_paciente == id)
                .OrderByDescending(c => c.fecha_hora_inicio)
                .Take(10)
                .ToListAsync();

            ViewBag.Tratamientos = await _context.tratamientos
                .Where(t => t.id_paciente == id)
                .OrderByDescending(t => t.creado_en)
                .ToListAsync();

            ViewBag.Tutores = await _context.paciente_responsables.Include(pr => pr.responsable_navigation)
                .Where(pr => pr.id_paciente == id).OrderByDescending(pr => pr.es_principal).ToListAsync();
            ViewBag.Archivos = await _patientFiles.ListAsync(id, HttpContext.RequestAborted);

            return View(paciente);
        }

        [Authorize(Roles = "Secretaria,Administrador")]
        public IActionResult Create()
        {
            return View(new paciente { fecha_nacimiento = DateTime.Today.AddYears(-25) });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Secretaria,Administrador")]
        public async Task<IActionResult> Create(paciente model)
        {
            if (model.fecha_nacimiento == default || model.fecha_nacimiento.Date > ClinicTime.Now.Date)
            {
                ModelState.AddModelError(nameof(model.fecha_nacimiento), "Indique una fecha de nacimiento válida, no futura.");
            }
            if (model.fecha_nacimiento == default)
                ModelState.AddModelError(nameof(model.fecha_nacimiento), "Indique la fecha de nacimiento.");

            if (!string.IsNullOrWhiteSpace(model.documento) && await _context.pacientes.AnyAsync(p => p.documento == model.documento.Trim()))
            {
                ModelState.AddModelError(nameof(model.documento), "Ya existe un paciente registrado con este documento.");
            }
            model.es_menor = CalcularEsMenor(model.fecha_nacimiento);
            ValidateGuardian(model);

            if (!ModelState.IsValid) return View(model);

            model.documento = model.documento.Trim();
            model.fecha_nacimiento = DateTime.SpecifyKind(model.fecha_nacimiento.Date, DateTimeKind.Utc);
            model.creado_en = DateTime.UtcNow;

            var strategy = _context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();
                _context.pacientes.Add(model);
                await _context.SaveChangesAsync();
                if (model.es_menor) await SaveGuardianAsync(model);
                _context.historias_clinicas.Add(new historia_clinica
                {
                    id_paciente = model.id_paciente, activo = true, creado_en = DateTime.UtcNow
                });
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            });

            TempData["Success"] = "Paciente e historia clínica registrados correctamente.";
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Secretaria,Administrador")]
        public async Task<IActionResult> Edit(int id)
        {
            var paciente = await _context.pacientes.FindAsync(id);
            if (paciente == null) return NotFound();
            await LoadGuardianFieldsAsync(paciente);
            return View(paciente);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Secretaria,Administrador")]
        public async Task<IActionResult> Edit(int id, paciente model)
        {
            if (id != model.id_paciente) return BadRequest();

            if (model.fecha_nacimiento == default || model.fecha_nacimiento.Date > ClinicTime.Now.Date)
            {
                ModelState.AddModelError(nameof(model.fecha_nacimiento), "Indique una fecha de nacimiento válida, no futura.");
            }
            if (model.fecha_nacimiento == default)
                ModelState.AddModelError(nameof(model.fecha_nacimiento), "Indique la fecha de nacimiento.");

            if (!string.IsNullOrWhiteSpace(model.documento) && await _context.pacientes.AnyAsync(p => p.documento == model.documento.Trim() && p.id_paciente != id))
            {
                ModelState.AddModelError(nameof(model.documento), "Otro paciente ya usa este documento.");
            }
            model.es_menor = CalcularEsMenor(model.fecha_nacimiento);
            ValidateGuardian(model);

            if (!ModelState.IsValid) return View(model);

            var existing = await _context.pacientes.FindAsync(id);
            if (existing == null) return NotFound();

            existing.nombres = model.nombres;
            existing.apellidos = model.apellidos;
            existing.documento = model.documento.Trim();
            existing.fecha_nacimiento = DateTime.SpecifyKind(model.fecha_nacimiento.Date, DateTimeKind.Utc);
            existing.telefono = model.telefono;
            existing.email = model.email;
            existing.direccion = model.direccion;
            existing.es_menor = model.es_menor;

            if (model.es_menor) await SaveGuardianAsync(model);

            await _context.SaveChangesAsync();
            TempData["Success"] = "Datos del paciente actualizados.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Secretaria,Administrador")]
        public async Task<IActionResult> UploadFile(int id, IFormFile? file, string categoria)
        {
            if (file == null) { TempData["Error"] = "Selecciona un archivo antes de subirlo."; return RedirectToAction(nameof(Details), new { id }); }
            try
            {
                var userId = await _patientFiles.GetUserIdAsync(User, HttpContext.RequestAborted);
                if (userId == null) return Challenge();
                await _patientFiles.UploadAsync(id, userId.Value, file, categoria, HttpContext.RequestAborted);
                TempData["Success"] = "El archivo clínico se guardó de forma privada.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex is InvalidOperationException or KeyNotFoundException ? ex.Message : "No se pudo guardar el archivo. Inténtalo de nuevo.";
            }
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Secretaria,Administrador")]
        public async Task<IActionResult> DeleteFile(int id, int patientId)
        {
            try
            {
                await _patientFiles.DeleteAsync(id, patientId, HttpContext.RequestAborted);
                TempData["Success"] = "Archivo eliminado.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex is KeyNotFoundException ? ex.Message : "No se pudo eliminar el archivo.";
            }
            return RedirectToAction(nameof(Details), new { id = patientId });
        }

        private void ValidateGuardian(paciente model)
        {
            if (!model.es_menor) return;
            model.tutor_nombres = model.tutor_nombres?.Trim();
            model.tutor_apellidos = model.tutor_apellidos?.Trim();
            model.tutor_documento = model.tutor_documento?.Trim();
            model.tutor_telefono = model.tutor_telefono?.Trim();
            if (string.IsNullOrWhiteSpace(model.tutor_nombres)) ModelState.AddModelError(nameof(model.tutor_nombres), "Indica el nombre del padre, madre o tutor.");
            if (string.IsNullOrWhiteSpace(model.tutor_apellidos)) ModelState.AddModelError(nameof(model.tutor_apellidos), "Indica los apellidos del responsable.");
            if (string.IsNullOrWhiteSpace(model.tutor_documento)) ModelState.AddModelError(nameof(model.tutor_documento), "Indica el documento del responsable.");
            if (string.IsNullOrWhiteSpace(model.tutor_telefono)) ModelState.AddModelError(nameof(model.tutor_telefono), "Indica un teléfono de contacto.");
            if (model.tutor_parentesco is not ("Padre" or "Madre" or "Tutor Legal" or "Otro")) ModelState.AddModelError(nameof(model.tutor_parentesco), "Selecciona el parentesco del responsable.");
            if (!model.tutor_consentimiento) ModelState.AddModelError(nameof(model.tutor_consentimiento), "Registra la autorización de la persona responsable.");
        }

        private async Task SaveGuardianAsync(paciente model)
        {
            var association = await _context.paciente_responsables.Include(pr => pr.responsable_navigation)
                .FirstOrDefaultAsync(pr => pr.id_paciente == model.id_paciente && pr.es_principal);
            var guardian = await _context.responsables.FirstOrDefaultAsync(r => r.documento == model.tutor_documento);
            if (guardian == null && association?.responsable_navigation is { } existingGuardian)
            {
                guardian = existingGuardian;
                guardian.documento = model.tutor_documento!;
                guardian.nombres = model.tutor_nombres!;
                guardian.apellidos = model.tutor_apellidos!;
                guardian.telefono = model.tutor_telefono!;
                guardian.email = model.tutor_email;
            }
            else if (guardian == null)
            {
                guardian = new responsable
                {
                    nombres = model.tutor_nombres!, apellidos = model.tutor_apellidos!, documento = model.tutor_documento!,
                    telefono = model.tutor_telefono!, email = model.tutor_email
                };
                _context.responsables.Add(guardian);
                await _context.SaveChangesAsync();
            }
            else if (association?.responsable_navigation?.id_responsable == guardian.id_responsable)
            {
                guardian.nombres = model.tutor_nombres!;
                guardian.apellidos = model.tutor_apellidos!;
                guardian.telefono = model.tutor_telefono!;
                guardian.email = model.tutor_email;
            }

            if (association == null)
            {
                association = new paciente_responsable { id_paciente = model.id_paciente, id_responsable = guardian.id_responsable, es_principal = true };
                _context.paciente_responsables.Add(association);
            }
            else association.id_responsable = guardian.id_responsable;
            association.parentesco = model.tutor_parentesco!;
            association.consentimiento_firmado = model.tutor_consentimiento;
            association.es_principal = true;
            await _context.SaveChangesAsync();
        }

        private async Task LoadGuardianFieldsAsync(paciente model)
        {
            var association = await _context.paciente_responsables.Include(pr => pr.responsable_navigation)
                .FirstOrDefaultAsync(pr => pr.id_paciente == model.id_paciente && pr.es_principal);
            if (association?.responsable_navigation is not { } guardian) return;
            model.tutor_nombres = guardian.nombres;
            model.tutor_apellidos = guardian.apellidos;
            model.tutor_documento = guardian.documento;
            model.tutor_telefono = guardian.telefono;
            model.tutor_email = guardian.email;
            model.tutor_parentesco = association.parentesco;
            model.tutor_consentimiento = association.consentimiento_firmado;
        }

        [Authorize(Roles = "Secretaria,Administrador")]
        public async Task<IActionResult> Delete(int id)
        {
            var paciente = await _context.pacientes.FindAsync(id);
            if (paciente == null) return NotFound();
            return View(paciente);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Secretaria,Administrador")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var paciente = await _context.pacientes.FindAsync(id);
            if (paciente != null)
            {
                var historia = await _context.historias_clinicas.FirstOrDefaultAsync(h => h.id_paciente == id);
                var hasClinicalRecords = await _context.citas.AnyAsync(c => c.id_paciente == id) ||
                    await _context.tratamientos.AnyAsync(t => t.id_paciente == id) ||
                    (historia != null && (await _context.odontogramas_registro.AnyAsync(o => o.id_historia_clinica == historia.id_historia_clinica) ||
                        !string.IsNullOrWhiteSpace(historia.antecedentes_medicos) || !string.IsNullOrWhiteSpace(historia.alergias) ||
                        !string.IsNullOrWhiteSpace(historia.medicamentos_actuales) || !string.IsNullOrWhiteSpace(historia.antecedentes_odont)));
                if (hasClinicalRecords)
                {
                    TempData["Error"] = "No se puede eliminar al paciente porque tiene historia clínica, citas o tratamientos registrados.";
                    return RedirectToAction(nameof(Details), new { id });
                }
                if (historia != null) _context.historias_clinicas.Remove(historia);
                _context.pacientes.Remove(paciente);
                try { await _context.SaveChangesAsync(); }
                catch (DbUpdateException ex) when (ClinicaDental.Services.DatabaseWriteFeedback.DescribeConstraint(ex) is string message)
                {
                    TempData["Error"] = message;
                    return RedirectToAction(nameof(Details), new { id });
                }
                TempData["Success"] = "Paciente eliminado.";
            }
            return RedirectToAction(nameof(Index));
        }

        private static bool CalcularEsMenor(DateTime nacimiento)
        {
            var hoy = ClinicTime.Now.Date;
            var edad = hoy.Year - nacimiento.Year;
            if (nacimiento.Date > hoy.AddYears(-edad)) edad--;
            return edad < 18;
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
