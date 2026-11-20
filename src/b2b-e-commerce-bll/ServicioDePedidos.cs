using b2b_e_commerce_models;
using b2b_e_commerce_models.Enum;
using b2b_e_commerce_repository;
using b2b_e_commerce_utilities.Excepciones;
using MongoDB.Driver;

namespace b2b_e_commerce_bll
{
    public interface IServicioDePedidos
    {
        Task<ResultadoPaginado<Pedido>> ObtenerPedidosDeUsuario(string usuarioId, int numeroDePagina, int cantidadPorPagina);
        Task<ResultadoPaginado<Pedido>> ObtenerListaDePedidos(string usuarioId, EstadoPedido? estado, int numeroDePagina, int cantidadPorPagina);
        Task<Pedido> ObtenerPedido(string usuarioId, string pedidoId);
        Task<Pedido> CancelarPedido(string usuarioId, string pedidoId);
        Task<Pedido> CambiarEstadoDePedido(string usuarioId, string pedidoId, EstadoPedido nuevoEstado);
    }

    public class ServicioDePedidos : IServicioDePedidos
    {
        private static readonly HashSet<(EstadoPedido, EstadoPedido)> TransicionesPermitidas =
        [
            (EstadoPedido.Pagado, EstadoPedido.Enviado),
            (EstadoPedido.Enviado, EstadoPedido.Entregado),
            (EstadoPedido.Pagado, EstadoPedido.Cancelado)
        ];

        private readonly IRepositorioDePedidos _repositorioDePedidos;
        private readonly IRepositorioDePagos _repositorioDePagos;
        private readonly IRepositorioDeProductos _repositorioDeProductos;
        private readonly IServicioDeValidacionDeUsuarios _servicioDeValidacionDeUsuarios;
        private readonly IMongoClient _mongoClient;

        public ServicioDePedidos(IRepositorioDePedidos repositorioDePedidos,
            IRepositorioDePagos repositorioDePagos,
            IRepositorioDeProductos repositorioDeProductos,
            IServicioDeValidacionDeUsuarios servicioDeValidacionDeUsuarios,
            IMongoClient mongoClient)
        {
            _repositorioDePedidos = repositorioDePedidos ?? throw new ArgumentNullException(nameof(repositorioDePedidos));
            _repositorioDePagos = repositorioDePagos ?? throw new ArgumentNullException(nameof(repositorioDePagos));
            _repositorioDeProductos = repositorioDeProductos ?? throw new ArgumentNullException(nameof(repositorioDeProductos));
            _servicioDeValidacionDeUsuarios = servicioDeValidacionDeUsuarios ?? throw new ArgumentNullException(nameof(servicioDeValidacionDeUsuarios));
            _mongoClient = mongoClient ?? throw new ArgumentNullException(nameof(mongoClient));
        }

        public async Task<ResultadoPaginado<Pedido>> ObtenerPedidosDeUsuario(string usuarioId, int numeroDePagina, int cantidadPorPagina)
        {
            await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);

            return await _repositorioDePedidos.ObtenerListaDePedidos(usuarioId, null, numeroDePagina, cantidadPorPagina);
        }

        public async Task<ResultadoPaginado<Pedido>> ObtenerListaDePedidos(string usuarioId, EstadoPedido? estado, int numeroDePagina, int cantidadPorPagina)
        {
            await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);

            return await _repositorioDePedidos.ObtenerListaDePedidos(null, estado, numeroDePagina, cantidadPorPagina);
        }

        public async Task<Pedido> ObtenerPedido(string usuarioId, string pedidoId)
        {
            var usuario = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);

            return await ObtenerPedidoVisibleParaUsuario(usuario, pedidoId);
        }

        public async Task<Pedido> CancelarPedido(string usuarioId, string pedidoId)
        {
            var usuario = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);
            var pedido = await ObtenerPedidoVisibleParaUsuario(usuario, pedidoId);

            return await AplicarCambioDeEstado(pedido, EstadoPedido.Cancelado);
        }

        public async Task<Pedido> CambiarEstadoDePedido(string usuarioId, string pedidoId, EstadoPedido nuevoEstado)
        {
            await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);

            var pedido = await _repositorioDePedidos.ObtenerPedidoPorId(pedidoId) ?? throw new PedidoNoEncontradoException();

            return await AplicarCambioDeEstado(pedido, nuevoEstado);
        }

        private async Task<Pedido> ObtenerPedidoVisibleParaUsuario(Usuario usuario, string pedidoId)
        {
            var pedido = await _repositorioDePedidos.ObtenerPedidoPorId(pedidoId);

            if (pedido == null || (usuario.Rol == Constantes.COMPRADOR && pedido.UsuarioId != usuario.Id))
            {
                throw new PedidoNoEncontradoException();
            }

            return pedido;
        }

        private async Task<Pedido> AplicarCambioDeEstado(Pedido pedido, EstadoPedido nuevoEstado)
        {
            if (!TransicionesPermitidas.Contains((pedido.Estado, nuevoEstado)))
            {
                throw new EstadoDePedidoInvalidoException($"No se puede cambiar un pedido de {pedido.Estado} a {nuevoEstado}.");
            }

            var fechaYHora = DateTime.UtcNow;

            if (nuevoEstado != EstadoPedido.Cancelado)
            {
                if (await _repositorioDePedidos.ActualizarEstadoDePedido(pedido.Id, pedido.Estado, nuevoEstado, fechaYHora) == 0)
                {
                    throw new EstadoDePedidoInvalidoException("El pedido cambió de estado mientras se procesaba. Inténtalo nuevamente.");
                }
            }
            else
            {
                using var sesion = await _mongoClient.StartSessionAsync();

                await sesion.WithTransactionAsync(async (s, ct) =>
                {
                    if (await _repositorioDePedidos.ActualizarEstadoDePedido(pedido.Id, pedido.Estado, nuevoEstado, fechaYHora, s) == 0)
                    {
                        throw new EstadoDePedidoInvalidoException("El pedido cambió de estado mientras se procesaba. Inténtalo nuevamente.");
                    }

                    foreach (var item in pedido.Items)
                    {
                        await _repositorioDeProductos.ModificarExistencias(item.ProductoId, item.Cantidad, s);
                    }

                    await _repositorioDePagos.ActualizarEstadoDePago(pedido.PagoId, EstadoPago.Reembolsado, "Pedido cancelado.", s);

                    return true;
                });
            }

            pedido.Estado = nuevoEstado;
            pedido.FechaModificacion = fechaYHora;

            return pedido;
        }
    }
}
