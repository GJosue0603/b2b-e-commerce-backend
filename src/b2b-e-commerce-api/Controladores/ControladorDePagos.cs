using System.Net;
using b2b_e_commerce_bll;
using b2b_e_commerce_models;
using b2b_e_commerce_utilities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace b2b_e_commerce_api.Controladores
{
    [ApiController]
    [Route("v1/pagos")]
    [Produces("application/json")]
    [Authorize(Roles = Constantes.COMPRADOR + "," + Constantes.VENDEDOR + "," + Constantes.ADMINISTRADOR)]
    public class ControladorDePagos : Controller
    {
        private readonly IServicioDePagos _servicioDePagos;

        public ControladorDePagos(IServicioDePagos servicioDePagos)
        {
            _servicioDePagos = servicioDePagos;
        }

        [HttpPost]
        [ProducesResponseType(typeof(RespuestaDeCreacionDePago), (int)HttpStatusCode.Created)]
        public async Task<IActionResult> CrearPago([FromHeader(Name = "Idempotency-Key")] Guid claveIdempotencia)
        {
            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioId == null)
            {
                return Unauthorized();
            }

            if (claveIdempotencia == Guid.Empty)
            {
                return BadRequest("Idempotency-Key es obligatoria y debe ser un UUID válido.");
            }

            var respuesta = await _servicioDePagos.CrearPago(usuarioId, claveIdempotencia);
            return Created((string?)null, respuesta);
        }

        [HttpPost("{pagoId}/captura")]
        [ProducesResponseType(typeof(RespuestaDeCapturaDePago), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> CapturarPago(string pagoId)
        {
            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioId == null)
            {
                return Unauthorized();
            }

            var respuesta = await _servicioDePagos.CapturarPago(usuarioId, pagoId);
            return respuesta == null ? NotFound() : Ok(respuesta);
        }
    }
}
