using b2b_e_commerce_models.Enum;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace b2b_e_commerce_models
{
    [BsonIgnoreExtraElements]
    public class Pago
    {
        public RespuestaDeUsuario? Usuario { get; set; }
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public required string Id { get; set; }
        [BsonRepresentation(BsonType.ObjectId)]
        public required string UsuarioId { get; set; }
        [BsonGuidRepresentation(GuidRepresentation.Standard)]
        public required Guid ClaveIdempotencia { get; set; }
        [BsonGuidRepresentation(GuidRepresentation.Standard)]
        public required Guid SolicitudDeCreacionPayPalId { get; set; }
        [BsonGuidRepresentation(GuidRepresentation.Standard)]
        public required Guid SolicitudDeCapturaPayPalId { get; set; }
        public string? OrdenPayPalId { get; set; }
        public string? UrlAprobacionPayPal { get; set; }
        public string? CapturaPayPalId { get; set; }
        [BsonRepresentation(BsonType.ObjectId)]
        [BsonIgnoreIfNull]
        public string? PedidoId { get; set; }
        public DateTime? FechaVencimientoReserva { get; set; }
        [BsonRepresentation(BsonType.String)]
        public EstadoPago Estado { get; set; } = EstadoPago.Pendiente;
        public required List<ItemPago> Items { get; set; }
        public required bool EsPyme { get; set; }
        [BsonRepresentation(BsonType.Decimal128)]
        public required decimal MontoCrc { get; set; }
        [BsonRepresentation(BsonType.Decimal128)]
        public required decimal MontoUsd { get; set; }
        [BsonRepresentation(BsonType.Decimal128)]
        public required decimal ColonesPorDolar { get; set; }
        public required string FechaTipoDeCambio { get; set; }
        public required string FuenteTipoDeCambio { get; set; }
        public DateTime FechaCreacion { get; set; }
        public DateTime FechaModificacion { get; set; }
    }
}
