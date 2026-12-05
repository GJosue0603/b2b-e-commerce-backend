using b2b_e_commerce_bll;
using b2b_e_commerce_models;
using b2b_e_commerce_utilities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using System.Net;

namespace b2b_e_commerce_api.Controladores
{
    [ApiController]
    [Route("v1/carrito")]
    [Produces("application/json")]
    [Authorize]
    public class ControladorDeCarrito : Controller
    {
        private const string RolesConCarrito = Constantes.COMPRADOR + "," + Constantes.VENDEDOR + "," + Constantes.ADMINISTRADOR;

        private readonly IServicioDeCarrito _servicioDeCarrito;
        private string UsuarioIdActual => UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User)!;

        public ControladorDeCarrito(IServicioDeCarrito servicioDeCarrito)
        {
            _servicioDeCarrito = servicioDeCarrito ?? throw new ArgumentNullException(nameof(servicioDeCarrito));
        }

        [HttpGet]
        [Route("")]
        [Authorize(Roles = RolesConCarrito)]
        [ProducesResponseType(typeof(RespuestaDeCarrito), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerCarrito()
        {
            var res = await _servicioDeCarrito.ObtenerCarrito(UsuarioIdActual);

            return Ok(res);
        }

        [HttpPost]
        [Route("items")]
        [Authorize(Roles = RolesConCarrito)]
        [ProducesResponseType(typeof(RespuestaDeCarrito), (int)HttpStatusCode.Created)]
        [ProducesResponseType((int)HttpStatusCode.Conflict)]
        [ProducesResponseType((int)HttpStatusCode.BadRequest)]
        [ProducesResponseType((int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> AgregarProductoAlCarrito([FromBody] SolicitudDeNuevoItemCarrito solicitud)
        {
            if (!ObjectId.TryParse(solicitud.ProductoId, out var id))
            {
                return BadRequest("ProductoId debe ser un ObjectId (24 hex string) válido.");
            }

            var respuesta = await _servicioDeCarrito.AgregarProductoAlCarrito(UsuarioIdActual, id.ToString(), solicitud.Cantidad);

            return Created((string?)null, respuesta);
        }

        [HttpPut]
        [Route("items/{productoId}")]
        [Authorize(Roles = RolesConCarrito)]
        [ProducesResponseType(typeof(RespuestaDeCarrito), (int)HttpStatusCode.OK)]
        [ProducesResponseType((int)HttpStatusCode.BadRequest)]
        [ProducesResponseType((int)HttpStatusCode.NotFound)]
        [ProducesResponseType((int)HttpStatusCode.Conflict)]
        public async Task<IActionResult> ReemplazarCantidad(string productoId, [FromBody] SolicitudDeItemCarrito solicitud)
        {
            if (string.IsNullOrWhiteSpace(productoId))
            {
                return BadRequest("El ProductoId es requerido.");
            }

            if (!ObjectId.TryParse(productoId, out var id))
            {
                return BadRequest("ProductoId debe ser un ObjectId (24 hex string) válido.");
            }

            if (solicitud == null)
            {
                return BadRequest("La cantidad es requerida.");
            }

            var res = await _servicioDeCarrito.ReemplazarCantidad(UsuarioIdActual, id.ToString(), solicitud.Cantidad);

            return Ok(res);
        }

        [HttpDelete]
        [Route("items/{productoId}")]
        [Authorize(Roles = RolesConCarrito)]
        [ProducesResponseType(typeof(RespuestaDeCarrito), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> QuitarProducto(string productoId)
        {
            if (string.IsNullOrWhiteSpace(productoId))
            {
                return BadRequest("El ProductoId es requerido.");
            }

            if (!ObjectId.TryParse(productoId, out var id))
            {
                return BadRequest("ProductoId debe ser un ObjectId (24 hex string) válido.");
            }

            var res = await _servicioDeCarrito.QuitarProducto(UsuarioIdActual, productoId);

            return Ok(res);
        }

        [HttpDelete]
        [Route("")]
        [Authorize(Roles = RolesConCarrito)]
        [ProducesResponseType(typeof(string), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> VaciarCarrito()
        {
            await _servicioDeCarrito.VaciarCarrito(UsuarioIdActual);

            return Ok("El carrito se vació correctamente.");
        }
    }
}
