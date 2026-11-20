using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace b2b_e_commerce_models
{
    [BsonIgnoreExtraElements]
    public class ItemPedido
    {
        [BsonRepresentation(BsonType.ObjectId)]
        public string ProductoId { get; set; }
        public string NombreProducto { get; set; }
        [BsonRepresentation(BsonType.Decimal128)]
        public decimal PrecioUnitario { get; set; }
        public int Cantidad { get; set; }
        [BsonRepresentation(BsonType.Decimal128)]
        public decimal Subtotal { get; set; }
    }
}
