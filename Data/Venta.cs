using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StreamingWeb.Data
{
    public class Venta
    {
        [Key] public int Id { get; set; }
        [Required] public int ClienteId { get; set; }
        [ForeignKey(nameof(ClienteId))] public Cliente Cliente { get; set; } = null!;
        [Required] public int CuentaStreamingId { get; set; }
        [ForeignKey(nameof(CuentaStreamingId))] public CuentaStreaming CuentaStreaming { get; set; } = null!;
        [StringLength(100)] public string Perfil { get; set; } = "";
        [StringLength(30)] public string Pin { get; set; } = "";
        [Required, StringLength(3)] public string Moneda { get; set; } = "PEN";
        [Column(TypeName = "decimal(18,2)")] public decimal Precio { get; set; }
        [Column(TypeName = "decimal(18,2)")] public decimal Costo { get; set; }
        [Required] public DateTime FechaInicio { get; set; }
        [Required] public DateTime FechaVencimiento { get; set; }
        [StringLength(500)] public string Observacion { get; set; } = "";
        [Required, StringLength(20)] public string Estado { get; set; } = "Activa";
        [Column(TypeName = "decimal(18,2)")] public decimal Devolucion { get; set; }
        public DateTime FechaRegistro { get; set; } = DateTime.UtcNow;
        public bool NoRenovar { get; set; } = false;
    }
}
