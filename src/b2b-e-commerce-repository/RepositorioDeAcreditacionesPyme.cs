using b2b_e_commerce_models;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace b2b_e_commerce_repository
{
    public interface IRepositorioDeAcreditacionesPyme
    {
        Task InsertarAcreditacion(AcreditacionPyme acreditacion, IClientSessionHandle sesion);
        Task<AcreditacionPyme?> ObtenerAcreditacionVigente(string usuarioId, DateTime fechaUtc, IClientSessionHandle? sesion = null);
    }

    public class RepositorioDeAcreditacionesPyme : IRepositorioDeAcreditacionesPyme
    {
        private const string NOMBRE_COLECCION = "acreditaciones_pyme";
        private readonly IMongoCollection<AcreditacionPyme> _coleccion;

        public RepositorioDeAcreditacionesPyme(IMongoClient cliente, IConfiguration configuracion)
        {
            ArgumentNullException.ThrowIfNull(cliente);
            var baseDeDatos = configuracion["Mongo:Database"];
            if (string.IsNullOrWhiteSpace(baseDeDatos))
            {
                throw new InvalidOperationException("El nombre de la base de datos de MongoDB no está configurado.");
            }

            _coleccion = cliente.GetDatabase(baseDeDatos).GetCollection<AcreditacionPyme>(NOMBRE_COLECCION);
        }

        public Task InsertarAcreditacion(AcreditacionPyme acreditacion, IClientSessionHandle sesion)
        {
            return _coleccion.InsertOneAsync(sesion, acreditacion);
        }

        public async Task<AcreditacionPyme?> ObtenerAcreditacionVigente(string usuarioId, DateTime fechaUtc, IClientSessionHandle? sesion = null)
        {
            var filtro = Builders<AcreditacionPyme>.Filter.Eq(acreditacion => acreditacion.UsuarioId, usuarioId) & Builders<AcreditacionPyme>.Filter.Lte(acreditacion => acreditacion.FechaInicioVigencia, fechaUtc) & Builders<AcreditacionPyme>.Filter.Gt(acreditacion => acreditacion.FechaFinVigencia, fechaUtc);
            var consulta = sesion == null ? _coleccion.Find(filtro) : _coleccion.Find(sesion, filtro);
            return await consulta.SortByDescending(acreditacion => acreditacion.FechaFinVigencia).FirstOrDefaultAsync();
        }
    }
}
