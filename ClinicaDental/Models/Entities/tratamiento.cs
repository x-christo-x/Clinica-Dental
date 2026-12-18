using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class tratamiento
    {
        public int id_tratamiento { get; set; }

        [Required]
        public int id_consulta { get; set; }

        [Required]
        public int id_paciente { get; set; }

        [StringLength(250)]
        public string? descripcion { get; set; }

        [Column(TypeName = "numeric(10,2)")]
        public decimal subtotal { get; set; } = 0m;

        [Column(TypeName = "numeric(5,2)")]
        public decimal porcentaje_desc { get; set; } = 0m; // 0 a 100

        [Column(TypeName = "numeric(10,2)")]
        public decimal descuento { get; set; } = 0m; // >= 0

        [Column(TypeName = "numeric(10,2)")]
        public decimal total_a_pagar { get; set; } = 0m; // >= 0

        [Required]
        [StringLength(20)]
        public string estado { get; set; } = "PENDIENTE"; // PENDIENTE, EN PROCESO, COMPLETADO, ANULADO

        public DateTime creado_en { get; set; } = DateTime.UtcNow;

        [ForeignKey("id_consulta")]
        public virtual consulta? cita_navigation { get; set; }

        [ForeignKey("id_paciente")]
        public virtual paciente? paciente_navigation { get; set; }
    }
}