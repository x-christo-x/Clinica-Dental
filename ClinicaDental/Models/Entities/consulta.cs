using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class consulta
    {
        public int id_consulta { get; set; }

        [Required]
        public int id_cita { get; set; }

        [Required]
        public int id_historia_clinica { get; set; }

        [Required]
        public int id_odontologo { get; set; }

        public DateTime fecha_atencion { get; set; } = DateTime.UtcNow;

        [Required]
        [StringLength(250)]
        public string motivo_consulta { get; set; } = string.Empty;

        [StringLength(500)]
        public string? evaluacion_clinica { get; set; }

        [StringLength(500)]
        public string? evolucion_clinica { get; set; }

        [StringLength(250)]
        public string? proxima_consulta_obs { get; set; }

        [ForeignKey("id_cita")]
        public virtual cita? cita_navigation { get; set; }

        [ForeignKey("id_historia_clinica")]
        public virtual historia_clinica? historia_clinica_navigation { get; set; }

        [ForeignKey("id_odontologo")]
        public virtual odontologo? odontologo_navigation { get; set; }
    }
}