using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class odontologo_servicio
    {
        public int id_odontologo_servicio { get; set; }

        [Required]
        public int id_odontologo { get; set; }

        [Required]
        public int id_servicio { get; set; }

        [Column(TypeName = "numeric(10,2)")]
        public decimal? precio_personalizado { get; set; }

        public int? duracion_personalizada { get; set; }

        public bool habilitado { get; set; } = true;

        [ForeignKey("id_odontologo")]
        public virtual odontologo? odontologo_navigation { get; set; }

        [ForeignKey("id_servicio")]
        public virtual servicio? servicio_navigation { get; set; }
    }
}