using b2b_e_commerce_models;
using b2b_e_commerce_models.Enum;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace b2b_e_commerce_repository
{
    public interface IRepositorioDePedidos
    {
        Task InsertarPedido(Pedido pedido, IClientSessionHandle? sesion = null);
        Task<Pedido> ObtenerPedidoPorId(string pedidoId);
        Task<ResultadoPaginado<Pedido>> ObtenerListaDePedidos(string? usuarioId = null, EstadoPedido? estado = null, int numeroDePagina = 1, int cantidadPorPagina = 25);
        Task<long> ActualizarEstadoDePedido(string pedidoId, EstadoPedido estadoActual, EstadoPedido nuevoEstado, DateTime fechaYHora, IClientSessionHandle? sesion = null);
    }

    public class RepositorioDePedidos : IRepositorioDePedidos
    {
        private readonly string COLLECTION_NAME = "pedidos";
        private readonly IMongoCollection<Pedido> _collection;

        public RepositorioDePedidos(IMongoClient client, IConfiguration configuracion)
        {
            ArgumentNullException.ThrowIfNull(client);

            var databaseName = configuracion["Mongo:Database"];

            if (string.IsNullOrWhiteSpace(databaseName))
            {
                throw new InvalidOperationException("El nombre de la base de datos de MongoDB no está configurado.");
            }

            _collection = client.GetDatabase(databaseName).GetCollection<Pedido>(COLLECTION_NAME);
        }

        public async Task InsertarPedido(Pedido pedido, IClientSessionHandle? sesion = null)
        {
            if (sesion != null)
            {
                await _collection.InsertOneAsync(sesion, pedido);
            }
            else
            {
                await _collection.InsertOneAsync(pedido);
            }
        }

        public async Task<Pedido> ObtenerPedidoPorId(string pedidoId)
        {
            var filter = Builders<Pedido>.Filter.Eq(p => p.Id, pedidoId);

            return await _collection.Find(filter).FirstOrDefaultAsync();
        }

        public async Task<ResultadoPaginado<Pedido>> ObtenerListaDePedidos(string? usuarioId = null, EstadoPedido? estado = null, int numeroDePagina = 1, int cantidadPorPagina = 25)
        {
            var filter = FilterDefinition<Pedido>.Empty;

            if (usuarioId != null)
            {
                filter &= Builders<Pedido>.Filter.Eq(p => p.UsuarioId, usuarioId);
            }

            if (estado.HasValue)
            {
                filter &= Builders<Pedido>.Filter.Eq(p => p.Estado, estado.Value);
            }

            var ordenar = Builders<Pedido>.Sort.Descending(p => p.FechaPedido).Descending(p => p.Id);

            int cantidadDeRegistrosAOmitir = checked((int)(((long)numeroDePagina - 1) * cantidadPorPagina));

            var pedidosTask = _collection
                .Find(filter)
                .Sort(ordenar)
                .Skip(cantidadDeRegistrosAOmitir)
                .Limit(cantidadPorPagina)
                .ToListAsync();

            var cantidadTotalTask = _collection.CountDocumentsAsync(filter);

            await Task.WhenAll(pedidosTask, cantidadTotalTask);

            return new ResultadoPaginado<Pedido>(
                pedidosTask.Result,
                cantidadTotalTask.Result,
                numeroDePagina,
                cantidadPorPagina
            );
        }

        public async Task<long> ActualizarEstadoDePedido(string pedidoId, EstadoPedido estadoActual, EstadoPedido nuevoEstado, DateTime fechaYHora, IClientSessionHandle? sesion = null)
        {
            var filter = Builders<Pedido>.Filter.Eq(p => p.Id, pedidoId);
            filter &= Builders<Pedido>.Filter.Eq(p => p.Estado, estadoActual);

            var update = Builders<Pedido>.Update
                .Set(p => p.Estado, nuevoEstado)
                .Set(p => p.FechaModificacion, fechaYHora);

            var res = sesion != null
                ? await _collection.UpdateOneAsync(sesion, filter, update)
                : await _collection.UpdateOneAsync(filter, update);

            return res.ModifiedCount;
        }
    }
}
