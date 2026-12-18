using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class paciente_responsable
    {
        public int id_paciente_responsable { get; set; }

        [Required]
        public int id_paciente { get; set; }

        [Required]
        public int id_responsable { get; set; }

        [Required]
        [StringLength(30)]
        public string parentesco { get; set; } = string.Empty;

        public bool consentimiento_firmado { get; set; } = false;

        public bool es_principal { get; set; } = true;

        [ForeignKey("id_paciente")]
        public virtual paciente? paciente_navigation { get; set; }

        [ForeignKey("id_responsable")]
        public virtual responsable? responsable_navigation { get; set; }
    }
}