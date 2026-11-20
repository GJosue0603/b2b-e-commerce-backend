using b2b_e_commerce_models.Enum;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace b2b_e_commerce_models
{
    [BsonIgnoreExtraElements]
    public class Pago
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        [BsonIgnoreIfNull]
        public string Id { get; set; }
        [BsonRepresentation(BsonType.ObjectId)]
        public string UsuarioId { get; set; }
        public string Proveedor { get; set; }
        public string ReferenciaExterna { get; set; }
        [BsonRepresentation(BsonType.Decimal128)]
        public decimal Monto { get; set; }
        public List<ItemPedido> Items { get; set; } = new List<ItemPedido>();
        [BsonRepresentation(BsonType.String)]
        public EstadoPago Estado { get; set; }
        [BsonIgnoreIfNull]
        public string? Motivo { get; set; }
        public DateTime FechaPago { get; set; }
    }
}
