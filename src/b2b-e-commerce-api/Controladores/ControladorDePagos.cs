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
    [Route("v1/pagos")]
    [Produces("application/json")]
    [Authorize]
    public class ControladorDePagos : Controller
    {
        private const string RolesConCarrito = Constantes.COMPRADOR + "," + Constantes.VENDEDOR + "," + Constantes.ADMINISTRADOR;
        private const string RolesDeGestion = Constantes.VENDEDOR + "," + Constantes.ADMINISTRADOR;

        private readonly IServicioDePagos _servicioDePagos;
        private string UsuarioIdActual => UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User)!;

        public ControladorDePagos(IServicioDePagos servicioDePagos)
        {
            _servicioDePagos = servicioDePagos ?? throw new ArgumentNullException(nameof(servicioDePagos));
        }

        [HttpPost]
        [Route("")]
        [Authorize(Roles = RolesConCarrito)]
        [ProducesResponseType(typeof(Pedido), (int)HttpStatusCode.Created)]
        public async Task<IActionResult> PagarCarrito([FromBody] SolicitudDePago solicitud)
        {
            if (solicitud == null)
            {
                return BadRequest("Los datos de pago son requeridos.");
            }

            var error = UtilidadesTarjeta.ObtenerErrorDeTarjeta(solicitud, DateTime.UtcNow);

            if (error != null)
            {
                return BadRequest(error);
            }

            try
            {
                var pedido = await _servicioDePagos.PagarCarrito(UsuarioIdActual, solicitud);

                return Created($"v1/pedidos/{pedido.Id}", pedido);
            }
            catch (CarritoInvalidoException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (ProductoNoEncontradoException ex)
            {
                return Conflict(ex.Message);
            }
            catch (ExistenciasInsuficientesException ex)
            {
                return Conflict(ex.Message);
            }
            catch (PagoRechazadoException ex)
            {
                return StatusCode((int)HttpStatusCode.PaymentRequired, ex.Message);
            }
        }

        [HttpGet]
        [Route("")]
        [Authorize(Roles = RolesConCarrito)]
        [ProducesResponseType(typeof(ResultadoPaginado<Pago>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerMisPagos(int numeroDePagina = 1, int cantidadPorPagina = 25)
        {
            var error = ValidarPaginacion(numeroDePagina, cantidadPorPagina);

            if (error != null)
            {
                return BadRequest(error);
            }

            var res = await _servicioDePagos.ObtenerPagosDeUsuario(UsuarioIdActual, numeroDePagina, cantidadPorPagina);

            return Ok(res);
        }

        [HttpGet]
        [Route("todos")]
        [Authorize(Roles = RolesDeGestion)]
        [ProducesResponseType(typeof(ResultadoPaginado<Pago>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerListaDePagos(EstadoPago? estado = null, int numeroDePagina = 1, int cantidadPorPagina = 25)
        {
            var error = ValidarPaginacion(numeroDePagina, cantidadPorPagina);

            if (error != null)
            {
                return BadRequest(error);
            }

            var res = await _servicioDePagos.ObtenerListaDePagos(UsuarioIdActual, estado, numeroDePagina, cantidadPorPagina);

            return Ok(res);
        }

        [HttpGet]
        [Route("{pagoId}")]
        [Authorize(Roles = RolesConCarrito)]
        [ProducesResponseType(typeof(Pago), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerPago(string pagoId)
        {
            if (!ObjectId.TryParse(pagoId, out _))
            {
                return BadRequest("PagoId debe ser un ObjectId (24 hex string) válido.");
            }

            try
            {
                var res = await _servicioDePagos.ObtenerPago(UsuarioIdActual, pagoId);

                return Ok(res);
            }
            catch (PagoNoEncontradoException ex)
            {
                return NotFound(ex.Message);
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
                return "La cantidad de pagos por página tiene que estar entre 1 y 100.";
            }

            if (((long)numeroDePagina - 1) * cantidadPorPagina > int.MaxValue)
            {
                return "El número de página solicitado supera el límite permitido.";
            }

            return null;
        }
    }
}
