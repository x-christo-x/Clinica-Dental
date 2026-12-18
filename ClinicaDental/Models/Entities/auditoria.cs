using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class auditoria
    {
        public long id_auditoria { get; set; }

        public int? id_usuario { get; set; }

        [Required]
        [StringLength(60)]
        public string accion { get; set; } = string.Empty;

        [Required]
        [StringLength(60)]
        public string entidad { get; set; } = string.Empty;

        [StringLength(60)]
        public string? id_registro { get; set; }

        [StringLength(500)]
        public string? detalle { get; set; }

        public DateTime fecha_hora { get; set; } = DateTime.UtcNow;

        [ForeignKey("id_usuario")]
        public virtual usuario? usuario_navigation { get; set; }
    }
}