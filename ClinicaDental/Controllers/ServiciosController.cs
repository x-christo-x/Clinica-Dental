using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;

namespace ClinicaDental.Controllers
{
    [Authorize(Roles = "Administrador")]
    public class ServiciosController : Controller
    {
        private static readonly string[] AreasValidas = { "General", "Infantil" };
        private readonly ClinicaDbContext _context;

        public ServiciosController(ClinicaDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string? buscar)
        {
            var query = _context.servicios.AsQueryable();
            if (!string.IsNullOrWhiteSpace(buscar))
            {
                var term = buscar.Trim();
                query = query.Where(s =>
                    (s.nombre != null && EF.Functions.ILike(s.nombre, $"%{term}%")) ||
                    (s.codigo != null && EF.Functions.ILike(s.codigo, $"%{term}%")) ||
                    (s.area != null && EF.Functions.ILike(s.area, $"%{term}%")));
            }
            ViewBag.Buscar = buscar;
            return View(await query.OrderBy(s => s.area).ThenBy(s => s.nombre).ToListAsync());
        }

        public IActionResult Create()
        {
            ViewBag.Areas = new SelectList(AreasValidas);
            return View(new servicio { duracion_minutos = 30, activo = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(servicio model)
        {
            if (!AreasValidas.Contains(model.area)) ModelState.AddModelError(nameof(model.area), "Seleccione un área válida.");
            if (model.duracion_minutos <= 0) ModelState.AddModelError(nameof(model.duracion_minutos), "La duración debe ser mayor a cero.");
            if (model.precio_referencial < 0) ModelState.AddModelError(nameof(model.precio_referencial), "El precio no puede ser negativo.");
            if (!string.IsNullOrWhiteSpace(model.codigo) && await _context.servicios.AnyAsync(s => s.codigo == model.codigo.Trim()))
            {
                ModelState.AddModelError(nameof(model.codigo), "El código ya está en uso.");
            }
            if (!ModelState.IsValid) { ViewBag.Areas = new SelectList(AreasValidas, model.area); return View(model); }

            model.codigo = model.codigo.Trim();
            model.nombre = model.nombre.Trim();
            model.area = model.area.Trim();
            _context.servicios.Add(model);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Servicio registrado.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int id)
        {
            var item = await _context.servicios.FindAsync(id);
            if (item == null) return NotFound();
            ViewBag.Areas = new SelectList(AreasValidas, item.area);
            return View(item);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, servicio model)
        {
            if (id != model.id_servicio) return BadRequest();
            if (!AreasValidas.Contains(model.area)) ModelState.AddModelError(nameof(model.area), "Seleccione un área válida.");
            if (model.duracion_minutos <= 0) ModelState.AddModelError(nameof(model.duracion_minutos), "La duración debe ser mayor a cero.");
            if (model.precio_referencial < 0) ModelState.AddModelError(nameof(model.precio_referencial), "El precio no puede ser negativo.");
            if (!ModelState.IsValid) { ViewBag.Areas = new SelectList(AreasValidas, model.area); return View(model); }
            if (!string.IsNullOrWhiteSpace(model.codigo) && await _context.servicios.AnyAsync(s => s.codigo == model.codigo.Trim() && s.id_servicio != id))
            {
                ModelState.AddModelError(nameof(model.codigo), "El código ya está en uso.");
                ViewBag.Areas = new SelectList(AreasValidas, model.area);
                return View(model);
            }

            var item = await _context.servicios.FindAsync(id);
            if (item == null) return NotFound();
            item.codigo = model.codigo.Trim();
            item.nombre = model.nombre.Trim();
            item.area = model.area.Trim();
            item.duracion_minutos = model.duracion_minutos;
            item.precio_referencial = model.precio_referencial;
            item.activo = model.activo;
            await _context.SaveChangesAsync();
            TempData["Success"] = "Servicio actualizado.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Delete(int id)
        {
            var item = await _context.servicios.FindAsync(id);
            if (item == null) return NotFound();
            return View(item);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var item = await _context.servicios.FindAsync(id);
            if (item != null)
            {
                if (await _context.citas.AnyAsync(c => c.id_servicio == id) || await _context.detalle_tratamientos.AnyAsync(d => d.id_servicio == id))
                {
                    item.activo = false;
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "El servicio se desactivó porque tiene registros asociados.";
                    return RedirectToAction(nameof(Index));
                }
                _context.servicios.Remove(item);
                try { await _context.SaveChangesAsync(); }
                catch (DbUpdateException ex) when (ClinicaDental.Services.DatabaseWriteFeedback.DescribeConstraint(ex) is string message)
                {
                    TempData["Error"] = message;
                    return RedirectToAction(nameof(Index));
                }
                TempData["Success"] = "Servicio eliminado.";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
