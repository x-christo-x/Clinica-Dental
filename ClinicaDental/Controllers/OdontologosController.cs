using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using System.Globalization;
using System.Text;

namespace ClinicaDental.Controllers
{
    public class OdontologosController : Controller
    {
        private readonly ClinicaDbContext _context;

        public OdontologosController(ClinicaDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var list = await _context.odontologos
                .Include(o => o.especialidad_navigation)
                .OrderBy(o => o.apellidos)
                .ToListAsync();
            return View(list);
        }

        public async Task<IActionResult> Details(int id)
        {
            var odontologo = await _context.odontologos
                .Include(o => o.especialidad_navigation)
                .FirstOrDefaultAsync(o => o.id_odontologo == id);
            if (odontologo == null) return NotFound();

            ViewBag.Horarios = await _context.horarios
                .Where(h => h.id_odontologo == id)
                .OrderBy(h => h.dia_semana)
                .ThenBy(h => h.hora_inicio)
                .ToListAsync();

            return View(odontologo);
        }

        public async Task<IActionResult> Create()
        {
            await LoadEspecialidades();
            return View(new odontologo { activo = true });
        }

        [HttpGet, Authorize(Roles = "Administrador")]
        public async Task<IActionResult> CompleteProfile(int userId)
        {
            var user = await _context.usuarios.Include(u => u.rol_navigation)
                .FirstOrDefaultAsync(u => u.id_usuario == userId);
            if (user == null || !IsOdontologoRole(user.rol_navigation?.nombre))
                return NotFound();
            var existing = await _context.odontologos.FirstOrDefaultAsync(o => o.id_usuario == userId);
            if (existing != null) return RedirectToAction(nameof(Edit), new { id = existing.id_odontologo });

            var patient = await _context.pacientes.FirstOrDefaultAsync(p => p.id_usuario == userId);
            var model = new odontologo
            {
                id_usuario = userId,
                nombres = patient?.nombres ?? user.username,
                apellidos = patient?.apellidos ?? string.Empty,
                telefono = patient?.telefono,
                activo = true
            };
            ViewBag.UsuarioNombre = user.username;
            ViewBag.UsuarioEmail = user.email;
            await LoadEspecialidades();
            return View("CompleteProfile", model);
        }

        [HttpPost, Authorize(Roles = "Administrador"), ValidateAntiForgeryToken]
        public async Task<IActionResult> CompleteProfile(odontologo model)
        {
            var user = await _context.usuarios.Include(u => u.rol_navigation)
                .FirstOrDefaultAsync(u => u.id_usuario == model.id_usuario);
            if (user == null || !IsOdontologoRole(user.rol_navigation?.nombre))
                return NotFound();
            if (await _context.odontologos.AnyAsync(o => o.id_usuario == model.id_usuario))
            {
                TempData["Error"] = "Este usuario ya tiene una ficha profesional.";
                return RedirectToAction(nameof(Index));
            }
            model.nombres = (model.nombres ?? string.Empty).Trim();
            model.apellidos = (model.apellidos ?? string.Empty).Trim();
            model.matricula = (model.matricula ?? string.Empty).Trim();
            if (await _context.odontologos.AnyAsync(o => o.matricula == model.matricula))
                ModelState.AddModelError(nameof(model.matricula), "La matrícula ya está registrada.");
            if (!await _context.especialidades.AnyAsync(e => e.id_especialidad == model.id_especialidad))
                ModelState.AddModelError(nameof(model.id_especialidad), "Selecciona una especialidad válida.");
            if (!ModelState.IsValid)
            {
                ViewBag.UsuarioNombre = user.username;
                ViewBag.UsuarioEmail = user.email;
                await LoadEspecialidades(model.id_especialidad);
                return View("CompleteProfile", model);
            }

            model.id_odontologo = 0;
            model.activo = true;
            _context.odontologos.Add(model);
            await _context.SaveChangesAsync();
            TempData["Success"] = $"La ficha profesional de {model.nombres} {model.apellidos} está lista y aparece en el listado de odontólogos.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(odontologo model)
        {
            if (await _context.odontologos.AnyAsync(o => o.matricula == model.matricula))
            {
                ModelState.AddModelError(nameof(model.matricula), "La matrícula ya existe.");
            }
            if (!ModelState.IsValid)
            {
                await LoadEspecialidades(model.id_especialidad);
                return View(model);
            }

            _context.odontologos.Add(model);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Odontólogo registrado.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int id)
        {
            var item = await _context.odontologos.FindAsync(id);
            if (item == null) return NotFound();
            await LoadEspecialidades(item.id_especialidad);
            return View(item);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, odontologo model)
        {
            if (id != model.id_odontologo) return BadRequest();
            if (await _context.odontologos.AnyAsync(o => o.matricula == model.matricula && o.id_odontologo != id))
                ModelState.AddModelError(nameof(model.matricula), "La matrícula ya está registrada.");
            if (!ModelState.IsValid)
            {
                await LoadEspecialidades(model.id_especialidad);
                return View(model);
            }

            var item = await _context.odontologos.FindAsync(id);
            if (item == null) return NotFound();
            item.id_especialidad = model.id_especialidad;
            item.nombres = model.nombres.Trim();
            item.apellidos = model.apellidos.Trim();
            item.matricula = model.matricula.Trim();
            item.telefono = model.telefono;
            item.biografia = model.biografia;
            item.activo = model.activo;
            await _context.SaveChangesAsync();
            TempData["Success"] = "Odontólogo actualizado.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Delete(int id)
        {
            var item = await _context.odontologos
                .Include(o => o.especialidad_navigation)
                .FirstOrDefaultAsync(o => o.id_odontologo == id);
            if (item == null) return NotFound();
            return View(item);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var item = await _context.odontologos.FindAsync(id);
            if (item != null)
            {
                if (await _context.citas.AnyAsync(c => c.id_odontologo == id) || await _context.consultas.AnyAsync(c => c.id_odontologo == id))
                {
                    item.activo = false;
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "El odontólogo se desactivó porque tiene atenciones registradas.";
                    return RedirectToAction(nameof(Index));
                }
                _context.odontologos.Remove(item);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Odontólogo eliminado.";
            }
            return RedirectToAction(nameof(Index));
        }

        private async Task LoadEspecialidades(int? selectedId = null)
        {
            var especialidades = await _context.especialidades.OrderBy(e => e.nombre).ToListAsync();
            ViewBag.Especialidades = new SelectList(especialidades, "id_especialidad", "nombre", selectedId);
        }

        private static bool IsOdontologoRole(string? roleName)
        {
            if (string.IsNullOrWhiteSpace(roleName)) return false;
            var normalized = roleName.Normalize(NormalizationForm.FormD);
            var withoutDiacritics = new string(normalized
                .Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                .ToArray());
            return string.Equals(withoutDiacritics, "Odontologo", StringComparison.OrdinalIgnoreCase);
        }
    }
}
