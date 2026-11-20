using b2b_e_commerce_models.Enum;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace b2b_e_commerce_models
{
    [BsonIgnoreExtraElements]
    public class Pedido
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        [BsonIgnoreIfNull]
        public string Id { get; set; }
        [BsonRepresentation(BsonType.ObjectId)]
        public string UsuarioId { get; set; }
        [BsonRepresentation(BsonType.ObjectId)]
        public string PagoId { get; set; }
        public List<ItemPedido> Items { get; set; } = new List<ItemPedido>();
        [BsonRepresentation(BsonType.Decimal128)]
        public decimal Subtotal { get; set; }
        [BsonRepresentation(BsonType.Decimal128)]
        public decimal Descuento { get; set; }
        [BsonRepresentation(BsonType.Decimal128)]
        public decimal Total { get; set; }
        [BsonRepresentation(BsonType.String)]
        public EstadoPedido Estado { get; set; }
        public DateTime FechaPedido { get; set; }
        public DateTime FechaModificacion { get; set; }
    }
}
