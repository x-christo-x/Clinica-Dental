using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class rol
    {
        public int id_rol { get; set; }

        [Required]
        [StringLength(30)]
        public string nombre { get; set; } = string.Empty;

        [StringLength(150)]
        public string? descripcion { get; set; }
    }
}