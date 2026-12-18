using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class horario
    {
        public int id_horario { get; set; }

        [Required]
        public int id_odontologo { get; set; }

        [Required]
        public short dia_semana { get; set; } // 0=Dom ... 6=Sáb

        [Required]
        public TimeSpan hora_inicio { get; set; }

        [Required]
        public TimeSpan hora_fin { get; set; }

        public bool activo { get; set; } = true;

        [ForeignKey("id_odontologo")]
        public virtual odontologo? odontologo_navigation { get; set; }
    }
}