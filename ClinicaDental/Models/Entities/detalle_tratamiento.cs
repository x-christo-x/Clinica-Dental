using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class detalle_tratamiento
    {
        public int id_detalle_tratamiento { get; set; }

        [Required]
        public int id_tratamiento { get; set; }

        [Required]
        public int id_servicio { get; set; }

        [StringLength(4)]
        public string? pieza_fdi { get; set; }

        [Required]
        public int cantidad { get; set; } = 1;

        [Column(TypeName = "numeric(10,2)")]
        public decimal precio_unitario { get; set; } = 0m;

        [Column(TypeName = "numeric(10,2)")]
        public decimal descuento_item { get; set; } = 0m;

        [Column(TypeName = "numeric(10,2)")]
        public decimal subtotal_linea { get; set; } = 0m;

        [StringLength(250)]
        public string? observaciones { get; set; }

        [ForeignKey("id_tratamiento")]
        public virtual tratamiento? tratamiento_navigation { get; set; }

        [ForeignKey("id_servicio")]
        public virtual servicio? servicio_navigation { get; set; }
    }
}