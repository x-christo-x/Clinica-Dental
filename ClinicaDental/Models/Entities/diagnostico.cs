using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class diagnostico
    {
        public int id_diagnostico { get; set; }

        [Required]
        public int id_consulta { get; set; }

        [StringLength(20)]
        public string? codigo_cie { get; set; }

        [Required]
        [StringLength(250)]
        public string descripcion { get; set; } = string.Empty;

        [StringLength(10)]
        public string? pieza_fdi { get; set; }

        public DateTime registrado_en { get; set; } = DateTime.UtcNow;

        [ForeignKey("id_consulta")]
        public virtual consulta? consulta_navigation { get; set; }
    }
}
