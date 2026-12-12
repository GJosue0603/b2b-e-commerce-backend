using b2b_e_commerce_models.Enum;

namespace b2b_e_commerce_models
{
    public class RespuestaDePedido
    {
        public RespuestaDeUsuario? Usuario { get; set; }
        public required string Id { get; set; }
        public required string UsuarioId { get; set; }
        public required EstadoPedido Estado { get; set; }
        public required List<ItemPedido> Items { get; set; }
        public required decimal MontoCrc { get; set; }
        public required bool EsPyme { get; set; }
        public required DateTime FechaCreacion { get; set; }
        public required DateTime FechaModificacion { get; set; }
    }
}
