using System.Text;
using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Microsoft.Extensions.Caching.Memory;

namespace ClinicaDental.Controllers;

[Authorize(Roles = "Administrador")]
public sealed class PortalController : Controller
{
    private readonly ClinicaDbContext _db;
    private readonly SupabaseStorageService _storage;
    private readonly ILogger<PortalController> _logger;
    private readonly IMemoryCache _cache;

    public PortalController(ClinicaDbContext db, SupabaseStorageService storage, ILogger<PortalController> logger, IMemoryCache cache)
    {
        _db = db;
        _storage = storage;
        _logger = logger;
        _cache = cache;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        List<portal_contenido> items;
        try
        {
            items = await _db.portal_contenidos.AsNoTracking()
                .Include(x => x.odontologo_navigation).ThenInclude(x => x!.especialidad_navigation)
                .Include(x => x.servicio_navigation)
                .OrderBy(x => x.tipo).ThenBy(x => x.orden).ThenBy(x => x.titulo)
                .ToListAsync(cancellationToken);
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
            _logger.LogWarning("Falta public.portal_contenido. Ejecuta Database/PortalContenido.sql en Supabase para habilitar la edición de la portada.");
            ViewBag.PortalSchemaMissing = true;
            items = [];
        }
        var specialists = await _db.odontologos.AsNoTracking().Include(x => x.especialidad_navigation)
            .Where(x => x.activo).OrderBy(x => x.nombres).ThenBy(x => x.apellidos).ToListAsync(cancellationToken);
        var services = await _db.servicios.AsNoTracking().Where(x => x.activo).OrderBy(x => x.nombre).ToListAsync(cancellationToken);

        return View(new PortalContentAdminViewModel
        {
            Items = items,
            Specialists = specialists.Select(x => new SelectListItem
            {
                Value = x.id_odontologo.ToString(),
                Text = $"{x.nombres} {x.apellidos} · {x.especialidad_navigation?.nombre ?? "Odontología"}"
            }).ToList(),
            Services = services.Select(x => new SelectListItem { Value = x.id_servicio.ToString(), Text = x.nombre }).ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Save(int? id, string tipo, int referenciaId, string? titulo, string? descripcion,
        bool visible, int orden, IFormFile? imagen, CancellationToken cancellationToken)
    {
        tipo = (tipo ?? string.Empty).Trim().ToUpperInvariant();
        if (tipo is not ("ESPECIALISTA" or "SERVICIO") || referenciaId <= 0)
        {
            TempData["Error"] = "Selecciona un profesional o servicio válido.";
            return RedirectToAction(nameof(Index));
        }
        if (orden is < 0 or > 999)
        {
            TempData["Error"] = "El orden debe estar entre 0 y 999.";
            return RedirectToAction(nameof(Index));
        }
        if ((titulo?.Trim().Length ?? 0) > 150 || (descripcion?.Trim().Length ?? 0) > 600)
        {
            TempData["Error"] = "El título admite hasta 150 caracteres y la presentación hasta 600.";
            return RedirectToAction(nameof(Index));
        }

        var specialist = tipo == "ESPECIALISTA"
            ? await _db.odontologos.Include(x => x.especialidad_navigation).FirstOrDefaultAsync(x => x.id_odontologo == referenciaId && x.activo, cancellationToken)
            : null;
        var service = tipo == "SERVICIO"
            ? await _db.servicios.FirstOrDefaultAsync(x => x.id_servicio == referenciaId && x.activo, cancellationToken)
            : null;
        if ((tipo == "ESPECIALISTA" && specialist == null) || (tipo == "SERVICIO" && service == null))
        {
            TempData["Error"] = "El profesional o servicio no existe o está inactivo.";
            return RedirectToAction(nameof(Index));
        }

        portal_contenido? item;
        if (id.HasValue)
        {
            item = await _db.portal_contenidos.FirstOrDefaultAsync(x => x.id_portal_contenido == id.Value, cancellationToken);
            if (item == null || item.tipo != tipo)
            {
                TempData["Error"] = "No se encontró el contenido del portal que intentas editar.";
                return RedirectToAction(nameof(Index));
            }
        }
        else
        {
            item = new portal_contenido { tipo = tipo, creado_en = DateTime.UtcNow };
            _db.portal_contenidos.Add(item);
        }

        var alreadyListed = await _db.portal_contenidos.AnyAsync(x => x.id_portal_contenido != (id ?? 0) && x.tipo == tipo &&
            (tipo == "ESPECIALISTA" ? x.id_odontologo == referenciaId : x.id_servicio == referenciaId), cancellationToken);
        if (alreadyListed)
        {
            TempData["Error"] = "Ese profesional o servicio ya está en el portal. Edita su ficha existente.";
            return RedirectToAction(nameof(Index));
        }

        string? newlyUploadedPath = null;
        var oldImagePath = item.imagen_storage_path;
        try
        {
            if (imagen is { Length: > 0 })
            {
                var imageData = await ValidateImageAsync(imagen, cancellationToken);
                newlyUploadedPath = $"portal/{tipo.ToLowerInvariant()}/{Guid.NewGuid():N}{imageData.Extension}";
                await using var stream = imagen.OpenReadStream();
                item.imagen_url = await _storage.UploadPublicImageAsync(newlyUploadedPath, stream, imageData.MimeType, cancellationToken);
                item.imagen_storage_path = newlyUploadedPath;
            }

            item.id_odontologo = specialist?.id_odontologo;
            item.id_servicio = service?.id_servicio;
            item.titulo = string.IsNullOrWhiteSpace(titulo)
                ? (specialist == null ? service!.nombre : $"{specialist.nombres} {specialist.apellidos}")
                : titulo.Trim();
            item.descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
            item.visible = visible;
            item.orden = orden;
            item.actualizado_en = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            _cache.Remove("public-portal-content");

            if (!string.IsNullOrWhiteSpace(oldImagePath) && oldImagePath != item.imagen_storage_path)
                await TryDeleteImageAsync(oldImagePath, cancellationToken);
            TempData["Success"] = visible ? "El contenido del portal se guardó y está visible." : "El contenido se guardó como oculto.";
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
            if (!string.IsNullOrWhiteSpace(newlyUploadedPath)) await TryDeleteImageAsync(newlyUploadedPath, cancellationToken);
            _logger.LogWarning("No existe public.portal_contenido en Supabase.");
            TempData["Error"] = "Primero ejecuta el script Database/PortalContenido.sql en el SQL Editor de Supabase.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or SupabaseStorageException or DbUpdateException or IOException or HttpRequestException)
        {
            if (!string.IsNullOrWhiteSpace(newlyUploadedPath)) await TryDeleteImageAsync(newlyUploadedPath, cancellationToken);
            _logger.LogError(ex, "No se pudo guardar el contenido público del portal ({PortalType}).", tipo);
            TempData["Error"] = ex switch
            {
                SupabaseStorageException { StatusCode: 401 or 403 } => "Supabase rechazó la carga. Revisa la clave de servidor configurada en Render.",
                SupabaseStorageException storageError => $"Supabase Storage rechazó la imagen (HTTP {storageError.StatusCode}). Revisa el bucket archivos_publicos y sus límites.",
                HttpRequestException => "No se pudo conectar con Supabase Storage. Intenta de nuevo.",
                DbUpdateException => "La imagen no pudo asociarse a la ficha. Revisa la configuración de la tabla portal_contenido.",
                InvalidOperationException => ex.Message,
                _ => "No se pudo completar el guardado. Inténtalo de nuevo."
            };
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int id, CancellationToken cancellationToken)
    {
        portal_contenido? item;
        try { item = await _db.portal_contenidos.FirstOrDefaultAsync(x => x.id_portal_contenido == id, cancellationToken); }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
            _logger.LogWarning(ex, "No existe public.portal_contenido en Supabase.");
            TempData["Error"] = "Primero ejecuta el script Database/PortalContenido.sql en el SQL Editor de Supabase.";
            return RedirectToAction(nameof(Index));
        }
        if (item == null)
        {
            TempData["Error"] = "Ese contenido ya no existe.";
            return RedirectToAction(nameof(Index));
        }
        var imagePath = item.imagen_storage_path;
        _db.portal_contenidos.Remove(item);
        try { await _db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException ex) when (ClinicaDental.Services.DatabaseWriteFeedback.DescribeConstraint(ex) is string message)
        {
            TempData["Error"] = message;
            return RedirectToAction(nameof(Index));
        }
        _cache.Remove("public-portal-content");
        if (!string.IsNullOrWhiteSpace(imagePath)) await TryDeleteImageAsync(imagePath, cancellationToken);
        TempData["Success"] = "Se quitó del portal. El profesional o servicio permanece en sus catálogos.";
        return RedirectToAction(nameof(Index));
    }

    private async Task TryDeleteImageAsync(string path, CancellationToken cancellationToken)
    {
        try { await _storage.DeletePublicImageAsync(path, cancellationToken); }
        catch (Exception ex) { _logger.LogWarning(ex, "No se pudo limpiar la imagen pública {ObjectPath}.", path); }
    }

    private static async Task<(string Extension, string MimeType)> ValidateImageAsync(IFormFile image, CancellationToken cancellationToken)
    {
        if (image.Length > 5 * 1024 * 1024) throw new InvalidOperationException("La imagen debe pesar como máximo 5 MB.");
        var extension = Path.GetExtension(Path.GetFileName(image.FileName ?? string.Empty)).ToLowerInvariant();
        var mimeType = extension switch { ".jpg" or ".jpeg" or ".jfif" => "image/jpeg", ".png" => "image/png", ".webp" => "image/webp", _ => string.Empty };
        if (mimeType.Length == 0) throw new InvalidOperationException("Usa una imagen JPG, PNG o WEBP.");
        await using var stream = image.OpenReadStream();
        var header = new byte[12];
        var read = await stream.ReadAtLeastAsync(header.AsMemory(), 12, throwOnEndOfStream: false, cancellationToken);
        var valid = extension switch
        {
            ".jpg" or ".jpeg" or ".jfif" => read >= 3 && header[0] == 0xff && header[1] == 0xd8 && header[2] == 0xff,
            ".png" => read >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".webp" => read >= 12 && Encoding.ASCII.GetString(header, 0, 4) == "RIFF" && Encoding.ASCII.GetString(header, 8, 4) == "WEBP",
            _ => false
        };
        if (!valid) throw new InvalidOperationException("El archivo no parece ser una imagen válida del formato indicado.");
        return (extension == ".jfif" ? ".jpg" : extension, mimeType);
    }
}
