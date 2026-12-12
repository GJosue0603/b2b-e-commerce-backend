using System.Net;
using b2b_e_commerce_bll;
using b2b_e_commerce_models;
using b2b_e_commerce_models.Enum;
using b2b_e_commerce_utilities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;

namespace b2b_e_commerce_api.Controladores
{
    [ApiController]
    [Route("v1/pedidos")]
    [Produces("application/json")]
    [Authorize]
    public class ControladorDePedidos : Controller
    {
        private readonly IServicioDePedidos _servicioDePedidos;

        public ControladorDePedidos(IServicioDePedidos servicioDePedidos)
        {
            _servicioDePedidos = servicioDePedidos;
        }

        [HttpGet]
        [ProducesResponseType(typeof(ResultadoPaginado<RespuestaDePedido>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerPedidosPropios(EstadoPedido? estado = null, int numeroDePagina = 1, int cantidadPorPagina = 25)
        {
            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioId is null)
            {
                return Unauthorized();
            }

            if (!EsConsultaValida(estado, numeroDePagina, cantidadPorPagina))
            {
                return BadRequest("El estado o la paginación solicitada no es válida.");
            }

            var pedidos = await _servicioDePedidos.ObtenerPedidosPropios(usuarioId, estado, numeroDePagina, cantidadPorPagina);
            return Ok(pedidos);
        }

        [HttpGet("{pedidoId}")]
        [ProducesResponseType(typeof(RespuestaDePedido), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerPedidoPropio(string pedidoId)
        {
            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioId is null)
            {
                return Unauthorized();
            }

            if (!ObjectId.TryParse(pedidoId, out var id))
            {
                return BadRequest("El identificador del pedido no es válido.");
            }

            var pedido = await _servicioDePedidos.ObtenerPedidoPropio(usuarioId, id.ToString());
            return pedido == null ? NotFound() : Ok(pedido);
        }

        [HttpGet("administracion")]
        [Authorize(Roles = Constantes.ADMINISTRADOR)]
        [ProducesResponseType(typeof(ResultadoPaginado<RespuestaDePedido>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerPedidosAdministrativos(EstadoPedido? estado = null, int numeroDePagina = 1, int cantidadPorPagina = 25)
        {
            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioId is null)
            {
                return Unauthorized();
            }

            if (!EsConsultaValida(estado, numeroDePagina, cantidadPorPagina))
            {
                return BadRequest("El estado o la paginación solicitada no es válida.");
            }

            var pedidos = await _servicioDePedidos.ObtenerPedidosAdministrativos(usuarioId, estado, numeroDePagina, cantidadPorPagina);
            return Ok(pedidos);
        }

        [HttpGet("administracion/{pedidoId}")]
        [Authorize(Roles = Constantes.ADMINISTRADOR)]
        [ProducesResponseType(typeof(RespuestaDePedido), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerPedidoAdministrativo(string pedidoId)
        {
            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioId is null)
            {
                return Unauthorized();
            }

            if (!ObjectId.TryParse(pedidoId, out var id))
            {
                return BadRequest("El identificador del pedido no es válido.");
            }

            var pedido = await _servicioDePedidos.ObtenerPedidoAdministrativo(usuarioId, id.ToString());
            return pedido == null ? NotFound() : Ok(pedido);
        }

        [HttpPut("administracion/{pedidoId}/estado")]
        [Authorize(Roles = Constantes.ADMINISTRADOR)]
        [ProducesResponseType(typeof(RespuestaDePedido), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ActualizarEstado(string pedidoId, [FromBody] ActualizacionDeEstadoDePedido solicitud)
        {
            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioId is null)
            {
                return Unauthorized();
            }

            if (!ObjectId.TryParse(pedidoId, out var id))
            {
                return BadRequest("El identificador del pedido no es válido.");
            }

            if (solicitud.Estado is not { } destino || !Enum.IsDefined(destino) ||
                (solicitud.EstadoAnterior is { } anterior && !Enum.IsDefined(anterior)))
            {
                return BadRequest("Los estados válidos son Pagado, Enviado y Entregado.");
            }

            var resultado = await _servicioDePedidos.ActualizarEstado(usuarioId, id.ToString(), destino, solicitud.EstadoAnterior);
            if (resultado.Conflicto)
            {
                return Conflict("El estado del pedido cambió. Actualice la vista antes de guardar.");
            }

            return resultado.Pedido == null ? NotFound() : Ok(resultado.Pedido);
        }

        private static bool EsConsultaValida(EstadoPedido? estado, int numeroDePagina, int cantidadPorPagina)
        {
            return (estado == null || Enum.IsDefined(estado.Value)) && numeroDePagina >= 1 && cantidadPorPagina is >= 1 and <= 100 && ((long)numeroDePagina - 1) * cantidadPorPagina <= int.MaxValue;
        }
    }
}
