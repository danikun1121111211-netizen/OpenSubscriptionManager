
using System;
using System.ComponentModel.DataAnnotations;

namespace StreamingWeb.Data
{
    public class CuentaStreaming
    {
        [Key]
        public int Id { get; set; }

        [Required, StringLength(60)]
        public string Plataforma { get; set; } = "";

        [Required, StringLength(200)]
        public string Correo { get; set; } = "";

        [Required]
        public string ClaveProtegida { get; set; } = "";

        [Required, StringLength(20)]
        public string TipoCuenta { get; set; } = "Cuenta completa";

        [Required, StringLength(20)]
        public string Plan { get; set; } = "Premium";

        [Required, StringLength(20)]
        public string Estado { get; set; } = "Activa";

        public DateTime? FechaVencimiento { get; set; }

        public DateTime FechaRegistro { get; set; } = DateTime.UtcNow;
    }
}

