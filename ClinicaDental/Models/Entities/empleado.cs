using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class empleado
    {
        public int id_empleado { get; set; }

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

        [StringLength(30)]
        public string? telefono { get; set; }

        [Required]
        [StringLength(60)]
        public string cargo { get; set; } = string.Empty;

        public bool activo { get; set; } = true;

        [ForeignKey("id_usuario")]
        public virtual usuario? usuario_navigation { get; set; }
    }
}