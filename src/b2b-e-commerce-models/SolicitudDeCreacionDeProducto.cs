namespace b2b_e_commerce_models
{
    public class SolicitudDeCreacionDeProducto
    {
        public string Nombre { get; set; }
        public string? Descripcion { get; set; }
        public string CategoriaId { get; set; }
        public decimal PrecioRegular { get; set; }
        public decimal PrecioPyme { get; set; }
        public int Existencias { get; set; }
    }
}
