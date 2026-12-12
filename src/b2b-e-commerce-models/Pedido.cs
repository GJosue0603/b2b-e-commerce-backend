using b2b_e_commerce_models.Enum;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace b2b_e_commerce_models
{
    [BsonIgnoreExtraElements]
    public class Pedido
    {
        public RespuestaDeUsuario? Usuario { get; set; }
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public required string Id { get; set; }
        [BsonRepresentation(BsonType.ObjectId)]
        public required string PagoId { get; set; }
        [BsonRepresentation(BsonType.ObjectId)]
        public required string UsuarioId { get; set; }
        [BsonRepresentation(BsonType.String)]
        public EstadoPedido Estado { get; set; } = EstadoPedido.Pagado;
        public required List<ItemPedido> Items { get; set; }
        public required bool EsPyme { get; set; }
        [BsonRepresentation(BsonType.Decimal128)]
        public required decimal MontoCrc { get; set; }
        public required DateTime FechaCreacion { get; set; }
        public required DateTime FechaModificacion { get; set; }
    }
}
