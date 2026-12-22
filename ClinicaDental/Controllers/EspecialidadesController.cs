using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;

namespace ClinicaDental.Controllers
{
    [Authorize(Roles = "Administrador")]
    public class EspecialidadesController : Controller
    {
        private readonly ClinicaDbContext _context;

        public EspecialidadesController(ClinicaDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var list = await _context.especialidades.OrderBy(e => e.nombre).ToListAsync();
            return View(list);
        }

        public IActionResult Create() => View(new especialidad());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(especialidad model)
        {
            if (!string.IsNullOrWhiteSpace(model.nombre) && await _context.especialidades.AnyAsync(e => EF.Functions.ILike(e.nombre, model.nombre.Trim())))
            {
                ModelState.AddModelError(nameof(model.nombre), "Esta especialidad ya existe.");
            }
            if (!ModelState.IsValid) return View(model);

            model.nombre = model.nombre.Trim();
            _context.especialidades.Add(model);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Especialidad creada.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int id)
        {
            var item = await _context.especialidades.FindAsync(id);
            if (item == null) return NotFound();
            return View(item);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, especialidad model)
        {
            if (id != model.id_especialidad) return BadRequest();
            if (!ModelState.IsValid) return View(model);
            if (await _context.especialidades.AnyAsync(e => e.id_especialidad != id && EF.Functions.ILike(e.nombre, model.nombre.Trim())))
            {
                ModelState.AddModelError(nameof(model.nombre), "Esta especialidad ya existe.");
                return View(model);
            }
            var item = await _context.especialidades.FindAsync(id);
            if (item == null) return NotFound();
            item.nombre = model.nombre.Trim();
            item.descripcion = model.descripcion;
            await _context.SaveChangesAsync();
            TempData["Success"] = "Especialidad actualizada.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Delete(int id)
        {
            var item = await _context.especialidades.FindAsync(id);
            if (item == null) return NotFound();
            return View(item);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var item = await _context.especialidades.FindAsync(id);
            if (item != null)
            {
                if (await _context.odontologos.AnyAsync(o => o.id_especialidad == id))
                {
                    TempData["Error"] = "No se puede eliminar una especialidad que está asignada a odontólogos.";
                    return RedirectToAction(nameof(Index));
                }
                _context.especialidades.Remove(item);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Especialidad eliminada.";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
