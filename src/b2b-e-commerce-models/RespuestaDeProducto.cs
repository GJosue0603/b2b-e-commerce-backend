using System.Text.Json.Serialization;

namespace b2b_e_commerce_models
{
    public class RespuestaDeProducto
    {
        public string Id { get; set; }
        public string Nombre { get; set; }
        public string Descripcion { get; set; }
        public RespuestaDeCategoria? Categoria { get; set; }
        public decimal PrecioAplicable { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public decimal? PrecioRegular { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public decimal? PrecioPyme { get; set; }
        public bool Disponible { get; set; }
        public IReadOnlyList<RespuestaDeImagenDeProducto> Imagenes { get; set; } = [];
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Activo { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Existencias { get; set; }
    }
}
