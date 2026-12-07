using b2b_e_commerce_models;
using b2b_e_commerce_models.Enum;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace b2b_e_commerce_repository
{
    public interface IRepositorioDeSolicitudesPyme
    {
        Task InsertarSolicitud(SolicitudPyme solicitud);
        Task<SolicitudPyme?> ObtenerSolicitudPorId(string solicitudId, string? usuarioId = null);
        Task<SolicitudPyme?> ObtenerSolicitudPendientePorUsuario(string usuarioId);
        Task<ResultadoPaginado<RespuestaDeSolicitudPyme>> ObtenerSolicitudes(EstadoSolicitudPyme? estado, int numeroDePagina, int cantidadPorPagina);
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

        public Task InsertarSolicitud(SolicitudPyme solicitud)
        {
            return _coleccion.InsertOneAsync(solicitud);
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

        public async Task<ResultadoPaginado<RespuestaDeSolicitudPyme>> ObtenerSolicitudes(EstadoSolicitudPyme? estado, int numeroDePagina, int cantidadPorPagina)
        {
            var filtro = estado.HasValue ? Builders<SolicitudPyme>.Filter.Eq(solicitud => solicitud.Estado, estado.Value) : FilterDefinition<SolicitudPyme>.Empty;

            var orden = Builders<SolicitudPyme>.Sort.Descending(solicitud => solicitud.FechaCreacion).Descending(solicitud => solicitud.Id);
            var omitir = checked((numeroDePagina - 1) * cantidadPorPagina);

            var proyeccion = Builders<SolicitudPyme>.Projection.Expression(solicitud => new RespuestaDeSolicitudPyme
            {
                Id = solicitud.Id,
                NombreEmpresa = solicitud.NombreEmpresa,
                IdentificacionEmpresa = solicitud.IdentificacionEmpresa,
                Observaciones = solicitud.Observaciones,
                Estado = solicitud.Estado,
                MotivoRechazo = solicitud.MotivoRechazo,
                FechaCreacion = solicitud.FechaCreacion
            });

            var solicitudesTask = _coleccion.Find(filtro).Sort(orden).Skip(omitir).Limit(cantidadPorPagina).Project(proyeccion).ToListAsync();
            var totalTask = _coleccion.CountDocumentsAsync(filtro);

            await Task.WhenAll(solicitudesTask, totalTask);

            return new ResultadoPaginado<RespuestaDeSolicitudPyme>(await solicitudesTask, await totalTask, numeroDePagina, cantidadPorPagina);
        }
    }
}
