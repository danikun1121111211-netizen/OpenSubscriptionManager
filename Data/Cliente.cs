using System;
using System.ComponentModel.DataAnnotations;

namespace StreamingWeb.Data
{
    public class Cliente
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(150)]
        public string Nombre { get; set; } = "";

        [StringLength(25)]
        public string? Numero { get; set; }

        [StringLength(100)]
        public string? Telegram { get; set; }

        public DateTime FechaRegistro { get; set; } = DateTime.Now;
    }
}
