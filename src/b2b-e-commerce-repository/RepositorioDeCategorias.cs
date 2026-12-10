
using b2b_e_commerce_models;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace b2b_e_commerce_repository
{
    public interface IRepositorioDeCategorias
    {
        Task<Categoria?> ObtenerCategoriaPorId(string id);
        Task<ResultadoPaginado<RespuestaDeCategoria>> ObtenerListaDeCategorias(bool activo, int numeroDePagina, int cantidadPorPagina);
        Task<Categoria> InsertarCategoria(Categoria categoria);
        Task<Categoria?> ModificarCategoria(string id, Categoria categoria);
        Task<Categoria?> DesactivarCategoria(string id, Colaborador modificador);
        Task<List<Categoria>> ObtenerCategoriasActivas(IEnumerable<string>? ids = null);
        Task<Categoria?> ConfirmarCategoriaActiva(IClientSessionHandle sesion, string id);
    }

    public class RepositorioDeCategorias : IRepositorioDeCategorias
    {
        private readonly string COLLECTION_NAME = "categorias";
        private readonly IMongoCollection<Categoria> _collection;

        public RepositorioDeCategorias(IMongoClient client, IConfiguration configuracion)
        {
            ArgumentNullException.ThrowIfNull(client);

            var databaseName = configuracion["Mongo:Database"];

            if (string.IsNullOrWhiteSpace(databaseName))
            {
                throw new InvalidOperationException("MongoDB database name is not configured.");
            }

            _collection = client.GetDatabase(databaseName).GetCollection<Categoria>(COLLECTION_NAME);
        }

        public async Task<Categoria?> ObtenerCategoriaPorId(string id)
        {
            var filter = Builders<Categoria>.Filter.Eq(c => c.Id, id);

            var categoria = await _collection.Find(filter).FirstOrDefaultAsync();

            return categoria;
        }

        public async Task<ResultadoPaginado<RespuestaDeCategoria>> ObtenerListaDeCategorias(bool activo, int numeroDePagina, int cantidadPorPagina)
        {
            var filtro = Builders<Categoria>.Filter.Eq(c => c.Activo, activo);
            var ordenar = Builders<Categoria>.Sort.Ascending(c => c.Nombre).Ascending(c => c.Id);
            var cantidadDeRegistrosAOmitir = checked((numeroDePagina - 1) * cantidadPorPagina);

            var proyeccion = Builders<Categoria>.Projection.Expression(categoria => new RespuestaDeCategoria
            {
                Id = categoria.Id,
                Nombre = categoria.Nombre,
                Descripcion = categoria.Descripcion
            });

            var categoriasTask = _collection.Find(filtro).Sort(ordenar).Skip(cantidadDeRegistrosAOmitir).Limit(cantidadPorPagina).Project(proyeccion).ToListAsync();
            var cantidadTotalTask = _collection.CountDocumentsAsync(filtro);
            await Task.WhenAll(categoriasTask, cantidadTotalTask);

            return new ResultadoPaginado<RespuestaDeCategoria>(categoriasTask.Result, cantidadTotalTask.Result, numeroDePagina, cantidadPorPagina);
        }

        public async Task<Categoria> InsertarCategoria(Categoria categoria)
        {
            await _collection.InsertOneAsync(categoria);

            return categoria;
        }

        public async Task<Categoria?> ModificarCategoria(string id, Categoria categoria)
        {
            var filter = Builders<Categoria>.Filter.Eq(c => c.Id, id) & Builders<Categoria>.Filter.Eq(c => c.Activo, true);

            var actualizacion = Builders<Categoria>.Update
                .Set(c => c.Nombre, categoria.Nombre)
                .Set(c => c.Descripcion, categoria.Descripcion)
                .Set(c => c.ModificadoPor, categoria.ModificadoPor)
                .Set(c => c.FechaModificacion, categoria.FechaModificacion);

            var opciones = new FindOneAndUpdateOptions<Categoria>
            {
                ReturnDocument = ReturnDocument.After
            };

            var categoriaActualizada = await _collection.FindOneAndUpdateAsync(filter, actualizacion, opciones);

            return categoriaActualizada;
        }

        public async Task<List<Categoria>> ObtenerCategoriasActivas(IEnumerable<string>? ids = null)
        {
            var filtro = Builders<Categoria>.Filter.Eq(c => c.Activo, true);
            if (ids != null)
            {
                filtro &= Builders<Categoria>.Filter.In(c => c.Id, ids);
            }

            var proyeccion = Builders<Categoria>.Projection.Expression(categoria => new Categoria
            {
                Id = categoria.Id,
                Nombre = categoria.Nombre,
                Descripcion = categoria.Descripcion,
                Activo = categoria.Activo
            });

            var categorias = await _collection.Find(filtro).Project(proyeccion).ToListAsync();

            return categorias;
        }

        public async Task<Categoria?> ConfirmarCategoriaActiva(IClientSessionHandle sesion, string id)
        {
            var filtro = Builders<Categoria>.Filter.Eq(c => c.Id, id) & Builders<Categoria>.Filter.Eq(c => c.Activo, true);
            // La escritura en la misma transacción hace que una baja concurrente compita con la asignación.
            var actualizacion = Builders<Categoria>.Update.Inc(c => c.RevisionDeDisponibilidad, 1);
            var opciones = new FindOneAndUpdateOptions<Categoria> { ReturnDocument = ReturnDocument.After };
            var categoria = await _collection.FindOneAndUpdateAsync(sesion, filtro, actualizacion, opciones);

            return categoria;
        }

        public async Task<Categoria?> DesactivarCategoria(string id, Colaborador modificador)
        {
            var filter = Builders<Categoria>.Filter.Eq(c => c.Id, id) & Builders<Categoria>.Filter.Eq(c => c.Activo, true);

            var actualizacion = Builders<Categoria>.Update.Set(c => c.Activo, false).Set(c => c.ModificadoPor, modificador).Set(c => c.FechaModificacion, DateTime.UtcNow);

            var opciones = new FindOneAndUpdateOptions<Categoria>
            {
                ReturnDocument = ReturnDocument.After
            };

            var categoria = await _collection.FindOneAndUpdateAsync(filter, actualizacion, opciones);

            return categoria;
        }
    }

}
