using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities;

public class portal_contenido
{
    public int id_portal_contenido { get; set; }

    [Required, StringLength(20)]
    public string tipo { get; set; } = string.Empty;

    public int? id_odontologo { get; set; }
    public int? id_servicio { get; set; }

    [Required, StringLength(150)]
    public string titulo { get; set; } = string.Empty;

    [StringLength(600)]
    public string? descripcion { get; set; }

    [StringLength(1200)]
    public string? imagen_url { get; set; }

    [StringLength(300)]
    public string? imagen_storage_path { get; set; }

    public bool visible { get; set; } = true;
    public int orden { get; set; }
    public DateTime creado_en { get; set; }
    public DateTime actualizado_en { get; set; }

    [ForeignKey(nameof(id_odontologo))]
    public virtual odontologo? odontologo_navigation { get; set; }

    [ForeignKey(nameof(id_servicio))]
    public virtual servicio? servicio_navigation { get; set; }
}
