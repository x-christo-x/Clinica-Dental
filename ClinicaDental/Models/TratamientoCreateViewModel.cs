using System.ComponentModel.DataAnnotations;

namespace ClinicaDental.Models;

public class TratamientoCreateViewModel
{
    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione una consulta.")]
    public int id_consulta { get; set; }

    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione un servicio.")]
    public int id_servicio { get; set; }

    [Range(1, 100, ErrorMessage = "La cantidad debe estar entre 1 y 100.")]
    public int cantidad { get; set; } = 1;

    [StringLength(4)]
    public string? pieza_fdi { get; set; }

    [Range(typeof(decimal), "0", "100", ErrorMessage = "El descuento debe estar entre 0 y 100 %.")]
    public decimal porcentaje_desc { get; set; }

    [StringLength(250)]
    public string? observaciones { get; set; }
}
