using b2b_e_commerce_bll;
using b2b_e_commerce_models;
using b2b_e_commerce_models.Enum;
using b2b_e_commerce_utilities;
using b2b_e_commerce_utilities.Excepciones;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using System.Net;

namespace b2b_e_commerce_api.Controladores
{
    [ApiController]
    [Route("v1/pedidos")]
    [Produces("application/json")]
    [Authorize]
    public class ControladorDePedidos : Controller
    {
        private const string RolesConCarrito = Constantes.COMPRADOR + "," + Constantes.VENDEDOR + "," + Constantes.ADMINISTRADOR;
        private const string RolesDeGestion = Constantes.VENDEDOR + "," + Constantes.ADMINISTRADOR;

        private readonly IServicioDePedidos _servicioDePedidos;
        private string UsuarioIdActual => UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User)!;

        public ControladorDePedidos(IServicioDePedidos servicioDePedidos)
        {
            _servicioDePedidos = servicioDePedidos ?? throw new ArgumentNullException(nameof(servicioDePedidos));
        }

        [HttpGet]
        [Route("")]
        [Authorize(Roles = RolesConCarrito)]
        [ProducesResponseType(typeof(ResultadoPaginado<Pedido>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerMisPedidos(int numeroDePagina = 1, int cantidadPorPagina = 25)
        {
            var error = ValidarPaginacion(numeroDePagina, cantidadPorPagina);

            if (error != null)
            {
                return BadRequest(error);
            }

            var res = await _servicioDePedidos.ObtenerPedidosDeUsuario(UsuarioIdActual, numeroDePagina, cantidadPorPagina);

            return Ok(res);
        }

        [HttpGet]
        [Route("todos")]
        [Authorize(Roles = RolesDeGestion)]
        [ProducesResponseType(typeof(ResultadoPaginado<Pedido>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerListaDePedidos(EstadoPedido? estado = null, int numeroDePagina = 1, int cantidadPorPagina = 25)
        {
            var error = ValidarPaginacion(numeroDePagina, cantidadPorPagina);

            if (error != null)
            {
                return BadRequest(error);
            }

            var res = await _servicioDePedidos.ObtenerListaDePedidos(UsuarioIdActual, estado, numeroDePagina, cantidadPorPagina);

            return Ok(res);
        }

        [HttpGet]
        [Route("{pedidoId}")]
        [Authorize(Roles = RolesConCarrito)]
        [ProducesResponseType(typeof(Pedido), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerPedido(string pedidoId)
        {
            if (!ObjectId.TryParse(pedidoId, out _))
            {
                return BadRequest("PedidoId debe ser un ObjectId (24 hex string) válido.");
            }

            try
            {
                var res = await _servicioDePedidos.ObtenerPedido(UsuarioIdActual, pedidoId);

                return Ok(res);
            }
            catch (PedidoNoEncontradoException ex)
            {
                return NotFound(ex.Message);
            }
        }

        [HttpPost]
        [Route("{pedidoId}/cancelar")]
        [Authorize(Roles = RolesConCarrito)]
        [ProducesResponseType(typeof(Pedido), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> CancelarPedido(string pedidoId)
        {
            if (!ObjectId.TryParse(pedidoId, out _))
            {
                return BadRequest("PedidoId debe ser un ObjectId (24 hex string) válido.");
            }

            try
            {
                var res = await _servicioDePedidos.CancelarPedido(UsuarioIdActual, pedidoId);

                return Ok(res);
            }
            catch (PedidoNoEncontradoException ex)
            {
                return NotFound(ex.Message);
            }
            catch (EstadoDePedidoInvalidoException ex)
            {
                return Conflict(ex.Message);
            }
        }

        [HttpPut]
        [Route("{pedidoId}/estado")]
        [Authorize(Roles = RolesDeGestion)]
        [ProducesResponseType(typeof(Pedido), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> CambiarEstadoDePedido(string pedidoId, [FromBody] SolicitudDeEstadoPedido solicitud)
        {
            if (!ObjectId.TryParse(pedidoId, out _))
            {
                return BadRequest("PedidoId debe ser un ObjectId (24 hex string) válido.");
            }

            if (solicitud == null)
            {
                return BadRequest("El estado es requerido.");
            }

            try
            {
                var res = await _servicioDePedidos.CambiarEstadoDePedido(UsuarioIdActual, pedidoId, solicitud.Estado);

                return Ok(res);
            }
            catch (PedidoNoEncontradoException ex)
            {
                return NotFound(ex.Message);
            }
            catch (EstadoDePedidoInvalidoException ex)
            {
                return Conflict(ex.Message);
            }
        }

        private static string? ValidarPaginacion(int numeroDePagina, int cantidadPorPagina)
        {
            if (numeroDePagina < 1)
            {
                return "El número de página tiene que ser mayor o igual a 1.";
            }

            if (cantidadPorPagina < 1 || cantidadPorPagina > 100)
            {
                return "La cantidad de pedidos por página tiene que estar entre 1 y 100.";
            }

            if (((long)numeroDePagina - 1) * cantidadPorPagina > int.MaxValue)
            {
                return "El número de página solicitado supera el límite permitido.";
            }

            return null;
        }
    }
}
