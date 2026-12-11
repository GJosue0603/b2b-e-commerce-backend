using b2b_e_commerce_models;
using b2b_e_commerce_models.Enum;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace b2b_e_commerce_repository
{
    public interface IRepositorioDePagos
    {
        Task InsertarPago(Pago pago);
        Task<Pago?> ObtenerPagoPorId(string usuarioId, string pagoId);
        Task<Pago?> ObtenerPagoPorClaveIdempotencia(string usuarioId, Guid claveIdempotencia);
        Task<Pago?> AsociarOrdenPayPal(string usuarioId, string pagoId, string ordenPayPalId, string urlAprobacion);
        Task<Pago?> RegistrarReserva(IClientSessionHandle sesion, Pago pago, DateTime vencimiento);
        Task<bool> RechazarPago(IClientSessionHandle sesion, Pago pago);
        Task<Pago?> RegistrarCaptura(IClientSessionHandle sesion, Pago pago, string capturaPayPalId, string pedidoId);
    }

    public class RepositorioDePagos : IRepositorioDePagos
    {
        private const string NOMBRE_COLECCION = "pagos";
        private readonly IMongoCollection<Pago> _coleccion;

        public RepositorioDePagos(IMongoClient cliente, IConfiguration configuracion)
        {
            var baseDeDatos = configuracion["Mongo:Database"];
            if (string.IsNullOrWhiteSpace(baseDeDatos))
            {
                throw new InvalidOperationException("El nombre de la base de datos de MongoDB no está configurado.");
            }

            _coleccion = cliente.GetDatabase(baseDeDatos).GetCollection<Pago>(NOMBRE_COLECCION);
        }

        public Task InsertarPago(Pago pago)
        {
            return _coleccion.InsertOneAsync(pago);
        }

        public async Task<Pago?> ObtenerPagoPorId(string usuarioId, string pagoId)
        {
            return await _coleccion.Find(pago => pago.Id == pagoId && pago.UsuarioId == usuarioId).FirstOrDefaultAsync();
        }

        public async Task<Pago?> ObtenerPagoPorClaveIdempotencia(string usuarioId, Guid claveIdempotencia)
        {
            return await _coleccion.Find(pago => pago.UsuarioId == usuarioId && pago.ClaveIdempotencia == claveIdempotencia).FirstOrDefaultAsync();
        }

        public async Task<Pago?> AsociarOrdenPayPal(string usuarioId, string pagoId, string ordenPayPalId, string urlAprobacion)
        {
            var filtro = Builders<Pago>.Filter.Where(pago => pago.Id == pagoId && pago.UsuarioId == usuarioId && pago.OrdenPayPalId == null);
            var actualizacion = Builders<Pago>.Update.Set(pago => pago.OrdenPayPalId, ordenPayPalId).Set(pago => pago.UrlAprobacionPayPal, urlAprobacion).Set(pago => pago.FechaModificacion, DateTime.UtcNow);
            var opciones = new FindOneAndUpdateOptions<Pago> { ReturnDocument = ReturnDocument.After };
            return await _coleccion.FindOneAndUpdateAsync(filtro, actualizacion, opciones);
        }

        public async Task<Pago?> RegistrarReserva(IClientSessionHandle sesion, Pago pago, DateTime vencimiento)
        {
            var filtro = FiltrarPagoPendiente(pago) & Builders<Pago>.Filter.Eq(documento => documento.FechaVencimientoReserva, null);
            var actualizacion = Builders<Pago>.Update.Set(documento => documento.FechaVencimientoReserva, vencimiento).Set(documento => documento.FechaModificacion, DateTime.UtcNow);
            return await _coleccion.FindOneAndUpdateAsync(sesion, filtro, actualizacion, new FindOneAndUpdateOptions<Pago> { ReturnDocument = ReturnDocument.After });
        }

        public async Task<bool> RechazarPago(IClientSessionHandle sesion, Pago pago)
        {
            var actualizacion = Builders<Pago>.Update.Set(documento => documento.Estado, EstadoPago.Rechazado).Set(documento => documento.FechaModificacion, DateTime.UtcNow);
            var resultado = await _coleccion.UpdateOneAsync(sesion, FiltrarPagoPendienteConReserva(pago), actualizacion);
            return resultado.ModifiedCount == 1;
        }

        public async Task<Pago?> RegistrarCaptura(IClientSessionHandle sesion, Pago pago, string capturaPayPalId, string pedidoId)
        {
            var actualizacion = Builders<Pago>.Update.Set(documento => documento.CapturaPayPalId, capturaPayPalId).Set(documento => documento.PedidoId, pedidoId).Set(documento => documento.Estado, EstadoPago.Capturado).Set(documento => documento.FechaModificacion, DateTime.UtcNow);
            return await _coleccion.FindOneAndUpdateAsync(sesion, FiltrarPagoPendienteConReserva(pago), actualizacion, new FindOneAndUpdateOptions<Pago> { ReturnDocument = ReturnDocument.After });
        }

        private static FilterDefinition<Pago> FiltrarPagoPendiente(Pago pago)
        {
            return Builders<Pago>.Filter.Where(documento => documento.Id == pago.Id && documento.UsuarioId == pago.UsuarioId && documento.OrdenPayPalId == pago.OrdenPayPalId && documento.Estado == EstadoPago.Pendiente);
        }

        private static FilterDefinition<Pago> FiltrarPagoPendienteConReserva(Pago pago)
        {
            return FiltrarPagoPendiente(pago) & Builders<Pago>.Filter.Ne(documento => documento.FechaVencimientoReserva, null);
        }
    }
}
