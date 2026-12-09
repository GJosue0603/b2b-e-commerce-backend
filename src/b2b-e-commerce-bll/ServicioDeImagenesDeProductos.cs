using Amazon.S3;
using Amazon.S3.Model;
using b2b_e_commerce_models;
using b2b_e_commerce_repository;
using b2b_e_commerce_utilities.Excepciones;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;

namespace b2b_e_commerce_bll
{
    public interface IServicioDeImagenesDeProductos
    {
        Task<IReadOnlyList<RespuestaDeImagenDeProducto>> AgregarImagenes(string id, IReadOnlyList<Func<Stream>> archivos, string usuarioId);
        Task<(Stream Contenido, string TipoDeContenido)> ObtenerImagen(string id, string imagenId);
        Task RetirarImagen(string id, string imagenId, string usuarioId);
    }

    public class ServicioDeImagenesDeProductos : IServicioDeImagenesDeProductos
    {
        private readonly IAmazonS3 _s3;
        private readonly IRepositorioDeProductos _repositorioDeProductos;
        private readonly IRepositorioDeCategorias _repositorioDeCategorias;
        private readonly IServicioDeProductos _servicioDeProductos;
        private readonly IConfiguration _configuracion;
        private readonly ILogger<ServicioDeImagenesDeProductos> _logger;

        public ServicioDeImagenesDeProductos(IAmazonS3 s3, IRepositorioDeProductos repositorioDeProductos, IRepositorioDeCategorias repositorioDeCategorias, IServicioDeProductos servicioDeProductos, IConfiguration configuracion, ILogger<ServicioDeImagenesDeProductos> logger)
        {
            _s3 = s3;
            _repositorioDeProductos = repositorioDeProductos;
            _repositorioDeCategorias = repositorioDeCategorias;
            _servicioDeProductos = servicioDeProductos;
            _configuracion = configuracion;
            _logger = logger;
        }

        public async Task<IReadOnlyList<RespuestaDeImagenDeProducto>> AgregarImagenes(string id, IReadOnlyList<Func<Stream>> archivos, string usuarioId)
        {
            var gestor = await _servicioDeProductos.ValidarGestor(usuarioId);
            var producto = await ObtenerProductoActivo(id);
            if (archivos.Count == 0 || archivos.Count > Constantes.MAXIMO_IMAGENES_POR_PRODUCTO)
            {
                throw new CatalogoInvalidoException($"Envíe entre una y {Constantes.MAXIMO_IMAGENES_POR_PRODUCTO} imágenes.");
            }

            if (producto.Imagenes.Count + archivos.Count > Constantes.MAXIMO_IMAGENES_POR_PRODUCTO)
            {
                throw new ConflictoDeCatalogoException("El producto alcanzaría más imágenes de las permitidas.");
            }

            var imagenes = new List<ImagenDeProducto>();
            foreach (var abrirArchivo in archivos)
            {
                await using var archivo = abrirArchivo();
                var tipo = await IdentificarImagen(archivo);
                var imagenId = ObjectId.GenerateNewId().ToString();
                imagenes.Add(new ImagenDeProducto { Id = imagenId, Clave = $"productos/{id}/{imagenId}", TipoDeContenido = tipo });
            }

            var bucket = ObtenerBucketDeImagenes();
            var intentadas = new List<ImagenDeProducto>();
            try
            {
                for (var indice = 0; indice < imagenes.Count; indice++)
                {
                    var imagen = imagenes[indice];
                    intentadas.Add(imagen);
                    await using var archivo = archivos[indice]();
                    await _s3.PutObjectAsync(new PutObjectRequest
                    {
                        BucketName = bucket,
                        Key = imagen.Clave,
                        ContentType = imagen.TipoDeContenido,
                        InputStream = archivo,
                        AutoCloseStream = false
                    });
                }
            }
            catch
            {
                await LimpiarImagenes(bucket, intentadas);
                throw;
            }

            bool agregadas;
            try
            {
                agregadas = await _repositorioDeProductos.AgregarImagenes(id, imagenes, gestor);
            }
            catch
            {
                _logger.LogWarning("Verificar publicación de imágenes del producto {ProductoId} antes de limpiar objetos {Claves}.", id, string.Join(", ", imagenes.Select(i => i.Clave)));
                throw;
            }

            if (!agregadas)
            {
                await LimpiarImagenes(bucket, imagenes);
                throw new ConflictoDeCatalogoException("El producto cambió o superó el límite de imágenes.");
            }

            return imagenes.Select(i => new RespuestaDeImagenDeProducto { Id = i.Id, Url = $"/v1/productos/{id}/imagenes/{i.Id}" }).ToList();
        }

        public async Task<(Stream Contenido, string TipoDeContenido)> ObtenerImagen(string id, string imagenId)
        {
            var producto = await ObtenerProductoActivo(id);
            var categoria = producto.Categoria?.Id == null ? null : await _repositorioDeCategorias.ObtenerCategoriaPorId(producto.Categoria.Id);
            if (categoria?.Activo != true)
            {
                throw new ProductoNoEncontradoException();
            }

            var imagen = producto.Imagenes.Find(i => i.Id == imagenId);
            if (imagen == null)
            {
                throw new ImagenDeProductoNoEncontradaException();
            }

            var bucket = ObtenerBucketDeImagenes();
            try
            {
                var respuesta = await _s3.GetObjectAsync(bucket, imagen.Clave);
                return (respuesta.ResponseStream, imagen.TipoDeContenido);
            }
            catch (AmazonS3Exception excepcion) when (excepcion.ErrorCode is "NoSuchKey" or "NotFound")
            {
                throw new ImagenDeProductoNoEncontradaException();
            }
        }

        public async Task RetirarImagen(string id, string imagenId, string usuarioId)
        {
            var gestor = await _servicioDeProductos.ValidarGestor(usuarioId);
            var producto = await ObtenerProductoActivo(id);
            var imagen = producto.Imagenes.Find(i => i.Id == imagenId);
            if (imagen == null)
            {
                return;
            }

            var bucket = ObtenerBucketDeImagenes();
            bool retirada;
            try
            {
                retirada = await _repositorioDeProductos.RetirarImagen(id, imagenId, gestor);
            }
            catch
            {
                _logger.LogWarning("Verificar retiro de la imagen {Clave} antes de limpiar el objeto S3.", imagen.Clave);
                throw;
            }

            if (retirada)
            {
                await LimpiarImagenes(bucket, [imagen]);
            }
        }

        private async Task<Producto> ObtenerProductoActivo(string id)
        {
            var producto = await _repositorioDeProductos.ObtenerProductoPorId(id);
            return producto?.Activo == true ? producto : throw new ProductoNoEncontradoException();
        }

        private string ObtenerBucketDeImagenes()
        {
            var bucket = _configuracion["AWS:S3:BucketImagenesProductos"];
            if (string.IsNullOrWhiteSpace(bucket) || string.Equals(bucket, _configuracion["AWS:S3:BucketDocumentosPyme"], StringComparison.Ordinal))
            {
                throw new InvalidOperationException("El bucket de imágenes debe estar configurado y ser independiente del bucket de documentos PYME.");
            }

            return bucket;
        }

        private async Task LimpiarImagenes(string bucket, IEnumerable<ImagenDeProducto> imagenes)
        {
            foreach (var imagen in imagenes)
            {
                try
                {
                    await _s3.DeleteObjectAsync(bucket, imagen.Clave);
                }
                catch (Exception excepcion)
                {
                    _logger.LogWarning("No se pudo limpiar la imagen {Clave}. Tipo de error: {TipoExcepcion}.", imagen.Clave, excepcion.GetType().Name);
                }
            }
        }

        private static async Task<string> IdentificarImagen(Stream archivo)
        {
            if (!archivo.CanSeek || archivo.Length < 12 || archivo.Length > Constantes.MAXIMO_BYTES_POR_IMAGEN_DE_PRODUCTO)
            {
                throw new CatalogoInvalidoException($"Cada imagen debe tener un tamaño válido de hasta {Constantes.MAXIMO_BYTES_POR_IMAGEN_DE_PRODUCTO / (1024 * 1024)} MiB.");
            }

            var cabecera = new byte[12];
            await archivo.ReadExactlyAsync(cabecera);
            archivo.Position = 0;
            if (cabecera.AsSpan(0, 3).SequenceEqual(new byte[] { 0xff, 0xd8, 0xff }))
            {
                return "image/jpeg";
            }

            if (cabecera.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            {
                return "image/png";
            }

            if (cabecera.AsSpan(0, 4).SequenceEqual("RIFF"u8) && cabecera.AsSpan(8, 4).SequenceEqual("WEBP"u8))
            {
                return "image/webp";
            }

            throw new CatalogoInvalidoException("Solo se admiten imágenes JPEG, PNG o WebP.");
        }
    }
}
