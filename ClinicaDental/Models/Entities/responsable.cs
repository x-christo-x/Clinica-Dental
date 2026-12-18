using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class responsable
    {
        public int id_responsable { get; set; }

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
        [StringLength(30)]
        public string telefono { get; set; } = string.Empty;

        [StringLength(120)]
        public string? email { get; set; }

        [StringLength(200)]
        public string? direccion { get; set; }

        [ForeignKey("id_usuario")]
        public virtual usuario? usuario_navigation { get; set; }
    }
}