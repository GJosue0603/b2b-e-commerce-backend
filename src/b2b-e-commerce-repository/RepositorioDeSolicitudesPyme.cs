using b2b_e_commerce_models;
using b2b_e_commerce_models.Enum;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace b2b_e_commerce_repository
{
    public interface IRepositorioDeSolicitudesPyme
    {
        Task InsertarSolicitud(SolicitudPyme solicitud, IClientSessionHandle sesion);
        Task<SolicitudPyme?> ObtenerSolicitudPorId(string solicitudId, string? usuarioId = null);
        Task<SolicitudPyme?> ObtenerSolicitudPendientePorUsuario(string usuarioId);
        Task<SolicitudPyme?> ResolverSolicitudPendiente(string solicitudId, EstadoSolicitudPyme estado, string? motivoRechazo, Colaborador administrador, DateTime fechaUtc, IClientSessionHandle? sesion = null);
        Task<ResultadoPaginado<RespuestaDeSolicitudPyme>> ObtenerSolicitudes(EstadoSolicitudPyme? estado, int numeroDePagina, int cantidadPorPagina, string? usuarioId);
    }

    public class RepositorioDeSolicitudesPyme : IRepositorioDeSolicitudesPyme
    {
        private const string NOMBRE_COLECCION = "solicitudes_pyme";
        private readonly IMongoCollection<SolicitudPyme> _coleccion;

        public RepositorioDeSolicitudesPyme(IMongoClient cliente, IConfiguration configuracion)
        {
            ArgumentNullException.ThrowIfNull(cliente);
            var baseDeDatos = configuracion["Mongo:Database"];
            if (string.IsNullOrWhiteSpace(baseDeDatos))
            {
                throw new InvalidOperationException("El nombre de la base de datos de MongoDB no está configurado.");
            }

            _coleccion = cliente.GetDatabase(baseDeDatos).GetCollection<SolicitudPyme>(NOMBRE_COLECCION);
        }

        public Task InsertarSolicitud(SolicitudPyme solicitud, IClientSessionHandle sesion)
        {
            return _coleccion.InsertOneAsync(sesion, solicitud);
        }

        public async Task<SolicitudPyme?> ObtenerSolicitudPorId(string solicitudId, string? usuarioId = null)
        {
            var filtro = Builders<SolicitudPyme>.Filter.Eq(solicitud => solicitud.Id, solicitudId);
            if (usuarioId != null)
            {
                filtro &= Builders<SolicitudPyme>.Filter.Eq(solicitud => solicitud.UsuarioId, usuarioId);
            }

            return await _coleccion.Find(filtro).FirstOrDefaultAsync();
        }

        public async Task<SolicitudPyme?> ObtenerSolicitudPendientePorUsuario(string usuarioId)
        {
            var filtro = Builders<SolicitudPyme>.Filter.Eq(solicitud => solicitud.UsuarioId, usuarioId) & Builders<SolicitudPyme>.Filter.Eq(solicitud => solicitud.Estado, EstadoSolicitudPyme.Pendiente);
            return await _coleccion.Find(filtro).FirstOrDefaultAsync();
        }

        public async Task<SolicitudPyme?> ResolverSolicitudPendiente(string solicitudId, EstadoSolicitudPyme estado, string? motivoRechazo, Colaborador administrador, DateTime fechaUtc, IClientSessionHandle? sesion = null)
        {
            var filtro = Builders<SolicitudPyme>.Filter.Eq(solicitud => solicitud.Id, solicitudId) & Builders<SolicitudPyme>.Filter.Eq(solicitud => solicitud.Estado, EstadoSolicitudPyme.Pendiente);
            var actualizacion = Builders<SolicitudPyme>.Update.Set(solicitud => solicitud.Estado, estado).Set(solicitud => solicitud.MotivoRechazo, motivoRechazo).Set(solicitud => solicitud.ModificadoPor, administrador).Set(solicitud => solicitud.FechaModificacion, fechaUtc);
            var opciones = new FindOneAndUpdateOptions<SolicitudPyme> { ReturnDocument = ReturnDocument.After };

            return sesion == null
                ? await _coleccion.FindOneAndUpdateAsync(filtro, actualizacion, opciones)
                : await _coleccion.FindOneAndUpdateAsync(sesion, filtro, actualizacion, opciones);
        }

        public async Task<ResultadoPaginado<RespuestaDeSolicitudPyme>> ObtenerSolicitudes(EstadoSolicitudPyme? estado, int numeroDePagina, int cantidadPorPagina, string? usuarioId)
        {
            var filtro = estado.HasValue ? Builders<SolicitudPyme>.Filter.Eq(solicitud => solicitud.Estado, estado.Value) : FilterDefinition<SolicitudPyme>.Empty;
            if (usuarioId != null)
            {
                filtro &= Builders<SolicitudPyme>.Filter.Eq(solicitud => solicitud.UsuarioId, usuarioId);
            }

            var orden = Builders<SolicitudPyme>.Sort.Descending(solicitud => solicitud.FechaCreacion).Descending(solicitud => solicitud.Id);
            var omitir = checked((numeroDePagina - 1) * cantidadPorPagina);

            var proyeccion = Builders<SolicitudPyme>.Projection.Expression(solicitud => new RespuestaDeSolicitudPyme
            {
                Id = solicitud.Id,
                Usuario = solicitud.Usuario,
                NombreEmpresa = solicitud.NombreEmpresa,
                IdentificacionEmpresa = solicitud.IdentificacionEmpresa,
                Observaciones = solicitud.Observaciones,
                Estado = solicitud.Estado,
                MotivoRechazo = solicitud.MotivoRechazo,
                FechaCreacion = solicitud.FechaCreacion,
                FechaModificacion = solicitud.FechaModificacion
            });

            var solicitudesTask = _coleccion.Find(filtro).Sort(orden).Skip(omitir).Limit(cantidadPorPagina).Project(proyeccion).ToListAsync();
            var totalTask = _coleccion.CountDocumentsAsync(filtro);

            await Task.WhenAll(solicitudesTask, totalTask);

            return new ResultadoPaginado<RespuestaDeSolicitudPyme>(await solicitudesTask, await totalTask, numeroDePagina, cantidadPorPagina);
        }
    }
}
