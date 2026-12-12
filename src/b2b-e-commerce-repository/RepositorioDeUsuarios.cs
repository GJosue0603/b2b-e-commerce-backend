using b2b_e_commerce_models;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace b2b_e_commerce_repository
{
    public interface IRepositorioDeUsuarios
    {
        Task<Usuario?> ActualizarEstado(string administradorId, string usuarioId, bool activo);
        Task<Usuario> ObtenerUsuarioPorId(string id);
        Task<Usuario> ObtenerUsuarioPorCorreo(string correo);
        Task<ResultadoPaginado<RespuestaDeUsuario>> ObtenerListaDeUsuarios(bool? activo = null, int numeroDePagina = 1, int cantidadPorPagina = 25);
        Task<Usuario> InsertarUsuario(Usuario usuario, IClientSessionHandle? sesion = null);
        Task<Usuario?> ActualizarPerfil(string usuarioId, ActualizacionDePerfil perfil);
    }

    public class RepositorioDeUsuarios : IRepositorioDeUsuarios
    {
        private readonly string COLLECTION_NAME = "usuarios";
        private readonly IMongoCollection<Usuario> _collection;
        public RepositorioDeUsuarios(IMongoClient client, IConfiguration configuracion)
        {
            ArgumentNullException.ThrowIfNull(client);

            var databaseName = configuracion["Mongo:Database"];

            if (string.IsNullOrWhiteSpace(databaseName))
            {
                throw new InvalidOperationException("MongoDB database name is not configured.");
            }

            _collection = client.GetDatabase(databaseName).GetCollection<Usuario>(COLLECTION_NAME);
        }

        public async Task<Usuario?> ActualizarEstado(string administradorId, string usuarioId, bool activo)
        {
            using var sesion = await _collection.Database.Client.StartSessionAsync();
            return await sesion.WithTransactionAsync(async (transaccion, token) =>
            {
                // Bloquear al administrador activo en la misma transacción impide bajas cruzadas
                // que dejarían la aplicación sin administradores.
                var gestor = Builders<Usuario>.Filter.Where(u => u.Id == administradorId &&
                    u.Activo && u.Rol == Constantes.ADMINISTRADOR && u.Id != usuarioId);
                var bloqueo = await _collection.UpdateOneAsync(transaccion, gestor,
                    Builders<Usuario>.Update.Inc("VersionGestionUsuarios", 1L), cancellationToken: token);
                if (bloqueo.MatchedCount == 0) return null;

                var cambio = Builders<Usuario>.Update.Set(u => u.Activo, activo)
                    .Set(u => u.FechaModificacion, DateTime.UtcNow);
                return await _collection.FindOneAndUpdateAsync(transaccion,
                    Builders<Usuario>.Filter.Eq(u => u.Id, usuarioId), cambio,
                    new FindOneAndUpdateOptions<Usuario> { ReturnDocument = ReturnDocument.After }, token);
            });
        }

        public async Task<Usuario> ObtenerUsuarioPorId(string id)
        {
            var filter = Builders<Usuario>.Filter.Eq(u => u.Id, id);

            var usuario = await _collection.Find(filter).FirstOrDefaultAsync();

            return usuario;
        }

        public async Task<Usuario> ObtenerUsuarioPorCorreo(string correo)
        {
            var filter = Builders<Usuario>.Filter.Eq(u => u.Correo, correo);

            var usuario = await _collection.Find(filter).FirstOrDefaultAsync();

            return usuario;
        }

        public async Task<ResultadoPaginado<RespuestaDeUsuario>> ObtenerListaDeUsuarios(bool? activo = null, int numeroDePagina = 1, int cantidadPorPagina = 25)
        {
            var filter = FilterDefinition<Usuario>.Empty;

            if (activo.HasValue)
            {
                filter &= Builders<Usuario>.Filter.Eq(u => u.Activo, activo);
            }

            var project = Builders<Usuario>.Projection.Expression(usuario => new RespuestaDeUsuario
            {
                Id = usuario.Id,
                Nombre = usuario.Nombre,
                Apellido1 = usuario.Apellido1,
                Apellido2 = usuario.Apellido2,
                Correo = usuario.Correo,
                Telefono = usuario.Telefono,
                Activo = usuario.Activo,
                Rol = usuario.Rol,
                FechaCreacion = usuario.FechaCreacion,
                FechaModificacion = usuario.FechaModificacion
            });

            var ordenar = Builders<Usuario>.Sort.Descending(u => u.FechaCreacion).Descending(u => u.Apellido1).Descending(u => u.Id);

            // Calcular cantidad de registros a omitir
            int cantidadDeRegistrosAOmitir = checked((int)(((long)numeroDePagina - 1) * cantidadPorPagina));

            // Traer usuarios de base de datos
            var usuariosTask = _collection.Find(filter).Sort(ordenar).Skip(cantidadDeRegistrosAOmitir).Limit(cantidadPorPagina).Project(project).ToListAsync();

            // Traer cantidad total de usuarios
            var cantidadTotalTask = _collection.CountDocumentsAsync(filter);

            await Task.WhenAll(usuariosTask, cantidadTotalTask);

            return new ResultadoPaginado<RespuestaDeUsuario>(usuariosTask.Result, cantidadTotalTask.Result, numeroDePagina, cantidadPorPagina);
        }

        public async Task<Usuario?> ActualizarPerfil(string usuarioId, ActualizacionDePerfil perfil)
        {
            var filtro = Builders<Usuario>.Filter.Where(usuario => usuario.Id == usuarioId && usuario.Activo);
            var actualizacion = Builders<Usuario>.Update.Set(usuario => usuario.Nombre, perfil.Nombre).Set(usuario => usuario.Apellido1, perfil.Apellido1).Set(usuario => usuario.Apellido2, perfil.Apellido2 ?? string.Empty).Set(usuario => usuario.Telefono, perfil.Telefono).Set(usuario => usuario.FechaModificacion, DateTime.UtcNow);
            var opciones = new FindOneAndUpdateOptions<Usuario> { ReturnDocument = ReturnDocument.After };
            var usuario = await _collection.FindOneAndUpdateAsync(filtro, actualizacion, opciones);
            return usuario;
        }

        public async Task<Usuario> InsertarUsuario(Usuario usuario, IClientSessionHandle? sesion = null)
        {
            if (sesion != null)
            {
                await _collection.InsertOneAsync(sesion, usuario);
            }
            else
            {
                await _collection.InsertOneAsync(usuario);
            }

            return usuario;
        }
    }
}
