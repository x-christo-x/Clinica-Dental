using Microsoft.AspNetCore.Mvc;
using ClinicaDental.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace ClinicaDental.Controllers
{
    public class RecordatoriosController : Controller
    {
        private readonly ClinicaDbContext _context;

        public RecordatoriosController(ClinicaDbContext context)
        {
            _context = context;
        }

        [Authorize(Roles = "Administrador,Secretaria")]
        public async Task<IActionResult> Index()
        {
            var rows = await _context.recordatorios_cita.AsNoTracking()
                .Where(r => r.tipo_evento != null).OrderByDescending(r => r.id_recordatorio).Take(100).ToListAsync();
            return View(rows);
        }

        [HttpPost, Authorize(Roles = "Administrador,Secretaria"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Reintentar(int id)
        {
            var row = await _context.recordatorios_cita.FirstOrDefaultAsync(r => r.id_recordatorio == id && r.tipo_evento != null);
            if (row == null) return NotFound();
            if (row.estado != "FALLIDO")
            {
                TempData["Error"] = "Solo se pueden reintentar avisos fallidos.";
                return RedirectToAction(nameof(Index));
            }
            row.estado = "PENDIENTE";
            row.intentos = 0;
            row.ultimo_error = null;
            row.programado_para = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            TempData["Success"] = "Aviso puesto nuevamente en la cola.";
            return RedirectToAction(nameof(Index));
        }
    }
}
