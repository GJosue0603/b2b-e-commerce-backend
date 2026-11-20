using b2b_e_commerce_models;
using b2b_e_commerce_models.Enum;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace b2b_e_commerce_repository
{
    public interface IRepositorioDePagos
    {
        Task InsertarPago(Pago pago, IClientSessionHandle? sesion = null);
        Task<Pago> ObtenerPagoPorId(string pagoId);
        Task<ResultadoPaginado<Pago>> ObtenerListaDePagos(string? usuarioId = null, EstadoPago? estado = null, int numeroDePagina = 1, int cantidadPorPagina = 25);
        Task<long> ActualizarEstadoDePago(string pagoId, EstadoPago estado, string motivo, IClientSessionHandle? sesion = null);
    }

    public class RepositorioDePagos : IRepositorioDePagos
    {
        private readonly string COLLECTION_NAME = "pagos";
        private readonly IMongoCollection<Pago> _collection;

        public RepositorioDePagos(IMongoClient client, IConfiguration configuracion)
        {
            ArgumentNullException.ThrowIfNull(client);

            var databaseName = configuracion["Mongo:Database"];

            if (string.IsNullOrWhiteSpace(databaseName))
            {
                throw new InvalidOperationException("El nombre de la base de datos de MongoDB no está configurado.");
            }

            _collection = client.GetDatabase(databaseName).GetCollection<Pago>(COLLECTION_NAME);
        }

        public async Task InsertarPago(Pago pago, IClientSessionHandle? sesion = null)
        {
            if (sesion != null)
            {
                await _collection.InsertOneAsync(sesion, pago);
            }
            else
            {
                await _collection.InsertOneAsync(pago);
            }
        }

        public async Task<Pago> ObtenerPagoPorId(string pagoId)
        {
            var filter = Builders<Pago>.Filter.Eq(p => p.Id, pagoId);

            return await _collection.Find(filter).FirstOrDefaultAsync();
        }

        public async Task<ResultadoPaginado<Pago>> ObtenerListaDePagos(string? usuarioId = null, EstadoPago? estado = null, int numeroDePagina = 1, int cantidadPorPagina = 25)
        {
            var filter = FilterDefinition<Pago>.Empty;

            if (usuarioId != null)
            {
                filter &= Builders<Pago>.Filter.Eq(p => p.UsuarioId, usuarioId);
            }

            if (estado.HasValue)
            {
                filter &= Builders<Pago>.Filter.Eq(p => p.Estado, estado.Value);
            }

            var ordenar = Builders<Pago>.Sort.Descending(p => p.FechaPago).Descending(p => p.Id);

            int cantidadDeRegistrosAOmitir = checked((int)(((long)numeroDePagina - 1) * cantidadPorPagina));

            var pagosTask = _collection
                .Find(filter)
                .Sort(ordenar)
                .Skip(cantidadDeRegistrosAOmitir)
                .Limit(cantidadPorPagina)
                .ToListAsync();

            var cantidadTotalTask = _collection.CountDocumentsAsync(filter);

            await Task.WhenAll(pagosTask, cantidadTotalTask);

            return new ResultadoPaginado<Pago>(
                pagosTask.Result,
                cantidadTotalTask.Result,
                numeroDePagina,
                cantidadPorPagina
            );
        }

        public async Task<long> ActualizarEstadoDePago(string pagoId, EstadoPago estado, string motivo, IClientSessionHandle? sesion = null)
        {
            var filter = Builders<Pago>.Filter.Eq(p => p.Id, pagoId);
            var update = Builders<Pago>.Update
                .Set(p => p.Estado, estado)
                .Set(p => p.Motivo, motivo);

            var res = sesion != null
                ? await _collection.UpdateOneAsync(sesion, filter, update)
                : await _collection.UpdateOneAsync(filter, update);

            return res.ModifiedCount;
        }
    }
}
