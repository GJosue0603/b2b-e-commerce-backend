using b2b_e_commerce_models;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;
using MongoDB.Driver.Linq;

namespace b2b_e_commerce_repository
{
    public interface IRepositorioDeCarritos
    {
        Task<Carrito?> ObtenerCarritoPorUsuario(string usuarioId);
        Task<long> ActualizarCantidadDeItem(string usuarioId, string productoId, int cantidad, DateTime fechaYHora);
        Task<Carrito?> AgregarItem(RespuestaDeUsuario usuario, ItemCarrito item, int maximoDeItems, DateTime fechaYHora);
        Task<bool> CrearCarrito(Carrito carrito);
        Task<long> QuitarItem(string usuarioId, string productoId, DateTime fechaYHora);
        Task<long> EliminarCarritoDeUsuario(string usuarioId, IClientSessionHandle? sesion = null);
        Task RetirarItemsComprados(IClientSessionHandle sesion, string usuarioId, IReadOnlyList<ItemPago> itemsComprados);
    }

    public class RepositorioDeCarritos : IRepositorioDeCarritos
    {
        private readonly string COLLECTION_NAME = "carritos";
        private readonly IMongoCollection<Carrito> _collection;
        public RepositorioDeCarritos(IMongoClient client, IConfiguration configuracion)
        {
            ArgumentNullException.ThrowIfNull(client);

            var databaseName = configuracion["Mongo:Database"];

            if (string.IsNullOrWhiteSpace(databaseName))
            {
                throw new InvalidOperationException("El nombre de la base de datos de MongoDB no está configurado.");
            }

            _collection = client.GetDatabase(databaseName).GetCollection<Carrito>(COLLECTION_NAME);
        }

        public async Task<Carrito?> ObtenerCarritoPorUsuario(string usuarioId)
        {
            var filter = Builders<Carrito>.Filter.Eq(c => c.Id, usuarioId);

            var carrito = await _collection.Find(filter).FirstOrDefaultAsync();

            return carrito;
        }

        public async Task<long> ActualizarCantidadDeItem(string usuarioId, string productoId, int cantidad, DateTime fechaYHora)
        {
            var filter = Builders<Carrito>.Filter.Eq(c => c.Id, usuarioId);
            filter &= Builders<Carrito>.Filter.ElemMatch(c => c.Items, i => i.ProductoId == productoId);
            var update = Builders<Carrito>.Update.Set(c => c.Items.FirstMatchingElement().Cantidad, cantidad).Set(c => c.FechaModificacion, fechaYHora);

            var res = await _collection.UpdateOneAsync(filter, update);

            return res.MatchedCount;
        }

        public async Task<Carrito?> AgregarItem(RespuestaDeUsuario usuario, ItemCarrito item, int maximoDeItems, DateTime fechaYHora)
        {
            var filtroDeProducto = Builders<Carrito>.Filter.ElemMatch(c => c.Items, i => i.ProductoId == item.ProductoId);
            var filtro = Builders<Carrito>.Filter.Eq(c => c.Id, usuario.Id) & Builders<Carrito>.Filter.Not(filtroDeProducto) & Builders<Carrito>.Filter.SizeLt(c => c.Items, maximoDeItems);

            var agregar = Builders<Carrito>.Update.Push(c => c.Items, item).Set(c => c.Usuario, usuario).Set(c => c.FechaModificacion, fechaYHora);

            return await _collection.FindOneAndUpdateAsync(filtro, agregar, new FindOneAndUpdateOptions<Carrito> { ReturnDocument = ReturnDocument.After });
        }

        public async Task<bool> CrearCarrito(Carrito carrito)
        {
            var filtro = Builders<Carrito>.Filter.Eq(c => c.Id, carrito.Id);
            var crear = Builders<Carrito>.Update.SetOnInsert(c => c.Items, carrito.Items).SetOnInsert(c => c.Usuario, carrito.Usuario).SetOnInsert(c => c.FechaCreacion, carrito.FechaCreacion).SetOnInsert(c => c.FechaModificacion, carrito.FechaModificacion);

            var resultado = await _collection.UpdateOneAsync(filtro, crear, new UpdateOptions { IsUpsert = true });
            return resultado.UpsertedId != null;
        }

        public async Task<long> QuitarItem(string usuarioId, string productoId, DateTime fechaYHora)
        {
            var filter = Builders<Carrito>.Filter.Eq(c => c.Id, usuarioId);
            filter &= Builders<Carrito>.Filter.ElemMatch(c => c.Items, i => i.ProductoId == productoId);
            var update = Builders<Carrito>.Update.PullFilter(c => c.Items, i => i.ProductoId == productoId).Set(c => c.FechaModificacion, fechaYHora);

            var res = await _collection.UpdateOneAsync(filter, update);

            return res.ModifiedCount;
        }

        public async Task RetirarItemsComprados(IClientSessionHandle sesion, string usuarioId, IReadOnlyList<ItemPago> itemsComprados)
        {
            var filtro = Builders<Carrito>.Filter.Eq(carrito => carrito.Id, usuarioId);
            var carrito = await _collection.Find(sesion, filtro).FirstOrDefaultAsync();
            if (carrito == null)
            {
                return;
            }

            var cantidadesCompradas = itemsComprados.ToDictionary(item => (item.ProductoId, item.LineaDeCarritoId), item => item.Cantidad);
            var itemsRestantes = new List<ItemCarrito>();
            var huboCambios = false;
            foreach (var item in carrito.Items)
            {
                if (cantidadesCompradas.TryGetValue((item.ProductoId, item.LineaId), out var cantidadComprada))
                {
                    item.Cantidad -= cantidadComprada;
                    huboCambios = true;
                    if (item.Cantidad <= 0)
                    {
                        continue;
                    }
                }

                itemsRestantes.Add(item);
            }

            if (huboCambios)
            {
                var actualizacion = Builders<Carrito>.Update.Set(documento => documento.Items, itemsRestantes).Set(documento => documento.FechaModificacion, DateTime.UtcNow);
                await _collection.UpdateOneAsync(sesion, filtro, actualizacion);
            }
        }

        public async Task<long> EliminarCarritoDeUsuario(string usuarioId, IClientSessionHandle? sesion = null)
        {
            var filter = Builders<Carrito>.Filter.Eq(c => c.Id, usuarioId);

            if (sesion != null)
            {
                var res = await _collection.DeleteOneAsync(sesion, filter);
                return res.DeletedCount;
            }
            else
            {
                var res = await _collection.DeleteOneAsync(filter);
                return res.DeletedCount;
            }
        }
    }
}
