using System.ComponentModel.DataAnnotations;

namespace b2b_e_commerce_models
{
    public class ActualizacionDeEstadoDeUsuario
    {
        [Required]
        public bool? Activo { get; set; }
    }
}
