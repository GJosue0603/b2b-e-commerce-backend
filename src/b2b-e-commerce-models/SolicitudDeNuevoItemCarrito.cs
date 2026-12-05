using System.ComponentModel.DataAnnotations;

namespace b2b_e_commerce_models
{
    public class SolicitudDeNuevoItemCarrito : SolicitudDeItemCarrito
    {
        [Required]
        public string ProductoId { get; set; } = string.Empty;
    }
}
