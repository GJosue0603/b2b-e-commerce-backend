using System.ComponentModel.DataAnnotations;

namespace b2b_e_commerce_models
{
    public class SolicitudDeItemCarrito
    {
        [Range(1, Constantes.MAXIMO_CANTIDAD_POR_PRODUCTO)]
        public int Cantidad { get; set; }
    }
}
