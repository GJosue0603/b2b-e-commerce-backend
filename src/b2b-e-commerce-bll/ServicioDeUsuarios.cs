using b2b_e_commerce_models;
using b2b_e_commerce_repository;
using b2b_e_commerce_utilities;
using b2b_e_commerce_utilities.Excepciones;

namespace b2b_e_commerce_bll
{
    public interface IServicioDeUsuarios
    {
        Task<Usuario> ObtenerUsuarioPorId(string id);
        Task<ResultadoPaginado<RespuestaDeUsuario>> ObtenerListaDeUsuarios(bool? activo = null, int numeroDePagina = 1, int cantidadPorPagina = 25);
        Task<RespuestaDeUsuario> ObtenerPerfil(string usuarioId);
        Task<RespuestaDeUsuario> ActualizarPerfil(string usuarioId, ActualizacionDePerfil perfil);
    }

    public class ServicioDeUsuarios : IServicioDeUsuarios
    {
        private readonly IRepositorioDeUsuarios _repositorioDeUsuarios;
        private readonly IServicioDeValidacionDeUsuarios _servicioDeValidacionDeUsuarios;

        public ServicioDeUsuarios(IRepositorioDeUsuarios repositorioDeUsuarios, IServicioDeValidacionDeUsuarios servicioDeValidacionDeUsuarios)
        {
            _repositorioDeUsuarios = repositorioDeUsuarios ?? throw new ArgumentNullException(nameof(repositorioDeUsuarios));
            _servicioDeValidacionDeUsuarios = servicioDeValidacionDeUsuarios;
        }

        public async Task<RespuestaDeUsuario> ObtenerPerfil(string usuarioId)
        {
            var usuario = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);
            return MapeadorDeUsuarios.ARespuestaDeUsuario(usuario);
        }

        public async Task<RespuestaDeUsuario> ActualizarPerfil(string usuarioId, ActualizacionDePerfil perfil)
        {
            var usuario = await _repositorioDeUsuarios.ActualizarPerfil(usuarioId, perfil);
            if (usuario == null)
            {
                throw new AccesoDenegadoException();
            }

            return MapeadorDeUsuarios.ARespuestaDeUsuario(usuario);
        }

        public async Task<Usuario> ObtenerUsuarioPorId(string id)
        {
            return await _repositorioDeUsuarios.ObtenerUsuarioPorId(id);
        }

        public async Task<ResultadoPaginado<RespuestaDeUsuario>> ObtenerListaDeUsuarios(bool? activo = null, int numeroDePagina = 1, int cantidadPorPagina = 25)
        {
            return await _repositorioDeUsuarios.ObtenerListaDeUsuarios(activo, numeroDePagina, cantidadPorPagina);
        }
    }
}
