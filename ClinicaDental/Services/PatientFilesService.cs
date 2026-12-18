using System.Security.Claims;
using System.Text;
using ClinicaDental.Models;
using ClinicaDental.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace ClinicaDental;

public sealed class PatientFilesService
{
    private readonly ClinicaDbContext _db;
    private readonly SupabaseStorageService _storage;
    public PatientFilesService(ClinicaDbContext db, SupabaseStorageService storage) { _db = db; _storage = storage; }

    public async Task UploadAsync(int patientId, int userId, IFormFile file, string category, CancellationToken ct)
    {
        if (file.Length is <= 0 or > SupabaseStorageService.MaxFileBytes)
            throw new InvalidOperationException("El archivo debe pesar menos de 10 MB.");
        var fileName = Path.GetFileName((file.FileName ?? string.Empty).Replace('\\', '/'));
        var extension = Path.GetExtension(fileName);
        if (!SupabaseStorageService.AllowedTypes.TryGetValue(extension, out var mimeType))
            throw new InvalidOperationException("Formato no permitido. Puedes cargar JPG, PNG, WEBP, PDF o DICOM.");
        await using var content = file.OpenReadStream();
        if (!await HasValidSignatureAsync(content, extension, ct))
            throw new InvalidOperationException("El contenido del archivo no coincide con su formato. Elige una imagen, PDF o DICOM válido.");
        content.Position = 0;
        var categories = new[] { "Radiografía", "Odontograma externo", "Otro antecedente" };
        if (!categories.Contains(category)) throw new InvalidOperationException("Selecciona una categoría válida.");
        if (!await _db.pacientes.AnyAsync(p => p.id_paciente == patientId, ct)) throw new KeyNotFoundException("No encontramos el paciente.");
        if (!await _db.usuarios.AnyAsync(u => u.id_usuario == userId && u.activo, ct)) throw new UnauthorizedAccessException("No se pudo validar quién carga el archivo.");

        var objectPath = $"patients/{patientId}/{DateTime.UtcNow:yyyy/MM}/{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        await _storage.UploadAsync(objectPath, content, mimeType, ct);
        try
        {
            _db.archivos_paciente.Add(new archivo_paciente
            {
                id_paciente = patientId,
                nombre_original = fileName.Length > 255 ? fileName[..255] : fileName,
                ruta_storage = objectPath,
                tipo_mime = mimeType,
                tamano_bytes = file.Length,
                categoria = category,
                id_usuario_subida = userId,
                creado_en = DateTime.UtcNow
            });
            await _db.SaveChangesAsync(ct);
        }
        catch
        {
            await _storage.DeleteAsync(objectPath, ct);
            throw;
        }
    }

    public async Task<List<PatientFileViewModel>> ListAsync(int patientId, CancellationToken ct)
    {
        var files = await _db.archivos_paciente.Where(f => f.id_paciente == patientId)
            .OrderByDescending(f => f.creado_en).ToListAsync(ct);
        var result = new List<PatientFileViewModel>(files.Count);
        foreach (var file in files)
        {
            result.Add(new PatientFileViewModel
            {
                IdArchivo = file.id_archivo,
                IdPaciente = patientId,
                Nombre = file.nombre_original,
                Categoria = file.categoria,
                TipoMime = file.tipo_mime,
                TamanoBytes = file.tamano_bytes,
                CreadoEn = ClinicTime.FromUtc(file.creado_en),
                UrlFirmada = await TryCreateUrlAsync(file.ruta_storage, ct)
            });
        }
        return result;
    }

    private async Task<string> TryCreateUrlAsync(string path, CancellationToken ct)
    {
        try { return await _storage.CreateSignedUrlAsync(path, 300, ct); }
        catch (SupabaseStorageException) { return string.Empty; }
    }

    private static async Task<bool> HasValidSignatureAsync(Stream stream, string extension, CancellationToken ct)
    {
        var header = new byte[132];
        var read = 0;
        while (read < header.Length)
        {
            var count = await stream.ReadAsync(header.AsMemory(read, header.Length - read), ct);
            if (count == 0) break;
            read += count;
        }
        return extension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => read >= 3 && header[0] == 0xff && header[1] == 0xd8 && header[2] == 0xff,
            ".png" => read >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }),
            ".webp" => read >= 12 && Encoding.ASCII.GetString(header, 0, 4) == "RIFF" && Encoding.ASCII.GetString(header, 8, 4) == "WEBP",
            ".pdf" => read >= 5 && Encoding.ASCII.GetString(header, 0, 5) == "%PDF-",
            ".dcm" => read >= 132 && Encoding.ASCII.GetString(header, 128, 4) == "DICM",
            _ => false
        };
    }

    public async Task DeleteAsync(int fileId, int patientId, CancellationToken ct)
    {
        var file = await _db.archivos_paciente.FirstOrDefaultAsync(f => f.id_archivo == fileId && f.id_paciente == patientId, ct);
        if (file == null) throw new KeyNotFoundException("No encontramos el archivo.");
        await _storage.DeleteAsync(file.ruta_storage, ct);
        _db.archivos_paciente.Remove(file);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<int?> GetUserIdAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var authIdValue = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(authIdValue, out var authId)) return null;
        return await _db.usuarios.Where(u => u.auth_id == authId && u.activo).Select(u => (int?)u.id_usuario).SingleOrDefaultAsync(ct);
    }
}
