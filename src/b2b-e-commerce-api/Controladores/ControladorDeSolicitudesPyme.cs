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
        private const string ROLES_CON_ACCESO_A_SOLICITUD = Constantes.COMPRADOR + "," + Constantes.ADMINISTRADOR;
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
        [Authorize(Roles = ROLES_CON_ACCESO_A_SOLICITUD)]
        [ProducesResponseType(typeof(ResultadoPaginado<RespuestaDeSolicitudPyme>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerSolicitudes(EstadoSolicitudPyme? estado = null, int numeroDePagina = 1, int cantidadPorPagina = 25, bool mias = false)
        {
            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioId == null)
            {
                return Unauthorized();
            }

            var respuesta = await _servicioDeSolicitudesPyme.ObtenerSolicitudes(usuarioId, estado, numeroDePagina, cantidadPorPagina, mias);
            return Ok(respuesta);
        }

        [HttpGet("{solicitudId}")]
        [Authorize(Roles = ROLES_CON_ACCESO_A_SOLICITUD)]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [ProducesResponseType(typeof(RespuestaDeSolicitudPyme), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerSolicitud(string solicitudId)
        {
            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioId == null)
            {
                return Unauthorized();
            }

            var respuesta = await _servicioDeSolicitudesPyme.ObtenerSolicitud(usuarioId, solicitudId);
            return Ok(respuesta);
        }

        [HttpGet("{solicitudId}/constancia")]
        [Authorize(Roles = ROLES_CON_ACCESO_A_SOLICITUD)]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [Produces("application/pdf")]
        [ProducesResponseType(typeof(FileStreamResult), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> DescargarConstancia(string solicitudId)
        {
            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioId == null)
            {
                return Unauthorized();
            }

            var constancia = await _servicioDeSolicitudesPyme.DescargarConstancia(usuarioId, solicitudId);
            return File(constancia, "application/pdf", "constancia-pyme.pdf");
        }

        [HttpPut("{solicitudId}/resolucion")]
        [Authorize(Roles = Constantes.ADMINISTRADOR)]
        [ProducesResponseType(typeof(RespuestaDeSolicitudPyme), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ResolverSolicitud(string solicitudId, [FromBody] SolicitudDeResolucionPyme resolucion)
        {
            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioId == null)
            {
                return Unauthorized();
            }

            var respuesta = await _servicioDeSolicitudesPyme.ResolverSolicitud(usuarioId, solicitudId, resolucion);
            return Ok(respuesta);
        }
    }
}
