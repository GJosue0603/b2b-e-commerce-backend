using b2b_e_commerce_models.Enum;

namespace b2b_e_commerce_models
{
    public class RespuestaDeCreacionDeSolicitudPyme
    {
        public required string Id { get; set; }
        public EstadoSolicitudPyme Estado { get; set; }
        public DateTime FechaCreacion { get; set; }
    }
}
