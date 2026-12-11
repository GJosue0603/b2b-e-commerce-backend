using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace b2b_e_commerce_models
{
    [BsonIgnoreExtraElements]
    public class ItemPedido
    {
        [BsonRepresentation(BsonType.ObjectId)]
        public required string ProductoId { get; set; }
        public required string NombreProducto { get; set; }
        public required int Cantidad { get; set; }
        [BsonRepresentation(BsonType.Decimal128)]
        public required decimal PrecioUnitarioCrc { get; set; }
    }
}
