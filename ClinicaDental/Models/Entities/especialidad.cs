using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class especialidad
    {
        public int id_especialidad { get; set; }

        [Required]
        [StringLength(80)]
        public string nombre { get; set; } = string.Empty;

        [StringLength(200)]
        public string? descripcion { get; set; }
    }
}