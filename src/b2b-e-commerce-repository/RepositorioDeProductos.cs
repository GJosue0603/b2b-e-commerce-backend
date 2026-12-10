
using b2b_e_commerce_models;
using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.RegularExpressions;

namespace b2b_e_commerce_repository
{
    public interface IRepositorioDeProductos
    {
        Task<Producto> ObtenerProductoPorId(string id, IClientSessionHandle? sesion = null);
        Task<ResultadoPaginado<Producto>> ObtenerListaDeProductos(IEnumerable<string>? categorias, bool? activo, string? busqueda, int numeroDePagina, int cantidadPorPagina);
        Task<List<Producto>> ObtenerProductosPorIds(IEnumerable<string> ids);
        Task InsertarProducto(Producto producto, IClientSessionHandle? sesion = null);
        Task<bool> ModificarProducto(Producto producto, IClientSessionHandle sesion, int? existencias);
        Task<bool> DesactivarProducto(string id, Colaborador modificador);
        Task<Producto?> AjustarExistencias(string id, int cantidad, Colaborador modificador);
        Task<bool> AjustarExistenciasDePago(IClientSessionHandle sesion, string productoId, int cantidad);
        Task<bool> AgregarImagenes(string id, List<ImagenDeProducto> imagenes, Colaborador modificador);
        Task<bool> RetirarImagen(string id, string imagenId, Colaborador modificador);
    }
    public class RepositorioDeProductos : IRepositorioDeProductos
    {
        private readonly string COLLECTION_NAME = "productos";
        private readonly IMongoCollection<Producto> _collection;

        public RepositorioDeProductos(IMongoClient client, IConfiguration configuracion)
        {
            ArgumentNullException.ThrowIfNull(client);
            var databaseName = configuracion["Mongo:Database"];

            if (string.IsNullOrWhiteSpace(databaseName))
            {
                throw new InvalidOperationException("MongoDB database name is not configured.");
            }

            _collection = client.GetDatabase(databaseName).GetCollection<Producto>(COLLECTION_NAME);
        }

        public async Task<Producto> ObtenerProductoPorId(string id, IClientSessionHandle? sesion = null)
        {
            var filter = Builders<Producto>.Filter.Eq(p => p.Id, id);

            var consulta = sesion == null ? _collection.Find(filter) : _collection.Find(sesion, filter);
            var producto = await consulta.FirstOrDefaultAsync();

            return producto;
        }

        public async Task<List<Producto>> ObtenerProductosPorIds(IEnumerable<string> ids)
        {
            var filtro = Builders<Producto>.Filter.In(p => p.Id, ids);
            var proyeccion = Builders<Producto>.Projection.Expression(producto => new Producto
            {
                Id = producto.Id,
                Nombre = producto.Nombre,
                PrecioRegular = producto.PrecioRegular,
                PrecioPyme = producto.PrecioPyme,
                Categoria = producto.Categoria,
                Existencias = producto.Existencias,
                Activo = producto.Activo
            });

            var productos = await _collection.Find(filtro).Project(proyeccion).ToListAsync();

            return productos;
        }

        public async Task<ResultadoPaginado<Producto>> ObtenerListaDeProductos(IEnumerable<string>? categorias, bool? activo, string? busqueda, int numeroDePagina, int cantidadPorPagina)
        {
            var filtros = Builders<Producto>.Filter;
            var filtro = filtros.Empty;
            if (categorias != null)
            {
                filtro &= filtros.In(p => p.Categoria.Id, categorias);
            }

            if (activo.HasValue)
            {
                filtro &= filtros.Eq(p => p.Activo, activo.Value);
            }

            if (!string.IsNullOrWhiteSpace(busqueda))
            {
                var patron = new BsonRegularExpression(Regex.Escape(busqueda.Trim()), "i");
                filtro &= filtros.Regex(p => p.Nombre, patron) | filtros.Regex(p => p.Descripcion, patron);
            }

            var ordenar = Builders<Producto>.Sort.Descending(p => p.FechaCreacion).Descending(p => p.Nombre).Descending(p => p.Id);
            var cantidadDeRegistrosAOmitir = checked((numeroDePagina - 1) * cantidadPorPagina);
            var productosTask = _collection.Find(filtro).Sort(ordenar).Skip(cantidadDeRegistrosAOmitir).Limit(cantidadPorPagina).ToListAsync();
            var cantidadTotalTask = _collection.CountDocumentsAsync(filtro);
            await Task.WhenAll(productosTask, cantidadTotalTask);

            return new ResultadoPaginado<Producto>(productosTask.Result, cantidadTotalTask.Result, numeroDePagina, cantidadPorPagina);
        }

        public async Task InsertarProducto(Producto producto, IClientSessionHandle? sesion = null)
        {
            if (sesion != null)
            {
                await _collection.InsertOneAsync(sesion, producto);
            }
            else
            {
                await _collection.InsertOneAsync(producto);
            }
        }

        public async Task<bool> ModificarProducto(Producto producto, IClientSessionHandle sesion, int? existencias)
        {
            var filtro = Builders<Producto>.Filter.Where(p => p.Id == producto.Id && p.Activo);
            var actualizacion = Builders<Producto>.Update
                .Set(p => p.Nombre, producto.Nombre)
                .Set(p => p.Descripcion, producto.Descripcion)
                .Set(p => p.Categoria, producto.Categoria)
                .Set(p => p.PrecioRegular, producto.PrecioRegular)
                .Set(p => p.PrecioPyme, producto.PrecioPyme)
                .Set(p => p.ModificadoPor, producto.ModificadoPor)
                .Set(p => p.FechaModificacion, DateTime.UtcNow);

            if (existencias.HasValue)
            {
                actualizacion = actualizacion.Set(p => p.Existencias, existencias.Value);
            }

            var resultado = await _collection.UpdateOneAsync(sesion, filtro, actualizacion);
            return resultado.MatchedCount == 1;
        }

        public async Task<bool> DesactivarProducto(string id, Colaborador modificador)
        {
            var filtro = Builders<Producto>.Filter.Where(p => p.Id == id && p.Activo);
            var actualizacion = Builders<Producto>.Update.Set(p => p.Activo, false).Set(p => p.ModificadoPor, modificador).Set(p => p.FechaModificacion, DateTime.UtcNow);
            var resultado = await _collection.UpdateOneAsync(filtro, actualizacion);
            return resultado.MatchedCount == 1;
        }

        public async Task<Producto?> AjustarExistencias(string id, int cantidad, Colaborador modificador)
        {
            var minimo = cantidad < 0 ? -cantidad : 0;
            var maximo = cantidad > 0 ? int.MaxValue - cantidad : int.MaxValue;
            var filtro = Builders<Producto>.Filter.Where(p => p.Id == id && p.Activo && p.Existencias >= minimo && p.Existencias <= maximo);
            var actualizacion = Builders<Producto>.Update.Inc(p => p.Existencias, cantidad).Set(p => p.ModificadoPor, modificador).Set(p => p.FechaModificacion, DateTime.UtcNow);
            var opciones = new FindOneAndUpdateOptions<Producto> { ReturnDocument = ReturnDocument.After };
            var producto = await _collection.FindOneAndUpdateAsync(filtro, actualizacion, opciones);

            return producto;
        }

        public async Task<bool> AjustarExistenciasDePago(IClientSessionHandle sesion, string productoId, int cantidad)
        {
            var minimo = cantidad < 0 ? -cantidad : 0;
            var maximo = cantidad > 0 ? int.MaxValue - cantidad : int.MaxValue;
            var filtro = Builders<Producto>.Filter.Where(producto => producto.Id == productoId && producto.Existencias >= minimo && producto.Existencias <= maximo);
            var actualizacion = Builders<Producto>.Update.Inc(producto => producto.Existencias, cantidad);
            var resultado = await _collection.UpdateOneAsync(sesion, filtro, actualizacion);
            return resultado.ModifiedCount == 1;
        }

        public async Task<bool> AgregarImagenes(string id, List<ImagenDeProducto> imagenes, Colaborador modificador)
        {
            var filtros = Builders<Producto>.Filter;
            var posicionLimite = Constantes.MAXIMO_IMAGENES_POR_PRODUCTO - imagenes.Count;
            var filtro = filtros.Where(p => p.Id == id && p.Activo) & filtros.Exists($"{nameof(Producto.Imagenes)}.{posicionLimite}", false);
            var actualizacion = Builders<Producto>.Update.PushEach(p => p.Imagenes, imagenes).Unset(p => p.ImagenUrl).Set(p => p.ModificadoPor, modificador).Set(p => p.FechaModificacion, DateTime.UtcNow);
            var resultado = await _collection.UpdateOneAsync(filtro, actualizacion);
            return resultado.MatchedCount == 1;
        }

        public async Task<bool> RetirarImagen(string id, string imagenId, Colaborador modificador)
        {
            var filtros = Builders<Producto>.Filter;
            var filtro = filtros.Where(p => p.Id == id && p.Activo) & filtros.ElemMatch(p => p.Imagenes, i => i.Id == imagenId);
            var actualizacion = Builders<Producto>.Update.PullFilter(p => p.Imagenes, i => i.Id == imagenId).Set(p => p.ModificadoPor, modificador).Set(p => p.FechaModificacion, DateTime.UtcNow);
            var resultado = await _collection.UpdateOneAsync(filtro, actualizacion);
            return resultado.MatchedCount == 1;
        }
    }
}

