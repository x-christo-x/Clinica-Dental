using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class bloqueo_agenda
    {
        public int id_bloqueo { get; set; }

        public int? id_odontologo { get; set; } // NULL = feriado general

        [Required]
        public DateTime fecha_inicio { get; set; }

        [Required]
        public DateTime fecha_fin { get; set; }

        [Required]
        [StringLength(200)]
        public string motivo { get; set; } = string.Empty;

        [ForeignKey("id_odontologo")]
        public virtual odontologo? odontologo_navigation { get; set; }
    }
}