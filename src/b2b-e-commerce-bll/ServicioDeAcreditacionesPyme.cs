using b2b_e_commerce_models;
using b2b_e_commerce_repository;

namespace b2b_e_commerce_bll
{
    public interface IServicioDeAcreditacionesPyme
    {
        Task<bool> TieneAcreditacionVigente(string? usuarioId);
    }

    public class ServicioDeAcreditacionesPyme : IServicioDeAcreditacionesPyme
    {
        private readonly IRepositorioDeAcreditacionesPyme _repositorioDeAcreditacionesPyme;
        private readonly IServicioDeValidacionDeUsuarios _servicioDeValidacionDeUsuarios;

        public ServicioDeAcreditacionesPyme(IRepositorioDeAcreditacionesPyme repositorioDeAcreditacionesPyme, IServicioDeValidacionDeUsuarios servicioDeValidacionDeUsuarios)
        {
            _repositorioDeAcreditacionesPyme = repositorioDeAcreditacionesPyme;
            _servicioDeValidacionDeUsuarios = servicioDeValidacionDeUsuarios;
        }

        public async Task<bool> TieneAcreditacionVigente(string? usuarioId)
        {
            if (string.IsNullOrWhiteSpace(usuarioId))
            {
                return false;
            }

            var usuario = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);
            if (usuario.Rol != Constantes.COMPRADOR)
            {
                return false;
            }

            var acreditacion = await _repositorioDeAcreditacionesPyme.ObtenerAcreditacionVigente(usuario.Id, DateTime.UtcNow);
            return acreditacion != null;
        }
    }
}
