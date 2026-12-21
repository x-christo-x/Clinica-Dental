using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class paciente
    {
        public int id_paciente { get; set; }

        public int? id_usuario { get; set; }

        [Required]
        [StringLength(100)]
        public string nombres { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string apellidos { get; set; } = string.Empty;

        [Required]
        [StringLength(30)]
        public string documento { get; set; } = string.Empty;

        [Required]
        public DateTime fecha_nacimiento { get; set; }

        [StringLength(30)]
        public string? telefono { get; set; }

        [StringLength(120)]
        public string? email { get; set; }

        [StringLength(200)]
        public string? direccion { get; set; }

        public bool es_menor { get; set; } = false;

        public bool notificaciones_whatsapp { get; set; }

        public DateTime creado_en { get; set; } = DateTime.UtcNow;

        [ForeignKey("id_usuario")]
        public virtual usuario? usuario_navigation { get; set; }

        [NotMapped] public string? tutor_nombres { get; set; }
        [NotMapped] public string? tutor_apellidos { get; set; }
        [NotMapped] public string? tutor_documento { get; set; }
        [NotMapped] public string? tutor_telefono { get; set; }
        [NotMapped] public string? tutor_email { get; set; }
        [NotMapped] public string? tutor_parentesco { get; set; }
        [NotMapped] public bool tutor_consentimiento { get; set; }
    }
}
