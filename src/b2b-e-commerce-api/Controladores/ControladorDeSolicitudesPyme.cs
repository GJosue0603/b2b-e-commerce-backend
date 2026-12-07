using System.Net;
using b2b_e_commerce_bll;
using b2b_e_commerce_models;
using b2b_e_commerce_models.Enum;
using b2b_e_commerce_utilities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace b2b_e_commerce_api.Controladores
{
    [ApiController]
    [Route("v1/solicitudes-pyme")]
    [Produces("application/json")]
    public class ControladorDeSolicitudesPyme : Controller
    {
        private readonly IServicioDeSolicitudesPyme _servicioDeSolicitudesPyme;

        public ControladorDeSolicitudesPyme(IServicioDeSolicitudesPyme servicioDeSolicitudesPyme)
        {
            _servicioDeSolicitudesPyme = servicioDeSolicitudesPyme;
        }

        [HttpPost]
        [Authorize(Roles = Constantes.COMPRADOR)]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(Constantes.MAXIMO_BYTES_CONSTANCIA_PYME + 64 * 1024)]
        [ProducesResponseType(typeof(RespuestaDeCreacionDeSolicitudPyme), (int)HttpStatusCode.Created)]
        public async Task<IActionResult> CrearSolicitud([FromForm] FormularioDeSolicitudPyme formulario, IFormFile? constancia)
        {
            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioId == null)
            {
                return Unauthorized();
            }

            if (constancia == null)
            {
                return BadRequest("La constancia PYME es obligatoria.");
            }

            await using var contenido = constancia.OpenReadStream();
            var respuesta = await _servicioDeSolicitudesPyme.CrearSolicitud(usuarioId, formulario.NombreEmpresa, formulario.IdentificacionEmpresa, formulario.Observaciones, contenido);
            return Created((string?)null, respuesta);
        }

        [HttpGet]
        [Authorize(Roles = Constantes.ADMINISTRADOR)]
        [ProducesResponseType(typeof(ResultadoPaginado<RespuestaDeSolicitudPyme>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerSolicitudes(EstadoSolicitudPyme? estado = null, int numeroDePagina = 1, int cantidadPorPagina = 25)
        {
            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioId == null)
            {
                return Unauthorized();
            }

            var respuesta = await _servicioDeSolicitudesPyme.ObtenerSolicitudes(usuarioId, estado, numeroDePagina, cantidadPorPagina);
            return Ok(respuesta);
        }
    }
}
