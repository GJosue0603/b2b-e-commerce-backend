using b2b_e_commerce_models;
using b2b_e_commerce_repository;
using b2b_e_commerce_utilities.Excepciones;

namespace b2b_e_commerce_bll
{
    public interface IServicioDeValidacionDeUsuarios
    {
        Task<Usuario> ValidarUsuario(string usuarioId, string? rolRequerido = null);
    }

    public class ServicioDeValidacionDeUsuarios : IServicioDeValidacionDeUsuarios
    {
        private readonly IRepositorioDeUsuarios _repositorioDeUsuarios;

        public ServicioDeValidacionDeUsuarios(IRepositorioDeUsuarios repositorioDeUsuarios)
        {
            _repositorioDeUsuarios = repositorioDeUsuarios ?? throw new ArgumentNullException(nameof(repositorioDeUsuarios));
        }

        public async Task<Usuario> ValidarUsuario(string usuarioId, string? rolRequerido = null)
        {
            var usuario = await _repositorioDeUsuarios.ObtenerUsuarioPorId(usuarioId);

            if (usuario == null || !usuario.Activo || (rolRequerido != null && usuario.Rol != rolRequerido))
            {
                throw new AccesoDenegadoException();
            }

            return usuario;
        }
    }
}
