using System.ComponentModel.DataAnnotations;

namespace StreamingWeb.Data
{
    public class PlataformaCatalogo
    {
        [Key] public int Id { get; set; }
        [Required, StringLength(60)] public string Nombre { get; set; } = "";
        [StringLength(300)] public string LogoRuta { get; set; } = "";
    }
}
