using b2b_e_commerce_models.Enum;

namespace b2b_e_commerce_models
{
    public class RespuestaDeCapturaDePago
    {
        public RespuestaDeUsuario? Usuario { get; set; }
        public required string PagoId { get; set; }
        public string? PedidoId { get; set; }
        public required string CapturaPayPalId { get; set; }
        public required EstadoPago Estado { get; set; }
        public required decimal MontoUsd { get; set; }
    }
}
