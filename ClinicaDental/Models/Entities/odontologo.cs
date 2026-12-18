using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class odontologo
    {
        public int id_odontologo { get; set; }

        public int? id_usuario { get; set; }

        [Required]
        public int id_especialidad { get; set; }

        [Required]
        [StringLength(100)]
        public string nombres { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string apellidos { get; set; } = string.Empty;

        [Required]
        [StringLength(40)]
        public string matricula { get; set; } = string.Empty;

        [StringLength(30)]
        public string? telefono { get; set; }

        public string? biografia { get; set; }

        public bool activo { get; set; } = true;

        [ForeignKey("id_especialidad")]
        public virtual especialidad? especialidad_navigation { get; set; }

        [ForeignKey("id_usuario")]
        public virtual usuario? usuario_navigation { get; set; }
    }
}