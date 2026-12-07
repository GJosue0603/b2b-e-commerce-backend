using System.ComponentModel.DataAnnotations;

namespace b2b_e_commerce_models
{
    public class FormularioDeSolicitudPyme
    {
        [Required]
        public string NombreEmpresa { get; set; } = string.Empty;
        [Required]
        public string IdentificacionEmpresa { get; set; } = string.Empty;
        public string? Observaciones { get; set; }
    }
}
