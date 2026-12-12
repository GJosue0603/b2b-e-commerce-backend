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
    [Route("v1/usuarios")]
    [Authorize]
    [Produces("application/json")]
    public class ControladorDeUsuarios : Controller
    {
        private readonly IServicioDeUsuarios _servicioDeUsuarios;

        private readonly IServicioDeValidacionDeUsuarios _servicioDeValidacionDeUsuarios;

        public ControladorDeUsuarios(IServicioDeUsuarios servicioDeUsuarios, IServicioDeValidacionDeUsuarios servicioDeValidacionDeUsuarios)
        {
            _servicioDeUsuarios = servicioDeUsuarios ?? throw new ArgumentNullException(nameof(servicioDeUsuarios));
            _servicioDeValidacionDeUsuarios = servicioDeValidacionDeUsuarios;
        }

        [HttpPut("{usuarioId}/estado")]
        [Authorize(Roles = Constantes.ADMINISTRADOR)]
        [ProducesResponseType(typeof(RespuestaDeUsuario), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ActualizarEstado(string usuarioId, [FromBody] ActualizacionDeEstadoDeUsuario solicitud)
        {
            var administrador = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (administrador == null) return Unauthorized();
            if (!ObjectId.TryParse(usuarioId, out var id) || solicitud.Activo is not bool activo)
                return BadRequest("Indica un usuario y un estado válidos.");
            if (!activo && string.Equals(administrador, id.ToString(), StringComparison.OrdinalIgnoreCase))
                return Conflict("No puedes inactivar tu propia cuenta.");

            var usuario = await _servicioDeUsuarios.ActualizarEstado(administrador, id.ToString(), activo);
            return usuario == null ? NotFound() : Ok(usuario);
        }

        [HttpPut("perfil")]
        [ProducesResponseType(typeof(RespuestaDeUsuario), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ActualizarPerfil([FromBody] ActualizacionDePerfil solicitud)
        {
            var usuarioActual = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioActual is null)
            {
                return Unauthorized();
            }

            var telefono = UtilidadesTelefono.FormatearParaBaseDeDatos(solicitud.Telefono);
            if (telefono.Length == 0)
            {
                return BadRequest("El formato del número de teléfono no es válido.");
            }

            solicitud.Nombre = solicitud.Nombre.Trim();
            solicitud.Apellido1 = solicitud.Apellido1.Trim();
            solicitud.Apellido2 = solicitud.Apellido2?.Trim();
            solicitud.Telefono = telefono;

            var perfil = await _servicioDeUsuarios.ActualizarPerfil(usuarioActual, solicitud);
            return Ok(perfil);
        }

        [HttpGet]
        [Route("{usuarioId}")]
        [ProducesResponseType(typeof(RespuestaDeUsuario), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerUsuario(string usuarioId)
        {
            if (string.IsNullOrWhiteSpace(usuarioId))
            {
                return BadRequest("El UsuarioId es requerido.");
            }

            if (!ObjectId.TryParse(usuarioId, out var id))
            {
                return BadRequest("UsuarioId debe ser un ObjectId (24 hex string) válido.");
            }

            var usuarioActual = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioActual is null)
            {
                return Unauthorized();
            }

            if (string.Equals(id.ToString(), usuarioActual, StringComparison.OrdinalIgnoreCase))
            {
                var perfil = await _servicioDeUsuarios.ObtenerPerfil(usuarioActual);
                return Ok(perfil);
            }

            if (!User.IsInRole(Constantes.ADMINISTRADOR))
            {
                return Forbid();
            }

            await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioActual, Constantes.ADMINISTRADOR);
            var res = await _servicioDeUsuarios.ObtenerUsuarioPorId(id.ToString());

            if (res != null)
            {
                return Ok(MapeadorDeUsuarios.ARespuestaDeUsuario(res));
            }

            return NotFound("Usuario no encontrado.");
        }

        [HttpGet]
        [Route("")]
        [Authorize(Roles = Constantes.ADMINISTRADOR)]
        [ProducesResponseType(typeof(ResultadoPaginado<RespuestaDeUsuario>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerListaDeUsuarios(bool? activo = null, int numeroDePagina = 1, int cantidadPorPagina = 25)
        {
            if (numeroDePagina < 1)
            {
                return BadRequest("El número de página tiene que ser mayor o igual a 1.");
            }

            if (cantidadPorPagina < 1 || cantidadPorPagina > 100)
            {
                return BadRequest("La cantidad de usuarios por página tiene que estar entre 1 y 100.");
            }

            long cantidadDeRegistrosAOmitir = ((long)numeroDePagina - 1) * cantidadPorPagina;
            if (cantidadDeRegistrosAOmitir > int.MaxValue)
            {
                return BadRequest("El número de página solicitado supera el límite permitido.");
            }

            var usuarioActual = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);
            if (usuarioActual is null)
            {
                return Unauthorized();
            }

            await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioActual, Constantes.ADMINISTRADOR);
            var res = await _servicioDeUsuarios.ObtenerListaDeUsuarios(activo, numeroDePagina, cantidadPorPagina);

            return Ok(res);
        }
    }
}
