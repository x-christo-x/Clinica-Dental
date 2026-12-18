using System.ComponentModel.DataAnnotations;

namespace ClinicaDental.Models.Entities;

public class archivo_paciente
{
    public int id_archivo { get; set; }
    [Required] public int id_paciente { get; set; }
    [Required, StringLength(255)] public string nombre_original { get; set; } = string.Empty;
    [Required, StringLength(500)] public string ruta_storage { get; set; } = string.Empty;
    [Required, StringLength(120)] public string tipo_mime { get; set; } = string.Empty;
    [Required] public long tamano_bytes { get; set; }
    [Required, StringLength(30)] public string categoria { get; set; } = string.Empty;
    [Required] public int id_usuario_subida { get; set; }
    public DateTime creado_en { get; set; } = DateTime.UtcNow;

    public virtual paciente? paciente_navigation { get; set; }
    public virtual usuario? usuario_subida_navigation { get; set; }
}
