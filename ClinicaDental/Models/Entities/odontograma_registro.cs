using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicaDental.Models.Entities
{
    public class odontograma_registro
    {
        public int id_registro { get; set; }

        [Required]
        public int id_historia_clinica { get; set; }

        public int? id_consulta { get; set; }

        [Required]
        [StringLength(15)]
        public string tipo_denticion { get; set; } = string.Empty; // PERMANENTE, TEMPORAL

        [Required]
        [StringLength(4)]
        public string pieza_fdi { get; set; } = string.Empty;

        [Required]
        [StringLength(20)]
        public string zona_cara { get; set; } = string.Empty; // GENERAL, VESTIBULAR, PALATINA, LINGUAL, MESIAL, DISTAL, OCLUSAL

        [Required]
        [StringLength(30)]
        public string estado_pieza { get; set; } = string.Empty; // SANO, CARIES, RESTAURADO, EN_TRATAMIENTO, ENDODONCIA, CORONA, EXTRACCION, AUSSENTE, SELLANTE

        [Required]
        [StringLength(15)]
        public string prioridad { get; set; } = "PROGRAMAR"; // RUTINA, PROGRAMAR, URGENTE

        [Required]
        [StringLength(7)]
        public string color_hex { get; set; } = "#28A745"; // Default green

        [StringLength(250)]
        public string? observacion { get; set; }

        public DateTime fecha_registro { get; set; } = DateTime.UtcNow;

        [ForeignKey("id_historia_clinica")]
        public virtual historia_clinica? historia_clinica_navigation { get; set; }

        [ForeignKey("id_consulta")]
        public virtual consulta? consulta_navigation { get; set; }
    }
}
