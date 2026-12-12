using b2b_e_commerce_models;
using b2b_e_commerce_repository;
using b2b_e_commerce_utilities;
using b2b_e_commerce_utilities.Excepciones;
using MongoDB.Bson;
using MongoDB.Driver;

namespace b2b_e_commerce_bll
{
    public interface IServicioDeProductos
    {
        Task<RespuestaDeProducto> ObtenerProductoPorId(string id, string? usuarioId);
        Task<ResultadoPaginado<RespuestaDeProducto>> ObtenerListaDeProductos(string? usuarioId, bool gestion, bool? activo, string? categoriaId, string? busqueda, int numeroDePagina, int cantidadPorPagina);
        Task<string> CrearProducto(SolicitudDeCreacionDeProducto solicitud, string usuarioId);
        Task ModificarProducto(string id, SolicitudDeProducto solicitud, string usuarioId);
        Task DesactivarProducto(string id, string usuarioId);
        Task<int> AjustarExistencias(string id, int cantidad, string usuarioId);
        Task<Colaborador> ValidarGestor(string usuarioId);
    }

    public class ServicioDeProductos : IServicioDeProductos
    {
        private readonly IRepositorioDeProductos _repositorioDeProductos;
        private readonly IRepositorioDeCategorias _repositorioDeCategorias;
        private readonly IServicioDeValidacionDeUsuarios _servicioDeValidacionDeUsuarios;
        private readonly IServicioDeAcreditacionesPyme _servicioDeAcreditacionesPyme;
        private readonly IMongoClient _mongoClient;

        public ServicioDeProductos(IRepositorioDeProductos repositorioDeProductos, IRepositorioDeCategorias repositorioDeCategorias, IServicioDeValidacionDeUsuarios servicioDeValidacionDeUsuarios, IServicioDeAcreditacionesPyme servicioDeAcreditacionesPyme, IMongoClient mongoClient)
        {
            _repositorioDeProductos = repositorioDeProductos;
            _repositorioDeCategorias = repositorioDeCategorias;
            _servicioDeValidacionDeUsuarios = servicioDeValidacionDeUsuarios;
            _servicioDeAcreditacionesPyme = servicioDeAcreditacionesPyme;
            _mongoClient = mongoClient;
        }

        public async Task<RespuestaDeProducto> ObtenerProductoPorId(string id, string? usuarioId)
        {
            var producto = await _repositorioDeProductos.ObtenerProductoPorId(id);
            if (producto?.Activo != true || producto.Categoria?.Id == null)
            {
                throw new ProductoNoEncontradoException();
            }

            var categoria = await _repositorioDeCategorias.ObtenerCategoriaPorId(producto.Categoria.Id);
            if (categoria?.Activo != true)
            {
                throw new ProductoNoEncontradoException();
            }

            var esPyme = await _servicioDeAcreditacionesPyme.TieneAcreditacionVigente(usuarioId);
            return ConstruirRespuesta(producto, categoria, esPyme);
        }

        public async Task<ResultadoPaginado<RespuestaDeProducto>> ObtenerListaDeProductos(string? usuarioId, bool gestion, bool? activo, string? categoriaId, string? busqueda, int numeroDePagina, int cantidadPorPagina)
        {
            if (gestion)
            {
                await ValidarGestor(usuarioId ?? throw new CredencialesInvalidasException());
            }
            else if (activo == false)
            {
                throw new CatalogoInvalidoException("Solicite la vista de gestión para consultar productos inactivos.");
            }

            var esPyme = !gestion && await _servicioDeAcreditacionesPyme.TieneAcreditacionVigente(usuarioId);
            var categoriasActivas = await _repositorioDeCategorias.ObtenerCategoriasActivas(categoriaId == null ? null : [categoriaId]);
            var categorias = categoriasActivas.ToDictionary(c => c.Id);
            IEnumerable<string>? categoriasFiltradas = gestion ? (categoriaId == null ? null : [categoriaId]) : categorias.Keys;
            var pagina = await _repositorioDeProductos.ObtenerListaDeProductos(categoriasFiltradas, gestion ? activo : true, busqueda, numeroDePagina, cantidadPorPagina);
            var productos = pagina.Items.Select(producto =>
            {
                var categoriaActiva = producto.Categoria?.Id is string id ? categorias.GetValueOrDefault(id) : null;
                var respuesta = ConstruirRespuesta(producto, categoriaActiva ?? producto.Categoria, esPyme);
                respuesta.Disponible = producto.Activo && categoriaActiva != null && producto.Existencias > 0;
                if (gestion)
                {
                    respuesta.Activo = producto.Activo;
                    respuesta.Existencias = producto.Existencias;
                    respuesta.PrecioRegular = producto.PrecioRegular;
                    respuesta.PrecioPyme = producto.PrecioPyme;
                }

                return respuesta;
            }).ToList();
            return new ResultadoPaginado<RespuestaDeProducto>(productos, pagina.CantidadTotalDeItems, numeroDePagina, cantidadPorPagina);
        }

        public async Task<string> CrearProducto(SolicitudDeCreacionDeProducto solicitud, string usuarioId)
        {
            ValidarSolicitud(solicitud.Nombre, solicitud.Descripcion, solicitud.CategoriaId, solicitud.PrecioRegular, solicitud.PrecioPyme);
            if (solicitud.Existencias < 0)
            {
                throw new CatalogoInvalidoException("Las existencias deben ser mayores o iguales a cero.");
            }

            var colaborador = await ValidarGestor(usuarioId);
            var fecha = DateTime.UtcNow;
            var id = ObjectId.GenerateNewId().ToString();
            using var sesion = await _mongoClient.StartSessionAsync();
            return await sesion.WithTransactionAsync(async (transaccion, _) =>
            {
                var categoria = await ObtenerCategoriaParaAsignacion(transaccion, solicitud.CategoriaId);
                var producto = new Producto
                {
                    Id = id,
                    Nombre = solicitud.Nombre.Trim(),
                    Descripcion = solicitud.Descripcion?.Trim() ?? string.Empty,
                    PrecioRegular = solicitud.PrecioRegular,
                    PrecioPyme = solicitud.PrecioPyme,
                    Categoria = categoria,
                    Existencias = solicitud.Existencias,
                    Activo = true,
                    CreadoPor = colaborador,
                    ModificadoPor = colaborador,
                    FechaCreacion = fecha,
                    FechaModificacion = fecha
                };
                await _repositorioDeProductos.InsertarProducto(producto, transaccion);
                return id;
            });
        }

        public async Task ModificarProducto(string id, SolicitudDeProducto solicitud, string usuarioId)
        {
            ValidarSolicitud(solicitud.Nombre, solicitud.Descripcion, solicitud.CategoriaId, solicitud.PrecioRegular, solicitud.PrecioPyme);
            if (solicitud.Existencias < 0)
            {
                throw new CatalogoInvalidoException("Las existencias deben ser mayores o iguales a cero.");
            }

            var modificador = await ValidarGestor(usuarioId);
            using var sesion = await _mongoClient.StartSessionAsync();
            await sesion.WithTransactionAsync(async (transaccion, _) =>
            {
                var producto = await _repositorioDeProductos.ObtenerProductoPorId(id, transaccion);
                if (producto?.Activo != true)
                {
                    throw new ProductoNoEncontradoException();
                }

                if (solicitud.Existencias < producto.Existencias && modificador.Rol != Constantes.ADMINISTRADOR)
                {
                    throw new AccesoDenegadoException();
                }

                producto.ModificadoPor = modificador;
                producto.Categoria = await ObtenerCategoriaParaAsignacion(transaccion, solicitud.CategoriaId);
                producto.Nombre = solicitud.Nombre.Trim();
                producto.Descripcion = solicitud.Descripcion?.Trim() ?? string.Empty;
                producto.PrecioRegular = solicitud.PrecioRegular;
                producto.PrecioPyme = solicitud.PrecioPyme;
                if (!await _repositorioDeProductos.ModificarProducto(producto, transaccion, solicitud.Existencias))
                {
                    throw new ProductoNoEncontradoException();
                }

                return true;
            });
        }

        public async Task DesactivarProducto(string id, string usuarioId)
        {
            var modificador = await ValidarGestor(usuarioId);
            _ = await _repositorioDeProductos.ObtenerProductoPorId(id) ?? throw new ProductoNoEncontradoException();
            await _repositorioDeProductos.DesactivarProducto(id, modificador);
        }

        public async Task<int> AjustarExistencias(string id, int cantidad, string usuarioId)
        {
            if (cantidad == 0 || cantidad == int.MinValue)
            {
                throw new CatalogoInvalidoException("Especifique una cantidad de ajuste válida y distinta de cero.");
            }

            var modificador = await ValidarGestor(usuarioId);
            if (cantidad < 0 && modificador.Rol != Constantes.ADMINISTRADOR)
            {
                throw new AccesoDenegadoException();
            }

            var producto = await _repositorioDeProductos.ObtenerProductoPorId(id);
            if (producto?.Activo != true)
            {
                throw new ProductoNoEncontradoException();
            }

            var actualizado = await _repositorioDeProductos.AjustarExistencias(id, cantidad, modificador);
            return actualizado?.Existencias ?? throw new ConflictoDeCatalogoException("El ajuste supera el rango de existencias o el producto dejó de estar activo.");
        }

        public async Task<Colaborador> ValidarGestor(string usuarioId)
        {
            var usuario = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);
            if (usuario.Rol != Constantes.ADMINISTRADOR && usuario.Rol != Constantes.VENDEDOR)
            {
                throw new AccesoDenegadoException();
            }

            return new Colaborador { Id = usuario.Id, Nombre = usuario.Nombre, Rol = usuario.Rol };
        }

        private async Task<Categoria> ObtenerCategoriaParaAsignacion(IClientSessionHandle sesion, string id)
        {
            var categoria = await _repositorioDeCategorias.ConfirmarCategoriaActiva(sesion, id);
            return categoria ?? throw new ConflictoDeCatalogoException("La categoría no existe o está inactiva.");
        }

        private static void ValidarSolicitud(string nombre, string? descripcion, string categoriaId, decimal precioRegular, decimal precioPyme)
        {
            if (nombre?.Length > 200 || descripcion?.Length > 2000)
            {
                throw new CatalogoInvalidoException("El nombre admite hasta 200 caracteres y la descripción hasta 2000.");
            }

            if (!ObjectId.TryParse(categoriaId, out _) || string.IsNullOrWhiteSpace(nombre)
                || precioRegular <= 0 || precioPyme <= 0
                || decimal.Round(precioRegular, 2) != precioRegular || decimal.Round(precioPyme, 2) != precioPyme)
            {
                throw new CatalogoInvalidoException("Indique un nombre, una categoría válida y precios positivos con hasta dos decimales.");
            }

            if (precioPyme >= precioRegular)
            {
                throw new CatalogoInvalidoException("El precio PYME debe ser menor que el precio regular.");
            }
        }

        private static RespuestaDeProducto ConstruirRespuesta(Producto producto, Categoria? categoria, bool esPyme)
        {
            return new RespuestaDeProducto
            {
                Id = producto.Id,
                Nombre = producto.Nombre,
                Descripcion = producto.Descripcion,
                Categoria = categoria == null ? null : MapeadorDeCategorias.ARespuestaDeCategoria(categoria),
                PrecioAplicable = ObtenerPrecioAplicable(producto, esPyme),
                Disponible = producto.Existencias > 0,
                Imagenes = ConstruirImagenes(producto)
            };
        }

        internal static decimal ObtenerPrecioAplicable(Producto producto, bool esPyme)
        {
            var usarPrecioPyme = esPyme && producto.PrecioPyme > 0 && producto.PrecioPyme < producto.PrecioRegular;
            return decimal.Round(usarPrecioPyme ? producto.PrecioPyme : producto.PrecioRegular, 2);
        }

        private static List<RespuestaDeImagenDeProducto> ConstruirImagenes(Producto producto)
        {
            var imagenes = producto.Imagenes.Select(i => new RespuestaDeImagenDeProducto
            {
                Id = i.Id,
                Url = $"/v1/productos/{producto.Id}/imagenes/{i.Id}"
            }).ToList();
            if (imagenes.Count == 0 && !string.IsNullOrWhiteSpace(producto.ImagenUrl))
            {
                imagenes.Add(new RespuestaDeImagenDeProducto { Url = producto.ImagenUrl });
            }

            return imagenes;
        }
    }
}
