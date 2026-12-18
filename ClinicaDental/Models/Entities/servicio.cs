using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class servicio
    {
        public int id_servicio { get; set; }

        [Required]
        [StringLength(20)]
        public string codigo { get; set; } = string.Empty;

        [Required]
        [StringLength(120)]
        public string nombre { get; set; } = string.Empty;

        [Required]
        [StringLength(40)]
        public string area { get; set; } = string.Empty;

        [Required]
        public int duracion_minutos { get; set; }

        [Required]
        [Column(TypeName = "numeric(10,2)")]
        public decimal precio_referencial { get; set; }

        public bool activo { get; set; } = true;
    }
}