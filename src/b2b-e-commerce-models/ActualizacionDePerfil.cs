using System.ComponentModel.DataAnnotations;

namespace b2b_e_commerce_models
{
    public class ActualizacionDePerfil
    {
        [Required, StringLength(100)]
        public string Nombre { get; set; } = string.Empty;
        [Required, StringLength(100)]
        public string Apellido1 { get; set; } = string.Empty;
        [StringLength(100)]
        public string? Apellido2 { get; set; }
        [Required, StringLength(50)]
        public string Telefono { get; set; } = string.Empty;
    }
}
