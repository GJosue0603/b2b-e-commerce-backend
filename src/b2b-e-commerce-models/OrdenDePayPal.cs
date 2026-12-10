using System.Text.Json.Serialization;

namespace b2b_e_commerce_models
{
    public class OrdenDePayPal
    {
        public required string Id { get; set; }
        [JsonPropertyName("status")]
        public required string Estado { get; set; }
        [JsonPropertyName("links")]
        public List<EnlaceDePayPal> Enlaces { get; set; } = [];
        [JsonPropertyName("purchase_units")]
        public List<UnidadDeCompraDePayPal> UnidadesDeCompra { get; set; } = [];
    }

    public class EnlaceDePayPal
    {
        [JsonPropertyName("rel")]
        public required string Relacion { get; set; }
        [JsonPropertyName("href")]
        public required string Url { get; set; }
    }

    public class UnidadDeCompraDePayPal
    {
        [JsonPropertyName("reference_id")]
        public string? Referencia { get; set; }
        [JsonPropertyName("amount")]
        public ImporteDePayPal? Importe { get; set; }
        [JsonPropertyName("payments")]
        public PagosDePayPal? Pagos { get; set; }
    }

    public class PagosDePayPal
    {
        [JsonPropertyName("captures")]
        public List<CapturaDePayPal> Capturas { get; set; } = [];
    }

    public class CapturaDePayPal
    {
        public required string Id { get; set; }
        [JsonPropertyName("status")]
        public required string Estado { get; set; }
        [JsonPropertyName("amount")]
        public required ImporteDePayPal Importe { get; set; }
    }

    public class ImporteDePayPal
    {
        [JsonPropertyName("currency_code")]
        public required string Moneda { get; set; }
        [JsonPropertyName("value")]
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public decimal Valor { get; set; }
    }
}
