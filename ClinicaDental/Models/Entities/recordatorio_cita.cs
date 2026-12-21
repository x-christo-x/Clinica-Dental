using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class recordatorio_cita
    {
        public int id_recordatorio { get; set; }

        [Required]
        public int id_cita { get; set; }

        [Required]
        [StringLength(15)]
        public string canal { get; set; } = string.Empty; // EMAIL, WHATSAPP

        [Required]
        [StringLength(150)]
        public string destinatario { get; set; } = string.Empty;

        [Required]
        public DateTime programado_para { get; set; }

        public DateTime? enviado_en { get; set; }

        [Required]
        [StringLength(15)]
        public string estado { get; set; } = "PENDIENTE"; // PENDIENTE, ENVIADO, FALLIDO, CANCELADO

        [StringLength(20)]
        public string? tipo_evento { get; set; } // CONFIRMADA, CANCELADA, DIA_CITA

        public int intentos { get; set; } = 0;

        [StringLength(250)]
        public string? ultimo_error { get; set; }

        [ForeignKey("id_cita")]
        public virtual cita? cita_navigation { get; set; }
    }
}
