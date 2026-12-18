using Microsoft.AspNetCore.Mvc;
using ClinicaDental.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Globalization;
using System.Text;
using ClinicaDental.Models.Entities;

namespace ClinicaDental.Controllers
{
    public class AdminController : Controller
    {
        private readonly ClinicaDbContext _context;
        private readonly SupabaseAuthService _auth;
        private readonly ILogger<AdminController> _logger;

        public AdminController(ClinicaDbContext context, SupabaseAuthService auth, ILogger<AdminController> logger)
        {
            _context = context;
            _auth = auth;
            _logger = logger;
        }

    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> Index()
        {
        ViewBag.Roles = await _context.roles.OrderBy(r => r.nombre).ToListAsync();
        var users = await _context.usuarios.Include(u => u.rol_navigation).OrderBy(u => u.username).ToListAsync();
        ViewBag.Pacientes = await _context.pacientes.Where(p => p.id_usuario != null).ToDictionaryAsync(p => p.id_usuario!.Value);
        return View(users);
        }

    [HttpPost, Authorize(Roles = "Administrador"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeRole(int id, int roleId)
    {
        var user = await _context.usuarios.Include(u => u.rol_navigation).FirstOrDefaultAsync(u => u.id_usuario == id);
        var role = await _context.roles.FindAsync(roleId);
        if (user == null || role == null) return NotFound();
        var currentAuthId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (user.auth_id.HasValue && user.auth_id.Value.ToString() == currentAuthId && role.nombre != "Administrador")
        {
            TempData["Error"] = "No puedes quitarte a ti mismo el rol de administrador.";
            return RedirectToAction(nameof(Index));
        }
        var existingDentist = await _context.odontologos.FirstOrDefaultAsync(o => o.id_usuario == user.id_usuario);
        user.id_rol = roleId;
        if (IsOdontologoRole(role.nombre))
        {
            if (existingDentist != null)
            {
                existingDentist.activo = true;
            }
        }
        else if (existingDentist != null)
        {
            // Keep historical appointments and consultations, but remove this user from
            // the active professional list after changing them to a non-clinical role.
            existingDentist.activo = false;
        }
        await _context.SaveChangesAsync();
        if (IsOdontologoRole(role.nombre))
        {
            if (existingDentist == null)
            {
                TempData["Success"] = $"Rol actualizado. Completa la ficha profesional de {user.username} para que aparezca en Odontólogos.";
                return RedirectToAction("CompleteProfile", "Odontologos", new { userId = user.id_usuario });
            }
            TempData["Success"] = $"El perfil profesional de {user.username} está activo.";
            return RedirectToAction("Index", "Odontologos");
        }
        TempData["Success"] = $"El rol de {user.username} se actualizó a {role.nombre}. El usuario deberá iniciar sesión de nuevo para aplicar el cambio.";
        return RedirectToAction(nameof(Index));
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

    [HttpPost, Authorize(Roles = "Administrador"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteUser(int id)
    {
        var user = await _context.usuarios.Include(u => u.rol_navigation)
            .FirstOrDefaultAsync(u => u.id_usuario == id);
        if (user == null)
        {
            TempData["Error"] = "El usuario ya no existe.";
            return RedirectToAction(nameof(Index));
        }

        var currentAuthId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (user.auth_id.HasValue && user.auth_id.Value.ToString() == currentAuthId)
        {
            TempData["Error"] = "No puedes eliminar tu propia cuenta de administrador.";
            return RedirectToAction(nameof(Index));
        }

        if (user.rol_navigation?.nombre == "Administrador" && user.activo &&
            await _context.usuarios.CountAsync(u => u.activo && u.rol_navigation != null && u.rol_navigation.nombre == "Administrador") <= 1)
        {
            TempData["Error"] = "No se puede eliminar al último administrador activo.";
            return RedirectToAction(nameof(Index));
        }

        if (await _context.archivos_paciente.AnyAsync(a => a.id_usuario_subida == id))
        {
            TempData["Error"] = "No se puede eliminar este usuario porque su identidad está asociada a archivos clínicos. Desactívalo para conservar el historial de carga.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            if (user.auth_id.HasValue)
                await _auth.DeleteUserAsync(user.auth_id.Value, HttpContext.RequestAborted);

            _context.usuarios.Remove(user);
            await _context.SaveChangesAsync(HttpContext.RequestAborted);
            TempData["Success"] = $"Se eliminó el usuario {user.username}. Los registros clínicos e históricos asociados se conservaron.";
        }
        catch (SupabaseAuthException ex)
        {
            _logger.LogWarning("No se pudo eliminar la cuenta Auth del usuario {UserId} (HTTP {StatusCode}).", id, ex.StatusCode);
            TempData["Error"] = ex.Message;
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "La base de datos impidió eliminar el perfil de usuario {UserId}.", id);
            TempData["Error"] = "No se pudo eliminar el perfil porque aún tiene registros vinculados. Se conservaron los datos clínicos; puedes desactivar el usuario.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo eliminar el usuario {UserId}.", id);
            TempData["Error"] = "No se pudo completar la eliminación. Revisa la configuración de Supabase y vuelve a intentarlo.";
        }

        return RedirectToAction(nameof(Index));
    }
    }
}
