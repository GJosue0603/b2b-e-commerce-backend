using b2b_e_commerce_bll;
using b2b_e_commerce_models;
using b2b_e_commerce_models.Enum;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using System.Net;
using b2b_e_commerce_utilities;

namespace b2b_e_commerce_api.Controladores
{
    [ApiController]
    [Route("v1/categorias")]
    [Produces("application/json")]
    public class ControladorDeCategorias : Controller
    {
        private readonly IServicioDeCategorias _servicioDeCategorias;
        public ControladorDeCategorias(IServicioDeCategorias servicioDeCategorias)
        {
            _servicioDeCategorias = servicioDeCategorias ?? throw new ArgumentNullException(nameof(servicioDeCategorias));
        }

        [HttpGet]
        [Route("{categoriaId}")]
        [ProducesResponseType(typeof(RespuestaDeCategoria), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerCategoria(string categoriaId)
        {
            if (string.IsNullOrWhiteSpace(categoriaId))
            {
                return BadRequest("La CategoriaId es requerido.");
            }

            if (!ObjectId.TryParse(categoriaId, out _))
            {
                return BadRequest("CategoriaId debe ser un ObjectId (24 hex string) válido.");
            }

            var res = await _servicioDeCategorias.ObtenerCategoriaPorId(categoriaId);

            if (res == null || !res.Activo)
            {
                return NotFound("Categoria no encontrada.");
            }

            return Ok(MapeadorDeCategorias.ARespuestaDeCategoria(res));
        }

        [HttpGet]
        [Route("")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [ProducesResponseType(typeof(ResultadoPaginado<RespuestaDeCategoria>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerListaDeCategorias(bool? activo = null, int numeroDePagina = 1, int cantidadPorPagina = 25)
        {
            if (!UtilidadesPaginacion.EsValida(numeroDePagina, cantidadPorPagina))
            {
                return BadRequest("La paginación supera los límites permitidos.");
            }

            var usuarioId = activo == false ? UtilidadesUsuario.ObtenerIdUsuarioAutenticado(User) : null;
            var res = await _servicioDeCategorias.ObtenerListaDeCategorias(activo ?? true, numeroDePagina, cantidadPorPagina, usuarioId);

            return Ok(res);
        }
        [HttpPost]
        [Route("")]
        [Authorize(Roles = Constantes.ADMINISTRADOR)]
        [ProducesResponseType(typeof(Categoria), (int)HttpStatusCode.Created)]
        public async Task<IActionResult> InsertarCategoria([FromBody] SolicitudDeCategoria solicitud)
        {
            if (solicitud == null)
            {
                return BadRequest("La categoría es requerida.");
            }

            if (string.IsNullOrWhiteSpace(solicitud.Nombre))
            {
                return BadRequest("El nombre de la categoría es requerido.");
            }

            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);

            if (string.IsNullOrWhiteSpace(usuarioId))
            {
                return Unauthorized("No se pudo identificar al usuario autenticado.");
            }
            var categoria = await _servicioDeCategorias.InsertarCategoria(solicitud, usuarioId);
            return Created((string?)null, categoria);
        }

        [HttpPut]
        [Route("{categoriaId}")]
        [Authorize(Roles = Constantes.ADMINISTRADOR)]
        [ProducesResponseType(typeof(Categoria), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ModificarCategoria(string categoriaId, [FromBody] SolicitudDeCategoria solicitud)
        {
            if (string.IsNullOrWhiteSpace(categoriaId))
            {
                return BadRequest("El ID de la categoría es requerido.");
            }

            if (!ObjectId.TryParse(categoriaId, out _))
            {
                return BadRequest("El ID de la categoría no es válido.");
            }

            if (solicitud == null)
            {
                return BadRequest("La categoría es requerida.");
            }

            if (string.IsNullOrWhiteSpace(solicitud.Nombre))
            {
                return BadRequest("El nombre de la categoría es requerido.");
            }

            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);

            if (string.IsNullOrWhiteSpace(usuarioId))
            {
                return Unauthorized("No se pudo identificar al usuario autenticado.");
            }

            var categoria = await _servicioDeCategorias.ModificarCategoria(categoriaId, solicitud, usuarioId);

            if (categoria == null)
            {
                return NotFound("La categoría no existe o está inactiva.");
            }

            return Ok(categoria);
        }
        [HttpDelete]
        [Route("{categoriaId}")]
        [Authorize(Roles = Constantes.ADMINISTRADOR)]
        public async Task<IActionResult> DesactivarCategoria(string categoriaId)
        {
            if (string.IsNullOrWhiteSpace(categoriaId))
            {
                return BadRequest("El ID de la categoría es requerido.");
            }

            if (!ObjectId.TryParse(categoriaId, out _))
            {
                return BadRequest("El ID de la categoría no es válido.");
            }

            var usuarioId = UtilidadesUsuario.ObtenerIdUsuarioEnBaseAJWT(User);

            if (string.IsNullOrWhiteSpace(usuarioId))
            {
                return Unauthorized("No se pudo identificar al usuario autenticado.");
            }

            var resultado = await _servicioDeCategorias.DesactivarCategoria(categoriaId, usuarioId);

            if (resultado == ResultadoDeDesactivarCategoria.NoEncontrada)
            {
                return NotFound("La categoría no existe.");
            }

            if (resultado == ResultadoDeDesactivarCategoria.YaInactiva)
            {
                return Ok("La categoría ya está inactiva.");
            }

            return Ok("La categoría se desactivó correctamente.");
        }

    }
}
