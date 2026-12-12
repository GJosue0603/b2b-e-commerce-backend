using System.ComponentModel.DataAnnotations;
using b2b_e_commerce_models.Enum;

namespace b2b_e_commerce_models
{
    public class ActualizacionDeEstadoDePedido
    {
        public EstadoPedido? EstadoAnterior { get; set; }

        [Required]
        public EstadoPedido? Estado { get; set; }
    }
}
