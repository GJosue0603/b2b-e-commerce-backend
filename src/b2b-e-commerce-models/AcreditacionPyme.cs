using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace b2b_e_commerce_models
{
    [BsonIgnoreExtraElements]
    public class AcreditacionPyme
    {
        public RespuestaDeUsuario? Usuario { get; set; }
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        [BsonIgnoreIfNull]
        public string? Id { get; set; }
        [BsonRepresentation(BsonType.ObjectId)]
        public required string SolicitudId { get; set; }
        [BsonRepresentation(BsonType.ObjectId)]
        public required string UsuarioId { get; set; }
        public required string NombreEmpresa { get; set; }
        public required string IdentificacionEmpresa { get; set; }
        public DateTime FechaInicioVigencia { get; set; }
        public DateTime FechaFinVigencia { get; set; }
        public DateTime FechaCreacion { get; set; }
        public required Colaborador CreadoPor { get; set; }
        public DateTime FechaModificacion { get; set; }
        public Colaborador? ModificadoPor { get; set; }
    }
}
