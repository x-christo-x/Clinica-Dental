using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class cita
    {
        public int id_cita { get; set; }

        [Required]
        public int id_paciente { get; set; }

        [Required]
        public int id_odontologo { get; set; }

        [Required]
        public int id_servicio { get; set; }

        public int? id_responsable_reserva { get; set; }

        [Required]
        public DateTime fecha_hora_inicio { get; set; }

        [Required]
        public DateTime fecha_hora_fin { get; set; }

        [Required]
        [StringLength(20)]
        public string origen { get; set; } = "WEB";

        [Required]
        [StringLength(20)]
        public string estado { get; set; } = "PENDIENTE";

        [StringLength(250)]
        public string? motivo_cancelacion { get; set; }

        public DateTime creado_en { get; set; } = DateTime.UtcNow;

        public DateTime actualizado_en { get; set; } = DateTime.UtcNow;

        [ForeignKey("id_paciente")]
        public virtual paciente? paciente_navigation { get; set; }

        [ForeignKey("id_odontologo")]
        public virtual odontologo? odontologo_navigation { get; set; }

        [ForeignKey("id_servicio")]
        public virtual servicio? servicio_navigation { get; set; }

        [ForeignKey("id_responsable_reserva")]
        public virtual responsable? responsable_reserva_navigation { get; set; }
    }
}