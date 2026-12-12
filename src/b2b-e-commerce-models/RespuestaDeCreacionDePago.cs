using b2b_e_commerce_models.Enum;

namespace b2b_e_commerce_models
{
    public class RespuestaDeCreacionDePago
    {
        public RespuestaDeUsuario? Usuario { get; set; }
        public required string PagoId { get; set; }
        public EstadoPago Estado { get; set; }
        public decimal MontoCrc { get; set; }
        public decimal MontoUsd { get; set; }
        public decimal ColonesPorDolar { get; set; }
        public required string FechaTipoDeCambio { get; set; }
        public required string FuenteTipoDeCambio { get; set; }
        public required string UrlAprobacionPayPal { get; set; }
    }
}
