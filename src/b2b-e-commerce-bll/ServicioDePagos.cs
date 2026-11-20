using b2b_e_commerce_models;
using b2b_e_commerce_models.Enum;
using b2b_e_commerce_repository;
using b2b_e_commerce_utilities;
using b2b_e_commerce_utilities.Excepciones;
using MongoDB.Bson;
using MongoDB.Driver;

namespace b2b_e_commerce_bll
{
    public interface IServicioDePagos
    {
        Task<Pedido> PagarCarrito(string usuarioId, SolicitudDePago solicitud);
        Task<ResultadoPaginado<Pago>> ObtenerPagosDeUsuario(string usuarioId, int numeroDePagina, int cantidadPorPagina);
        Task<ResultadoPaginado<Pago>> ObtenerListaDePagos(string usuarioId, EstadoPago? estado, int numeroDePagina, int cantidadPorPagina);
        Task<Pago> ObtenerPago(string usuarioId, string pagoId);
    }

    public class ServicioDePagos : IServicioDePagos
    {
        private readonly IRepositorioDeCarritos _repositorioDeCarritos;
        private readonly IRepositorioDeProductos _repositorioDeProductos;
        private readonly IRepositorioDePagos _repositorioDePagos;
        private readonly IRepositorioDePedidos _repositorioDePedidos;
        private readonly IServicioDeValidacionDeUsuarios _servicioDeValidacionDeUsuarios;
        private readonly IMongoClient _mongoClient;

        public ServicioDePagos(IRepositorioDeCarritos repositorioDeCarritos,
            IRepositorioDeProductos repositorioDeProductos,
            IRepositorioDePagos repositorioDePagos,
            IRepositorioDePedidos repositorioDePedidos,
            IServicioDeValidacionDeUsuarios servicioDeValidacionDeUsuarios,
            IMongoClient mongoClient)
        {
            _repositorioDeCarritos = repositorioDeCarritos ?? throw new ArgumentNullException(nameof(repositorioDeCarritos));
            _repositorioDeProductos = repositorioDeProductos ?? throw new ArgumentNullException(nameof(repositorioDeProductos));
            _repositorioDePagos = repositorioDePagos ?? throw new ArgumentNullException(nameof(repositorioDePagos));
            _repositorioDePedidos = repositorioDePedidos ?? throw new ArgumentNullException(nameof(repositorioDePedidos));
            _servicioDeValidacionDeUsuarios = servicioDeValidacionDeUsuarios ?? throw new ArgumentNullException(nameof(servicioDeValidacionDeUsuarios));
            _mongoClient = mongoClient ?? throw new ArgumentNullException(nameof(mongoClient));
        }

        public async Task<Pedido> PagarCarrito(string usuarioId, SolicitudDePago solicitud)
        {
            await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);

            var carrito = await _repositorioDeCarritos.ObtenerCarritoPorUsuario(usuarioId);

            if (carrito == null || carrito.Items.Count == 0)
            {
                throw new CarritoInvalidoException("El carrito está vacío.");
            }

            var productos = (await _repositorioDeProductos.ObtenerProductosPorIds(carrito.Items.Select(i => i.ProductoId)))
                .ToDictionary(p => p.Id);

            var items = new List<ItemPedido>();

            foreach (var item in carrito.Items)
            {
                productos.TryGetValue(item.ProductoId, out var producto);

                if (producto == null || !producto.Activo)
                {
                    throw new ProductoNoEncontradoException(producto == null
                        ? "Un producto del carrito ya no existe. Quítalo para continuar con la compra."
                        : $"{producto.Nombre} ya no está disponible. Quítalo del carrito para continuar con la compra.");
                }

                if (producto.Existencias < item.Cantidad)
                {
                    throw new ExistenciasInsuficientesException($"Solo hay {producto.Existencias} unidades disponibles de {producto.Nombre}.");
                }

                var precio = Math.Round((decimal)producto.PrecioRegular, 2);

                items.Add(new ItemPedido
                {
                    ProductoId = item.ProductoId,
                    NombreProducto = producto.Nombre,
                    PrecioUnitario = precio,
                    Cantidad = item.Cantidad,
                    Subtotal = precio * item.Cantidad
                });
            }

            var subtotal = items.Sum(i => i.Subtotal);
            var descuento = 0m;
            var fechaYHora = DateTime.UtcNow;

            var pago = new Pago
            {
                Id = ObjectId.GenerateNewId().ToString(),
                UsuarioId = usuarioId,
                Proveedor = Constantes.PROVEEDOR_PAGO_SIMULADO,
                ReferenciaExterna = Guid.NewGuid().ToString("N"),
                Monto = subtotal - descuento,
                Items = items,
                Estado = EstadoPago.Aprobado,
                FechaPago = fechaYHora
            };

            if (UtilidadesTarjeta.NormalizarNumero(solicitud.NumeroTarjeta) == Constantes.TARJETA_RECHAZADA_SIMULADA)
            {
                pago.Estado = EstadoPago.Rechazado;
                pago.Motivo = "La tarjeta fue rechazada por el emisor.";
                await _repositorioDePagos.InsertarPago(pago);
                throw new PagoRechazadoException();
            }

            var pedido = new Pedido
            {
                Id = ObjectId.GenerateNewId().ToString(),
                UsuarioId = usuarioId,
                PagoId = pago.Id,
                Items = items,
                Subtotal = subtotal,
                Descuento = descuento,
                Total = pago.Monto,
                Estado = EstadoPedido.Pagado,
                FechaPedido = fechaYHora,
                FechaModificacion = fechaYHora
            };

            try
            {
                using var sesion = await _mongoClient.StartSessionAsync();

                await sesion.WithTransactionAsync(async (s, ct) =>
                {
                    foreach (var item in items)
                    {
                        if (await _repositorioDeProductos.ModificarExistencias(item.ProductoId, -item.Cantidad, s) == 0)
                        {
                            throw new ExistenciasInsuficientesException($"{item.NombreProducto} ya no está disponible o no tiene existencias suficientes.");
                        }
                    }

                    await _repositorioDePagos.InsertarPago(pago, s);
                    await _repositorioDePedidos.InsertarPedido(pedido, s);

                    if (await _repositorioDeCarritos.EliminarCarritoDeUsuario(usuarioId, s, carrito.FechaModificacion) == 0)
                    {
                        throw new CarritoInvalidoException("El carrito cambió mientras se procesaba el pago. Revísalo e inténtalo nuevamente.");
                    }

                    return true;
                });
            }
            catch (Exception ex)
            {
                if (await _repositorioDePedidos.ObtenerPedidoPorId(pedido.Id) != null)
                {
                    return pedido;
                }

                pago.Estado = EstadoPago.Reembolsado;
                pago.Motivo = ex is ExistenciasInsuficientesException or CarritoInvalidoException
                    ? ex.Message
                    : "No se pudo registrar el pedido.";

                try
                {
                    await _repositorioDePagos.InsertarPago(pago);
                }
                catch (Exception)
                {
                    // No ocultar la excepción original.
                }

                throw;
            }

            return pedido;
        }

        public async Task<ResultadoPaginado<Pago>> ObtenerPagosDeUsuario(string usuarioId, int numeroDePagina, int cantidadPorPagina)
        {
            await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);

            return await _repositorioDePagos.ObtenerListaDePagos(usuarioId, null, numeroDePagina, cantidadPorPagina);
        }

        public async Task<ResultadoPaginado<Pago>> ObtenerListaDePagos(string usuarioId, EstadoPago? estado, int numeroDePagina, int cantidadPorPagina)
        {
            await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);

            return await _repositorioDePagos.ObtenerListaDePagos(null, estado, numeroDePagina, cantidadPorPagina);
        }

        public async Task<Pago> ObtenerPago(string usuarioId, string pagoId)
        {
            var usuario = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);
            var pago = await _repositorioDePagos.ObtenerPagoPorId(pagoId);

            if (pago == null || (usuario.Rol == Constantes.COMPRADOR && pago.UsuarioId != usuario.Id))
            {
                throw new PagoNoEncontradoException();
            }

            return pago;
        }
    }
}
