using b2b_e_commerce_models;
using b2b_e_commerce_utilities;
using b2b_e_commerce_repository;
using b2b_e_commerce_utilities.Excepciones;

namespace b2b_e_commerce_bll
{
    public interface IServicioDeCarrito
    {
        Task<RespuestaDeCarrito> ObtenerCarrito(string usuarioId);
        Task<RespuestaDeCarrito> AgregarProductoAlCarrito(string usuarioId, string productoId, int cantidad);
        Task<RespuestaDeCarrito> ReemplazarCantidad(string usuarioId, string productoId, int cantidad);
        Task<RespuestaDeCarrito> QuitarProducto(string usuarioId, string productoId);
        Task VaciarCarrito(string usuarioId);
    }

    public class ServicioDeCarrito : IServicioDeCarrito
    {
        private readonly IRepositorioDeCarritos _repositorioDeCarritos;
        private readonly IRepositorioDeProductos _repositorioDeProductos;
        private readonly IRepositorioDeCategorias _repositorioDeCategorias;
        private readonly IServicioDeAcreditacionesPyme _servicioDeAcreditacionesPyme;
        private readonly IServicioDeValidacionDeUsuarios _servicioDeValidacionDeUsuarios;

        public ServicioDeCarrito(IRepositorioDeCarritos repositorioDeCarritos, IRepositorioDeProductos repositorioDeProductos, IServicioDeValidacionDeUsuarios servicioDeValidacionDeUsuarios, IRepositorioDeCategorias repositorioDeCategorias, IServicioDeAcreditacionesPyme servicioDeAcreditacionesPyme)
        {
            _repositorioDeCarritos = repositorioDeCarritos ?? throw new ArgumentNullException(nameof(repositorioDeCarritos));
            _repositorioDeProductos = repositorioDeProductos ?? throw new ArgumentNullException(nameof(repositorioDeProductos));
            _servicioDeValidacionDeUsuarios = servicioDeValidacionDeUsuarios ?? throw new ArgumentNullException(nameof(servicioDeValidacionDeUsuarios));
            _repositorioDeCategorias = repositorioDeCategorias;
            _servicioDeAcreditacionesPyme = servicioDeAcreditacionesPyme;
        }

        public async Task<RespuestaDeCarrito> ObtenerCarrito(string usuarioId)
        {
            // Validar que el usuario exista y esté activo para acceder a su carrito
            await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);

            var carrito = await _repositorioDeCarritos.ObtenerCarritoPorUsuario(usuarioId);

            return await ConstruirRespuesta(carrito);
        }

        public async Task<RespuestaDeCarrito> AgregarProductoAlCarrito(string usuarioId, string productoId, int cantidad)
        {
            var titular = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);
            var perfil = MapeadorDeUsuarios.ARespuestaDeUsuario(titular);
            await ValidarProductoYCantidad(productoId, cantidad);

            var item = new ItemCarrito { ProductoId = productoId, Cantidad = cantidad, LineaId = Guid.NewGuid().ToString("N") };
            var fechaActual = DateTime.UtcNow;
            var maximoDeItems = Constantes.MAXIMO_PRODUCTOS_DISTINTOS_EN_CARRITO;
            var actualizado = await _repositorioDeCarritos.AgregarItem(perfil, item, maximoDeItems, fechaActual);
            if (actualizado != null)
            {
                return await ConstruirRespuesta(actualizado);
            }

            var existente = await _repositorioDeCarritos.ObtenerCarritoPorUsuario(usuarioId);
            if (existente == null)
            {
                var nuevo = new Carrito
                {
                    Id = usuarioId,
                    Usuario = perfil,
                    Items = [item],
                    FechaCreacion = fechaActual,
                    FechaModificacion = fechaActual
                };

                if (await _repositorioDeCarritos.CrearCarrito(nuevo))
                {
                    return await ConstruirRespuesta(nuevo);
                }

                // Otra solicitud creó el carrito mientras se intentaba la primera inserción.
                actualizado = await _repositorioDeCarritos.AgregarItem(perfil, item, maximoDeItems, fechaActual);
                if (actualizado != null)
                {
                    return await ConstruirRespuesta(actualizado);
                }

                existente = await _repositorioDeCarritos.ObtenerCarritoPorUsuario(usuarioId);
            }

            if (existente?.Items.Any(i => i.ProductoId == productoId) == true)
            {
                throw new ConflictoDeCarritoException("El producto ya está en el carrito.");
            }

            if (existente?.Items.Count >= maximoDeItems)
            {
                throw new ConflictoDeCarritoException($"El carrito admite como máximo {maximoDeItems} productos distintos.");
            }

            throw new ConflictoDeCarritoException("El carrito cambió durante la operación. Inténtalo nuevamente.");
        }

        public async Task<RespuestaDeCarrito> ReemplazarCantidad(string usuarioId, string productoId, int cantidad)
        {
            await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);
            var carrito = await _repositorioDeCarritos.ObtenerCarritoPorUsuario(usuarioId);

            if (carrito?.Items.Any(item => item.ProductoId == productoId) != true)
            {
                throw new ItemDeCarritoNoEncontradoException();
            }

            await ValidarProductoYCantidad(productoId, cantidad);

            if (await _repositorioDeCarritos.ActualizarCantidadDeItem(usuarioId, productoId, cantidad, DateTime.UtcNow) == 0)
            {
                throw new ItemDeCarritoNoEncontradoException();
            }

            return await ConstruirRespuesta(await _repositorioDeCarritos.ObtenerCarritoPorUsuario(usuarioId));
        }

        private async Task ValidarProductoYCantidad(string productoId, int cantidad)
        {
            if (cantidad < 1 || cantidad > Constantes.MAXIMO_CANTIDAD_POR_PRODUCTO)
            {
                throw new CarritoInvalidoException($"La cantidad debe estar entre 1 y {Constantes.MAXIMO_CANTIDAD_POR_PRODUCTO}.");
            }

            var producto = await _repositorioDeProductos.ObtenerProductoPorId(productoId);

            if (producto?.Activo != true || producto.Categoria?.Id == null)
            {
                throw new ProductoNoEncontradoException();
            }

            var categoria = await _repositorioDeCategorias.ObtenerCategoriaPorId(producto.Categoria.Id);
            if (categoria?.Activo != true)
            {
                throw new ProductoNoEncontradoException();
            }

            if (cantidad > producto.Existencias)
            {
                throw new ExistenciasInsuficientesException($"Solo hay {producto.Existencias} unidades disponibles de este producto.");
            }
        }

        public async Task<RespuestaDeCarrito> QuitarProducto(string usuarioId, string productoId)
        {
            // Validar que el usuario exista y esté activo para acceder a su carrito
            await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);

            await _repositorioDeCarritos.QuitarItem(usuarioId, productoId, DateTime.UtcNow);

            var res = await _repositorioDeCarritos.ObtenerCarritoPorUsuario(usuarioId);

            return await ConstruirRespuesta(res);
        }

        public async Task VaciarCarrito(string usuarioId)
        {
            // Validar que el usuario exista y esté activo para acceder a su carrito
            await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);

            await _repositorioDeCarritos.EliminarCarritoDeUsuario(usuarioId);
        }

        private async Task<RespuestaDeCarrito> ConstruirRespuesta(Carrito? carrito)
        {
            var respuesta = new RespuestaDeCarrito { Usuario = carrito?.Usuario };

            if (carrito == null || carrito.Items.Count == 0)
            {
                return respuesta;
            }

            var productos = (await _repositorioDeProductos.ObtenerProductosPorIds(carrito.Items.Select(i => i.ProductoId))).ToDictionary(p => p.Id);
            var categoriasIds = productos.Values.Select(p => p.Categoria?.Id).OfType<string>().Distinct();
            var categorias = await _repositorioDeCategorias.ObtenerCategoriasActivas(categoriasIds);
            var categoriasActivas = categorias.Select(c => c.Id).ToHashSet();
            var esPyme = await _servicioDeAcreditacionesPyme.TieneAcreditacionVigente(carrito.Id);

            foreach (var item in carrito.Items)
            {
                productos.TryGetValue(item.ProductoId, out var producto);

                var precio = producto == null ? 0m : ServicioDeProductos.ObtenerPrecioAplicable(producto, esPyme);

                respuesta.Items.Add(new RespuestaDeItemCarrito
                {
                    ProductoId = item.ProductoId,
                    NombreProducto = producto == null ? "Producto no disponible" : producto.Nombre,
                    PrecioUnitario = precio,
                    Cantidad = item.Cantidad,
                    Subtotal = precio * item.Cantidad,
                    Disponible = producto?.Activo == true && producto.Categoria?.Id is string categoriaId
                        && categoriasActivas.Contains(categoriaId) && producto.Existencias >= item.Cantidad
                });
            }

            respuesta.Total = respuesta.Items.Where(i => i.Disponible).Sum(i => i.Subtotal);

            return respuesta;
        }
    }
}
