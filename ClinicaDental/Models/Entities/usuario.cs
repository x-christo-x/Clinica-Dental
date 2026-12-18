using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class usuario
    {
        public int id_usuario { get; set; }

        // Legacy/admin-created profiles can exist before they are linked to Supabase Auth.
        public Guid? auth_id { get; set; }

        [Required]
        public int id_rol { get; set; }

        [Required]
        [StringLength(60)]
        public string username { get; set; } = string.Empty;

        [Required]
        [StringLength(120)]
        public string email { get; set; } = string.Empty;

        public bool activo { get; set; } = true;

        public DateTime creado_en { get; set; } = DateTime.UtcNow;

        [ForeignKey("id_rol")]
        public virtual rol? rol_navigation { get; set; }
    }
}
