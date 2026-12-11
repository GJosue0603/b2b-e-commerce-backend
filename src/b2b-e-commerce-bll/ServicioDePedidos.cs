using b2b_e_commerce_models;
using b2b_e_commerce_models.Enum;
using b2b_e_commerce_repository;

namespace b2b_e_commerce_bll
{
    public interface IServicioDePedidos
    {
        Task<ResultadoPaginado<RespuestaDePedido>> ObtenerPedidosPropios(string usuarioId, EstadoPedido? estado, int numeroDePagina, int cantidadPorPagina);
        Task<RespuestaDePedido?> ObtenerPedidoPropio(string usuarioId, string pedidoId);
        Task<ResultadoPaginado<RespuestaDePedido>> ObtenerPedidosAdministrativos(string administradorId, EstadoPedido? estado, int numeroDePagina, int cantidadPorPagina);
        Task<RespuestaDePedido?> ObtenerPedidoAdministrativo(string administradorId, string pedidoId);
        Task<(RespuestaDePedido? Pedido, bool Conflicto)> ActualizarEstado(string administradorId, string pedidoId, EstadoPedido estado);
    }

    public class ServicioDePedidos : IServicioDePedidos
    {
        private readonly IRepositorioDePedidos _repositorioDePedidos;
        private readonly IServicioDeValidacionDeUsuarios _servicioDeValidacionDeUsuarios;

        public ServicioDePedidos(IRepositorioDePedidos repositorioDePedidos, IServicioDeValidacionDeUsuarios servicioDeValidacionDeUsuarios)
        {
            _repositorioDePedidos = repositorioDePedidos;
            _servicioDeValidacionDeUsuarios = servicioDeValidacionDeUsuarios;
        }

        public async Task<ResultadoPaginado<RespuestaDePedido>> ObtenerPedidosPropios(string usuarioId, EstadoPedido? estado, int numeroDePagina, int cantidadPorPagina)
        {
            await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);
            return await ObtenerPedidos(usuarioId, estado, numeroDePagina, cantidadPorPagina);
        }

        public async Task<RespuestaDePedido?> ObtenerPedidoPropio(string usuarioId, string pedidoId)
        {
            await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);
            var pedido = await _repositorioDePedidos.ObtenerPedido(pedidoId, usuarioId);
            return pedido == null ? null : ConstruirRespuesta(pedido);
        }

        public async Task<ResultadoPaginado<RespuestaDePedido>> ObtenerPedidosAdministrativos(string administradorId, EstadoPedido? estado, int numeroDePagina, int cantidadPorPagina)
        {
            await _servicioDeValidacionDeUsuarios.ValidarUsuario(administradorId, Constantes.ADMINISTRADOR);
            return await ObtenerPedidos(null, estado, numeroDePagina, cantidadPorPagina);
        }

        public async Task<RespuestaDePedido?> ObtenerPedidoAdministrativo(string administradorId, string pedidoId)
        {
            await _servicioDeValidacionDeUsuarios.ValidarUsuario(administradorId, Constantes.ADMINISTRADOR);
            var pedido = await _repositorioDePedidos.ObtenerPedido(pedidoId);
            return pedido == null ? null : ConstruirRespuesta(pedido);
        }

        public async Task<(RespuestaDePedido? Pedido, bool Conflicto)> ActualizarEstado(string administradorId, string pedidoId, EstadoPedido estado)
        {
            await _servicioDeValidacionDeUsuarios.ValidarUsuario(administradorId, Constantes.ADMINISTRADOR);

            var estadoAnterior = estado switch
            {
                EstadoPedido.Enviado => EstadoPedido.Pagado,
                EstadoPedido.Entregado => EstadoPedido.Enviado,
                _ => throw new ArgumentOutOfRangeException(nameof(estado))
            };

            var actualizado = await _repositorioDePedidos.ActualizarEstado(pedidoId, estadoAnterior, estado);
            if (actualizado != null)
            {
                return (ConstruirRespuesta(actualizado), false);
            }

            var pedido = await _repositorioDePedidos.ObtenerPedido(pedidoId);
            if (pedido == null)
            {
                return (null, false);
            }

            return pedido.Estado == estado ? (ConstruirRespuesta(pedido), false) : (null, true);
        }

        private async Task<ResultadoPaginado<RespuestaDePedido>> ObtenerPedidos(string? usuarioId, EstadoPedido? estado, int numeroDePagina, int cantidadPorPagina)
        {
            var pedidos = await _repositorioDePedidos.ObtenerPedidos(usuarioId, estado, numeroDePagina, cantidadPorPagina);
            return new ResultadoPaginado<RespuestaDePedido>(pedidos.Items.Select(ConstruirRespuesta), pedidos.CantidadTotalDeItems, numeroDePagina, cantidadPorPagina);
        }

        private static RespuestaDePedido ConstruirRespuesta(Pedido pedido)
        {
            return new RespuestaDePedido
            {
                Id = pedido.Id,
                UsuarioId = pedido.UsuarioId,
                Estado = pedido.Estado,
                Items = pedido.Items,
                MontoCrc = pedido.MontoCrc,
                EsPyme = pedido.EsPyme,
                FechaCreacion = pedido.FechaCreacion,
                FechaModificacion = pedido.FechaModificacion
            };
        }
    }
}
