using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class historia_clinica
    {
        public int id_historia_clinica { get; set; }

        [Required]
        public int id_paciente { get; set; }

        [StringLength(500)]
        public string? antecedentes_medicos { get; set; }

        [StringLength(250)]
        public string? alergias { get; set; }

        [StringLength(500)]
        public string? medicamentos_actuales { get; set; }

        [StringLength(500)]
        public string? antecedentes_odont { get; set; }

        public bool activo { get; set; } = true; // RN-12: borrado lógico

        public DateTime creado_en { get; set; } = DateTime.UtcNow;

        [ForeignKey("id_paciente")]
        public virtual paciente? paciente_navigation { get; set; }
    }
}