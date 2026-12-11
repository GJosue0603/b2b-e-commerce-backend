using b2b_e_commerce_models;
using b2b_e_commerce_models.Enum;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace b2b_e_commerce_repository
{
    public interface IRepositorioDePedidos
    {
        Task InsertarPedido(IClientSessionHandle sesion, Pedido pedido);
        Task<Pedido?> ObtenerPedido(string pedidoId, string? usuarioId = null);
        Task<ResultadoPaginado<Pedido>> ObtenerPedidos(string? usuarioId, EstadoPedido? estado, int numeroDePagina, int cantidadPorPagina);
        Task<Pedido?> ActualizarEstado(string pedidoId, EstadoPedido estadoAnterior, EstadoPedido estadoNuevo);
    }

    public class RepositorioDePedidos : IRepositorioDePedidos
    {
        private const string NOMBRE_COLECCION = "pedidos";
        private readonly IMongoCollection<Pedido> _coleccion;

        public RepositorioDePedidos(IMongoClient cliente, IConfiguration configuracion)
        {
            var baseDeDatos = configuracion["Mongo:Database"];
            if (string.IsNullOrWhiteSpace(baseDeDatos))
            {
                throw new InvalidOperationException("El nombre de la base de datos de MongoDB no está configurado.");
            }

            _coleccion = cliente.GetDatabase(baseDeDatos).GetCollection<Pedido>(NOMBRE_COLECCION);
        }

        public Task InsertarPedido(IClientSessionHandle sesion, Pedido pedido)
        {
            return _coleccion.InsertOneAsync(sesion, pedido);
        }

        public async Task<Pedido?> ObtenerPedido(string pedidoId, string? usuarioId = null)
        {
            var filtro = Builders<Pedido>.Filter.Eq(pedido => pedido.Id, pedidoId);
            if (usuarioId != null)
            {
                filtro &= Builders<Pedido>.Filter.Eq(pedido => pedido.UsuarioId, usuarioId);
            }

            return await _coleccion.Find(filtro).FirstOrDefaultAsync();
        }

        public async Task<ResultadoPaginado<Pedido>> ObtenerPedidos(string? usuarioId, EstadoPedido? estado, int numeroDePagina, int cantidadPorPagina)
        {
            var filtros = Builders<Pedido>.Filter;
            var filtro = filtros.Empty;
            if (usuarioId != null)
            {
                filtro &= filtros.Eq(pedido => pedido.UsuarioId, usuarioId);
            }

            if (estado.HasValue)
            {
                filtro &= filtros.Eq(pedido => pedido.Estado, estado.Value);
            }

            var orden = Builders<Pedido>.Sort.Descending(pedido => pedido.FechaCreacion).Descending(pedido => pedido.Id);
            var cantidadAOmitir = checked((numeroDePagina - 1) * cantidadPorPagina);
            var pedidosTask = _coleccion.Find(filtro).Sort(orden).Skip(cantidadAOmitir).Limit(cantidadPorPagina).ToListAsync();
            var cantidadTotalTask = _coleccion.CountDocumentsAsync(filtro);
            await Task.WhenAll(pedidosTask, cantidadTotalTask);

            return new ResultadoPaginado<Pedido>(pedidosTask.Result, cantidadTotalTask.Result, numeroDePagina, cantidadPorPagina);
        }

        public async Task<Pedido?> ActualizarEstado(string pedidoId, EstadoPedido estadoAnterior, EstadoPedido estadoNuevo)
        {
            var filtro = Builders<Pedido>.Filter.Where(pedido => pedido.Id == pedidoId && pedido.Estado == estadoAnterior);
            var actualizacion = Builders<Pedido>.Update.Set(pedido => pedido.Estado, estadoNuevo).Set(pedido => pedido.FechaModificacion, DateTime.UtcNow);
            var opciones = new FindOneAndUpdateOptions<Pedido> { ReturnDocument = ReturnDocument.After };
            return await _coleccion.FindOneAndUpdateAsync(filtro, actualizacion, opciones);
        }
    }
}
