using b2b_e_commerce_models.Enum;

namespace b2b_e_commerce_models
{
    public class RespuestaDeSolicitudPyme
    {
        public RespuestaDeUsuario? Usuario { get; set; }
        public string? Id { get; set; }
        public required string NombreEmpresa { get; set; }
        public required string IdentificacionEmpresa { get; set; }
        public string? Observaciones { get; set; }
        public EstadoSolicitudPyme Estado { get; set; }
        public string? MotivoRechazo { get; set; }
        public DateTime FechaCreacion { get; set; }
        public DateTime FechaModificacion { get; set; }
    }
}
