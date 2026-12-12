using b2b_e_commerce_models.Enum;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace b2b_e_commerce_models
{
    [BsonIgnoreExtraElements]
    public class SolicitudPyme
    {
        public RespuestaDeUsuario? Usuario { get; set; }
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        [BsonIgnoreIfNull]
        public string? Id { get; set; }
        [BsonRepresentation(BsonType.ObjectId)]
        public required string UsuarioId { get; set; }
        public required string NombreEmpresa { get; set; }
        public required string IdentificacionEmpresa { get; set; }
        public required string ClaveConstancia { get; set; }
        public string? Observaciones { get; set; }
        [BsonRepresentation(BsonType.String)]
        public EstadoSolicitudPyme Estado { get; set; } = EstadoSolicitudPyme.Pendiente;
        public string? MotivoRechazo { get; set; }
        public DateTime FechaCreacion { get; set; }
        public required Colaborador CreadoPor { get; set; }
        public DateTime FechaModificacion { get; set; }
        public Colaborador? ModificadoPor { get; set; }
    }
}
