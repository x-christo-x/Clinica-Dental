using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class pago
    {
        public int id_pago { get; set; }

        [Required]
        public int id_tratamiento { get; set; }

        public int? id_usuario { get; set; }

        [Range(typeof(decimal), "0.01", "99999999.99", ErrorMessage = "El monto debe estar entre 0.01 y 99,999,999.99.")]
        [Column(TypeName = "numeric(10,2)")]
        public decimal monto { get; set; } = 0m;

        [Required]
        [StringLength(20)]
        public string metodo_pago { get; set; } = string.Empty; // EFECTIVO, QR, TRANSFERENCIA, TARJETA

        [Required]
        public DateTime fecha_pago { get; set; } = DateTime.UtcNow;

        [StringLength(50)]
        public string? nro_comprobante { get; set; }

        [StringLength(250)]
        public string? observacion { get; set; }

        [ForeignKey("id_tratamiento")]
        public virtual tratamiento? tratamiento_navigation { get; set; }

        [ForeignKey("id_usuario")]
        public virtual usuario? usuario_navigation { get; set; }
    }
}
