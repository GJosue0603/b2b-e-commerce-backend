using b2b_e_commerce_bll;
using b2b_e_commerce_models;
using b2b_e_commerce_utilities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;

namespace b2b_e_commerce_api.Controladores
{
    [ApiController]
    [Route("v1/productos")]
    public class ControladorDeProductos : Controller
    {
        private readonly IServicioDeProductos _servicioDeProductos;

        public ControladorDeProductos(IServicioDeProductos servicioDeProductos)
        {
            _servicioDeProductos = servicioDeProductos;
        }

        [HttpGet("{productoId}")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [ProducesResponseType(typeof(RespuestaDeProducto), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerProducto(string productoId)
        {
            var id = UtilidadesIdentificadores.NormalizarObjectId(productoId);
            if (id == null)
            {
                return BadRequest("El identificador debe ser un ObjectId válido.");
            }

            var producto = await _servicioDeProductos.ObtenerProductoPorId(id, UtilidadesUsuario.ObtenerIdUsuarioOpcional(User));
            return Ok(producto);
        }

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [ProducesResponseType(typeof(ResultadoPaginado<RespuestaDeProducto>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerListaDeProductos(bool? activo = null, int numeroDePagina = 1, int cantidadPorPagina = 25, string? categoriaId = null, string? busqueda = null, bool gestion = false)
        {
            if (!UtilidadesPaginacion.EsValida(numeroDePagina, cantidadPorPagina) || busqueda?.Length > Constantes.MAXIMO_CARACTERES_BUSQUEDA_DE_PRODUCTOS)
            {
                return BadRequest("La paginación o el término de búsqueda supera los límites permitidos.");
            }

            var categoria = UtilidadesIdentificadores.NormalizarObjectId(categoriaId);
            if (categoriaId != null && categoria == null)
            {
                return BadRequest("El identificador de la categoría debe ser un ObjectId válido.");
            }

            var productos = await _servicioDeProductos.ObtenerListaDeProductos(UtilidadesUsuario.ObtenerIdUsuarioOpcional(User), gestion, activo, categoria, busqueda, numeroDePagina, cantidadPorPagina);
            return Ok(productos);
        }

        [HttpPost]
        [Authorize(Roles = Constantes.ROLES_DE_GESTION_DE_PRODUCTOS)]
        [ProducesResponseType(typeof(RespuestaDeCreacionDeProducto), (int)HttpStatusCode.Created)]
        public async Task<IActionResult> CrearProducto(SolicitudDeCreacionDeProducto solicitud)
        {
            var id = await _servicioDeProductos.CrearProducto(solicitud, UtilidadesUsuario.ObtenerIdUsuarioAutenticado(User));
            var respuesta = new RespuestaDeCreacionDeProducto { Id = id };
            var ubicacion = Url.Action(nameof(ObtenerProducto), new { productoId = id });
            return Created(ubicacion, respuesta);
        }

        [HttpPut("{productoId}")]
        [Authorize(Roles = Constantes.ROLES_DE_GESTION_DE_PRODUCTOS)]
        [ProducesResponseType(typeof(string), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ModificarProducto(string productoId, SolicitudDeProducto solicitud)
        {
            var id = UtilidadesIdentificadores.NormalizarObjectId(productoId);
            if (id == null)
            {
                return BadRequest("El identificador debe ser un ObjectId válido.");
            }

            await _servicioDeProductos.ModificarProducto(id, solicitud, UtilidadesUsuario.ObtenerIdUsuarioAutenticado(User));
            return Ok("El producto se modificó correctamente.");
        }

        [HttpDelete("{productoId}")]
        [Authorize(Roles = Constantes.ROLES_DE_GESTION_DE_PRODUCTOS)]
        [ProducesResponseType(typeof(string), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> DesactivarProducto(string productoId)
        {
            var id = UtilidadesIdentificadores.NormalizarObjectId(productoId);
            if (id == null)
            {
                return BadRequest("El identificador debe ser un ObjectId válido.");
            }

            await _servicioDeProductos.DesactivarProducto(id, UtilidadesUsuario.ObtenerIdUsuarioAutenticado(User));
            return Ok("El producto está desactivado.");
        }

        [HttpPost("{productoId}/inventario/ajustes")]
        [Authorize(Roles = Constantes.ROLES_DE_GESTION_DE_PRODUCTOS)]
        [ProducesResponseType(typeof(RespuestaDeAjusteDeExistencias), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> AjustarExistencias(string productoId, SolicitudDeAjusteDeExistencias solicitud)
        {
            var id = UtilidadesIdentificadores.NormalizarObjectId(productoId);
            if (id == null)
            {
                return BadRequest("El identificador debe ser un ObjectId válido.");
            }

            var existencias = await _servicioDeProductos.AjustarExistencias(id, solicitud.Cantidad, UtilidadesUsuario.ObtenerIdUsuarioAutenticado(User));
            var respuesta = new RespuestaDeAjusteDeExistencias
            {
                Mensaje = "Se ajustaron las existencias del producto.",
                Existencias = existencias
            };
            return Ok(respuesta);
        }

        [HttpPost("{productoId}/imagenes")]
        [Authorize(Roles = Constantes.ROLES_DE_GESTION_DE_PRODUCTOS)]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(Constantes.MAXIMO_BYTES_CARGA_DE_IMAGENES_DE_PRODUCTO)]
        [RequestFormLimits(MultipartBodyLengthLimit = Constantes.MAXIMO_BYTES_CARGA_DE_IMAGENES_DE_PRODUCTO)]
        [ProducesResponseType(typeof(IReadOnlyList<RespuestaDeImagenDeProducto>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> AgregarImagenes(string productoId, List<IFormFile> imagenes, [FromServices] IServicioDeImagenesDeProductos servicioDeImagenesDeProductos)
        {
            if (imagenes.Count == 0 || imagenes.Count > Constantes.MAXIMO_IMAGENES_POR_PRODUCTO)
            {
                return BadRequest($"Envíe entre una y {Constantes.MAXIMO_IMAGENES_POR_PRODUCTO} imágenes.");
            }

            var archivos = imagenes.Select(imagen => (Func<Stream>)imagen.OpenReadStream).ToList();
            var id = UtilidadesIdentificadores.NormalizarObjectId(productoId);
            if (id == null)
            {
                return BadRequest("El identificador debe ser un ObjectId válido.");
            }

            var resultado = await servicioDeImagenesDeProductos.AgregarImagenes(id, archivos, UtilidadesUsuario.ObtenerIdUsuarioAutenticado(User));
            return Ok(resultado);
        }

        [HttpGet("{productoId}/imagenes/{imagenId}")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [ProducesResponseType(typeof(FileStreamResult), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> ObtenerImagen(string productoId, string imagenId, [FromServices] IServicioDeImagenesDeProductos servicioDeImagenesDeProductos)
        {
            var id = UtilidadesIdentificadores.NormalizarObjectId(productoId);
            var idDeImagen = UtilidadesIdentificadores.NormalizarObjectId(imagenId);
            if (id == null || idDeImagen == null)
            {
                return BadRequest("El identificador debe ser un ObjectId válido.");
            }

            var (contenido, tipoDeContenido) = await servicioDeImagenesDeProductos.ObtenerImagen(id, idDeImagen);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(contenido, tipoDeContenido);
        }

        [HttpDelete("{productoId}/imagenes/{imagenId}")]
        [Authorize(Roles = Constantes.ROLES_DE_GESTION_DE_PRODUCTOS)]
        [ProducesResponseType(typeof(string), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> RetirarImagen(string productoId, string imagenId, [FromServices] IServicioDeImagenesDeProductos servicioDeImagenesDeProductos)
        {
            var id = UtilidadesIdentificadores.NormalizarObjectId(productoId);
            var idDeImagen = UtilidadesIdentificadores.NormalizarObjectId(imagenId);
            if (id == null || idDeImagen == null)
            {
                return BadRequest("El identificador debe ser un ObjectId válido.");
            }

            await servicioDeImagenesDeProductos.RetirarImagen(id, idDeImagen, UtilidadesUsuario.ObtenerIdUsuarioAutenticado(User));
            return Ok("La imagen se retiró del producto.");
        }
    }
}
