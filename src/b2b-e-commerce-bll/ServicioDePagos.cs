using System.Text.Json;
using b2b_e_commerce_bll.Proxies;
using b2b_e_commerce_models;
using b2b_e_commerce_utilities;
using b2b_e_commerce_models.Enum;
using b2b_e_commerce_repository;
using b2b_e_commerce_utilities.Excepciones;
using MongoDB.Bson;
using MongoDB.Driver;

namespace b2b_e_commerce_bll
{
    public interface IServicioDePagos
    {
        Task<RespuestaDeCreacionDePago> CrearPago(string usuarioId, Guid claveIdempotencia);
        Task<RespuestaDeCapturaDePago?> CapturarPago(string usuarioId, string pagoId);
    }

    public class ServicioDePagos : IServicioDePagos
    {
        // El margen evita reenviar una creación cuando PayPal ya pudo olvidar su clave.
        private static readonly TimeSpan _ventanaDeReintento = TimeSpan.FromHours(5);
        private static readonly TimeSpan _duracionDeReserva = TimeSpan.FromMinutes(15);
        private readonly IMongoClient _clienteMongo;
        private readonly IRepositorioDePagos _repositorioDePagos;
        private readonly IRepositorioDePedidos _repositorioDePedidos;
        private readonly IRepositorioDeCarritos _repositorioDeCarritos;
        private readonly IRepositorioDeProductos _repositorioDeProductos;
        private readonly IRepositorioDeCategorias _repositorioDeCategorias;
        private readonly IServicioDeValidacionDeUsuarios _servicioDeValidacionDeUsuarios;
        private readonly IServicioDeAcreditacionesPyme _servicioDeAcreditacionesPyme;
        private readonly IClienteDeTipoDeCambio _clienteDeTipoDeCambio;
        private readonly IClienteDePayPal _clienteDePayPal;

        public ServicioDePagos(IMongoClient clienteMongo, IRepositorioDePagos repositorioDePagos, IRepositorioDePedidos repositorioDePedidos, IRepositorioDeCarritos repositorioDeCarritos, IRepositorioDeProductos repositorioDeProductos, IRepositorioDeCategorias repositorioDeCategorias, IServicioDeValidacionDeUsuarios servicioDeValidacionDeUsuarios, IServicioDeAcreditacionesPyme servicioDeAcreditacionesPyme, IClienteDeTipoDeCambio clienteDeTipoDeCambio, IClienteDePayPal clienteDePayPal)
        {
            _clienteMongo = clienteMongo;
            _repositorioDePagos = repositorioDePagos;
            _repositorioDePedidos = repositorioDePedidos;
            _repositorioDeCarritos = repositorioDeCarritos;
            _repositorioDeProductos = repositorioDeProductos;
            _repositorioDeCategorias = repositorioDeCategorias;
            _servicioDeValidacionDeUsuarios = servicioDeValidacionDeUsuarios;
            _servicioDeAcreditacionesPyme = servicioDeAcreditacionesPyme;
            _clienteDeTipoDeCambio = clienteDeTipoDeCambio;
            _clienteDePayPal = clienteDePayPal;
        }

        public async Task<RespuestaDeCreacionDePago> CrearPago(string usuarioId, Guid claveIdempotencia)
        {
            var usuario = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);
            if (usuario.Rol is not (Constantes.COMPRADOR or Constantes.VENDEDOR or Constantes.ADMINISTRADOR))
            {
                throw new AccesoDenegadoException();
            }

            var pago = await _repositorioDePagos.ObtenerPagoPorClaveIdempotencia(usuario.Id, claveIdempotencia);
            if (pago == null)
            {
                pago = await PrepararPago(usuario, claveIdempotencia);
                try
                {
                    await _repositorioDePagos.InsertarPago(pago);
                }
                catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
                {
                    var existente = await _repositorioDePagos.ObtenerPagoPorClaveIdempotencia(usuario.Id, claveIdempotencia);
                    pago = existente ?? throw new InvalidOperationException("No se pudo recuperar el pago concurrente.");
                }
            }

            if (pago.OrdenPayPalId == null)
            {
                pago = await CrearOrdenPayPal(pago);
            }

            return new RespuestaDeCreacionDePago
            {
                Usuario = pago.Usuario,
                PagoId = pago.Id,
                Estado = pago.Estado,
                MontoCrc = pago.MontoCrc,
                MontoUsd = pago.MontoUsd,
                ColonesPorDolar = pago.ColonesPorDolar,
                FechaTipoDeCambio = pago.FechaTipoDeCambio,
                FuenteTipoDeCambio = pago.FuenteTipoDeCambio,
                UrlAprobacionPayPal = pago.UrlAprobacionPayPal ?? throw new InvalidOperationException("El pago no tiene un enlace de aprobación.")
            };
        }

        public async Task<RespuestaDeCapturaDePago?> CapturarPago(string usuarioId, string pagoId)
        {
            if (!ObjectId.TryParse(pagoId, out var identificador))
            {
                throw new CarritoInvalidoException("El identificador del pago no es válido.");
            }

            var usuario = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);
            if (usuario.Rol is not (Constantes.COMPRADOR or Constantes.VENDEDOR or Constantes.ADMINISTRADOR))
            {
                throw new AccesoDenegadoException();
            }

            var pago = await _repositorioDePagos.ObtenerPagoPorId(usuario.Id, identificador.ToString());
            if (pago == null)
            {
                return null;
            }

            if (pago.Estado == EstadoPago.Capturado)
            {
                return ConstruirRespuestaDeCaptura(pago);
            }

            if (pago.Estado == EstadoPago.Rechazado || pago.OrdenPayPalId == null)
            {
                throw new ConflictoDeCarritoException("El pago no tiene una orden disponible para captura.");
            }

            const string mensaje = "PayPal Sandbox no pudo confirmar la captura. Reintenta con el mismo pago.";
            try
            {
                var orden = await _clienteDePayPal.ObtenerOrden(pago.OrdenPayPalId);
                var unidad = ValidarOrdenParaCaptura(pago, orden, mensaje);
                if (orden.Estado == "APPROVED" && unidad.Pagos?.Capturas is not { Count: > 0 })
                {
                    if (unidad.Importe?.Moneda != "USD" || unidad.Importe.Valor != pago.MontoUsd)
                    {
                        throw new ServicioDePagosNoDisponibleException(mensaje);
                    }

                    if (!pago.FechaVencimientoReserva.HasValue)
                    {
                        pago = await ReservarInventario(pago);
                    }

                    if (pago.Estado == EstadoPago.Capturado)
                    {
                        return ConstruirRespuestaDeCaptura(pago);
                    }

                    if (pago.Estado != EstadoPago.Pendiente || pago.FechaVencimientoReserva <= DateTime.UtcNow)
                    {
                        throw new ConflictoDeCarritoException("La reserva venció o se cerró. El pago debe reconciliarse con PayPal.");
                    }

                    orden = await _clienteDePayPal.CapturarOrden(orden.Id, pago.SolicitudDeCapturaPayPalId);
                    unidad = ValidarOrdenParaCaptura(pago, orden, mensaje);
                }

                if (orden.Estado == "VOIDED")
                {
                    await LiberarInventario(pago);
                    throw new ConflictoDeCarritoException("La orden de PayPal fue anulada.");
                }

                if (unidad.Pagos?.Capturas is [var captura] && captura?.Importe?.Moneda == "USD" && captura.Importe.Valor == pago.MontoUsd)
                {
                    if (captura.Estado == "DECLINED")
                    {
                        await LiberarInventario(pago);
                        throw new ConflictoDeCarritoException("PayPal rechazó la captura.");
                    }

                    if (orden.Estado == "COMPLETED" && captura.Estado == "COMPLETED" && !string.IsNullOrWhiteSpace(captura.Id))
                    {
                        var confirmado = await FinalizarCompra(pago, captura.Id, usuario);
                        if (confirmado?.Estado == EstadoPago.Capturado && confirmado.CapturaPayPalId == captura.Id)
                        {
                            return ConstruirRespuestaDeCaptura(confirmado);
                        }
                    }

                    throw new ServicioDePagosNoDisponibleException(mensaje);
                }

                if (orden.Estado is "CREATED" or "PAYER_ACTION_REQUIRED" or "SAVED")
                {
                    throw new ConflictoDeCarritoException("El comprador debe aprobar la orden en PayPal antes de capturarla.");
                }

                throw new ServicioDePagosNoDisponibleException(mensaje);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                throw new ServicioDePagosNoDisponibleException(mensaje);
            }
        }

        private async Task<Pago?> FinalizarCompra(Pago pago, string capturaPayPalId, Usuario usuario)
        {
            var fechaUtc = DateTime.UtcNow;
            var pedido = new Pedido
            {
                Id = ObjectId.GenerateNewId().ToString(),
                PagoId = pago.Id,
                UsuarioId = pago.UsuarioId,
                Usuario = pago.Usuario ?? MapeadorDeUsuarios.ARespuestaDeUsuario(usuario),
                EsPyme = pago.EsPyme,
                MontoCrc = pago.MontoCrc,
                FechaCreacion = fechaUtc,
                FechaModificacion = fechaUtc,
                Items = pago.Items.Select(item => new ItemPedido
                {
                    ProductoId = item.ProductoId,
                    NombreProducto = item.NombreProducto,
                    Cantidad = item.Cantidad,
                    PrecioUnitarioCrc = item.PrecioUnitarioCrc
                }).ToList()
            };

            using var sesion = await _clienteMongo.StartSessionAsync();
            var actualizado = await sesion.WithTransactionAsync(async (sesionActiva, _) =>
            {
                var pagoCapturado = await _repositorioDePagos.RegistrarCaptura(sesionActiva, pago, capturaPayPalId, pedido.Id);
                if (pagoCapturado == null)
                {
                    return null;
                }

                await _repositorioDePedidos.InsertarPedido(sesionActiva, pedido);
                await _repositorioDeCarritos.RetirarItemsComprados(sesionActiva, pago.UsuarioId, pago.Items);
                return pagoCapturado;
            });

            return actualizado ?? await _repositorioDePagos.ObtenerPagoPorId(pago.UsuarioId, pago.Id);
        }

        private async Task<Pago> ReservarInventario(Pago pago)
        {
            var esPyme = await _servicioDeAcreditacionesPyme.TieneAcreditacionVigente(pago.UsuarioId);
            using var sesion = await _clienteMongo.StartSessionAsync();
            var reservado = await sesion.WithTransactionAsync<Pago?>(async (sesionActiva, _) =>
            {
                var actualizado = await _repositorioDePagos.RegistrarReserva(sesionActiva, pago, DateTime.UtcNow.Add(_duracionDeReserva));
                if (actualizado == null)
                {
                    return null;
                }

                var categoriasIds = new HashSet<string>();
                foreach (var item in pago.Items)
                {
                    var producto = await _repositorioDeProductos.ObtenerProductoPorId(item.ProductoId, sesionActiva);
                    if (producto?.Categoria == null || !producto.Activo || ServicioDeProductos.ObtenerPrecioAplicable(producto, esPyme) != item.PrecioUnitarioCrc)
                    {
                        throw new ConflictoDeCarritoException("Cambió la disponibilidad o el precio. Inicia un pago nuevo.");
                    }

                    categoriasIds.Add(producto.Categoria.Id);
                }

                foreach (var categoriaId in categoriasIds)
                {
                    var categoria = await _repositorioDeCategorias.ConfirmarCategoriaActiva(sesionActiva, categoriaId);
                    if (categoria == null)
                    {
                        throw new ConflictoDeCarritoException("Un artículo pertenece a una categoría inactiva.");
                    }
                }

                foreach (var item in pago.Items)
                {
                    var existenciasReservadas = await _repositorioDeProductos.AjustarExistenciasDePago(sesionActiva, item.ProductoId, -item.Cantidad);
                    if (!existenciasReservadas)
                    {
                        throw new ConflictoDeCarritoException("No hay existencias suficientes para completar el pago.");
                    }
                }

                return actualizado;
            });

            return reservado ?? await _repositorioDePagos.ObtenerPagoPorId(pago.UsuarioId, pago.Id) ?? throw new InvalidOperationException("No se pudo recuperar el pago.");
        }

        private async Task LiberarInventario(Pago pago)
        {
            using var sesion = await _clienteMongo.StartSessionAsync();
            await sesion.WithTransactionAsync(async (sesionActiva, _) =>
            {
                var rechazado = await _repositorioDePagos.RechazarPago(sesionActiva, pago);
                if (rechazado)
                {
                    foreach (var item in pago.Items)
                    {
                        var existenciasLiberadas = await _repositorioDeProductos.AjustarExistenciasDePago(sesionActiva, item.ProductoId, item.Cantidad);
                        if (!existenciasLiberadas)
                        {
                            throw new InvalidOperationException("No se pudieron devolver las existencias del pago rechazado.");
                        }
                    }
                }

                return rechazado;
            });
        }

        private static UnidadDeCompraDePayPal ValidarOrdenParaCaptura(Pago pago, OrdenDePayPal orden, string mensaje)
        {
            if (orden.Id != pago.OrdenPayPalId || orden.UnidadesDeCompra is not [var unidad] || unidad?.Referencia != pago.Id)
            {
                throw new ServicioDePagosNoDisponibleException(mensaje);
            }

            return unidad;
        }

        private static RespuestaDeCapturaDePago ConstruirRespuestaDeCaptura(Pago pago)
        {
            return new RespuestaDeCapturaDePago
            {
                Usuario = pago.Usuario,
                PagoId = pago.Id,
                PedidoId = pago.PedidoId,
                CapturaPayPalId = pago.CapturaPayPalId ?? throw new InvalidOperationException("El pago capturado no tiene identificador de captura."),
                Estado = pago.Estado,
                MontoUsd = pago.MontoUsd
            };
        }

        private async Task<Pago> PrepararPago(Usuario usuario, Guid claveIdempotencia)
        {
            var usuarioId = usuario.Id;
            var carrito = await _repositorioDeCarritos.ObtenerCarritoPorUsuario(usuarioId);
            if (carrito == null || carrito.Items.Count == 0)
            {
                throw new CarritoInvalidoException("El carrito está vacío.");
            }

            var ids = carrito.Items.Select(item => item.ProductoId).ToHashSet();
            if (ids.Count != carrito.Items.Count)
            {
                throw new CarritoInvalidoException("El carrito contiene productos duplicados.");
            }

            var productos = (await _repositorioDeProductos.ObtenerProductosPorIds(ids)).ToDictionary(producto => producto.Id);
            var categoriasIds = productos.Values.Select(producto => producto.Categoria?.Id).OfType<string>().Distinct();
            var categorias = await _repositorioDeCategorias.ObtenerCategoriasActivas(categoriasIds);
            var categoriasActivas = categorias.Select(categoria => categoria.Id).ToHashSet();
            var esPyme = await _servicioDeAcreditacionesPyme.TieneAcreditacionVigente(usuarioId);
            var items = new List<ItemPago>();

            foreach (var item in carrito.Items)
            {
                if (!productos.TryGetValue(item.ProductoId, out var producto) || !producto.Activo || producto.Categoria?.Id is not string categoriaId || !categoriasActivas.Contains(categoriaId) || item.Cantidad < 1 || item.Cantidad > Constantes.MAXIMO_CANTIDAD_POR_PRODUCTO || producto.Existencias < item.Cantidad)
                {
                    throw new ConflictoDeCarritoException("Hay artículos del carrito que ya no están disponibles en la cantidad solicitada.");
                }

                var precio = ServicioDeProductos.ObtenerPrecioAplicable(producto, esPyme);
                if (precio <= 0)
                {
                    throw new ConflictoDeCarritoException("Hay artículos del carrito sin un precio válido para pagar.");
                }

                items.Add(new ItemPago { ProductoId = producto.Id, LineaDeCarritoId = item.LineaId, NombreProducto = producto.Nombre, Cantidad = item.Cantidad, PrecioUnitarioCrc = precio });
            }

            var tipoDeCambio = await _clienteDeTipoDeCambio.ObtenerTipoDeCambioDeVenta();
            var montoCrc = items.Sum(item => item.PrecioUnitarioCrc * item.Cantidad);
            var montoUsd = Math.Round(montoCrc / tipoDeCambio.ColonesPorDolar, 2, MidpointRounding.AwayFromZero);
            if (montoUsd <= 0)
            {
                throw new ConflictoDeCarritoException("El total del carrito no alcanza un centavo de dólar.");
            }

            var fechaUtc = DateTime.UtcNow;
            return new Pago
            {
                Id = ObjectId.GenerateNewId().ToString(),
                UsuarioId = usuarioId,
                Usuario = MapeadorDeUsuarios.ARespuestaDeUsuario(usuario),
                ClaveIdempotencia = claveIdempotencia,
                SolicitudDeCreacionPayPalId = Guid.NewGuid(),
                SolicitudDeCapturaPayPalId = Guid.NewGuid(),
                Items = items,
                EsPyme = esPyme,
                MontoCrc = montoCrc,
                MontoUsd = montoUsd,
                ColonesPorDolar = tipoDeCambio.ColonesPorDolar,
                FechaTipoDeCambio = tipoDeCambio.Fecha,
                FuenteTipoDeCambio = "Hacienda",
                FechaCreacion = fechaUtc,
                FechaModificacion = fechaUtc
            };
        }

        private async Task<Pago> CrearOrdenPayPal(Pago pago)
        {
            if (DateTime.UtcNow - pago.FechaCreacion >= _ventanaDeReintento)
            {
                throw new ConflictoDeCarritoException("El intento de crear este pago venció. Inicia un pago nuevo con otra clave.");
            }

            const string mensaje = "PayPal Sandbox no pudo confirmar la creación del pago. Reintenta con la misma clave.";
            OrdenDePayPal orden;
            try
            {
                orden = await _clienteDePayPal.CrearOrden(pago.Id, pago.MontoUsd, pago.SolicitudDeCreacionPayPalId);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                throw new ServicioDePagosNoDisponibleException(mensaje);
            }

            var enlace = orden.Enlaces?.FirstOrDefault(enlace => enlace.Relacion is "approve" or "payer-action");
            if (orden.UnidadesDeCompra is not [var unidad] || unidad?.Referencia != pago.Id || unidad.Importe?.Moneda != "USD" || unidad.Importe.Valor != pago.MontoUsd ||
                !Uri.TryCreate(enlace?.Url, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps || url.Host is not ("www.sandbox.paypal.com" or "sandbox.paypal.com") || !string.IsNullOrEmpty(url.UserInfo))
            {
                throw new ServicioDePagosNoDisponibleException(mensaje);
            }

            var actualizado = await _repositorioDePagos.AsociarOrdenPayPal(pago.UsuarioId, pago.Id, orden.Id, url.AbsoluteUri);
            if (actualizado != null)
            {
                return actualizado;
            }

            var existente = await _repositorioDePagos.ObtenerPagoPorId(pago.UsuarioId, pago.Id);
            if (existente?.OrdenPayPalId != orden.Id)
            {
                throw new InvalidOperationException("El pago no coincide con la orden de PayPal.");
            }

            return existente;
        }
    }
}
