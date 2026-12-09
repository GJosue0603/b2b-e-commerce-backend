using b2b_e_commerce_models;
using b2b_e_commerce_models.Enum;
using b2b_e_commerce_repository;
using b2b_e_commerce_utilities;
using b2b_e_commerce_utilities.Excepciones;

namespace b2b_e_commerce_bll
{
    public interface IServicioDeCategorias
    {
        Task<Categoria?> ObtenerCategoriaPorId(string id);
        Task<ResultadoPaginado<RespuestaDeCategoria>> ObtenerListaDeCategorias(bool activo, int numeroDePagina, int cantidadPorPagina, string? usuarioId);
        Task<Categoria> InsertarCategoria(SolicitudDeCategoria solicitud, string usuarioId);
        Task<Categoria?> ModificarCategoria(string id, SolicitudDeCategoria solicitud, string usuarioId);
        Task<ResultadoDeDesactivarCategoria> DesactivarCategoria(string id, string usuarioId);
    }
    public class ServicioDeCategorias : IServicioDeCategorias
    {
        private readonly IRepositorioDeCategorias _repositorioDeCategorias;
        private readonly IServicioDeValidacionDeUsuarios _servicioDeValidacionDeUsuarios;
        public ServicioDeCategorias(IRepositorioDeCategorias repositorioDeCategorias, IServicioDeValidacionDeUsuarios servicioDeValidacionDeUsuarios)
        {
            _repositorioDeCategorias = repositorioDeCategorias ?? throw new ArgumentNullException(nameof(repositorioDeCategorias));
            _servicioDeValidacionDeUsuarios = servicioDeValidacionDeUsuarios ?? throw new ArgumentNullException(nameof(servicioDeValidacionDeUsuarios));
        }

        public async Task<Categoria?> ObtenerCategoriaPorId(string id)
        {
            return await _repositorioDeCategorias.ObtenerCategoriaPorId(id);
        }

        public async Task<ResultadoPaginado<RespuestaDeCategoria>> ObtenerListaDeCategorias(bool activo, int numeroDePagina, int cantidadPorPagina, string? usuarioId)
        {
            if (!activo)
            {
                await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId ?? throw new CredencialesInvalidasException(), Constantes.ADMINISTRADOR);
            }

            return await _repositorioDeCategorias.ObtenerListaDeCategorias(activo, numeroDePagina, cantidadPorPagina);
        }

        public async Task<Categoria> InsertarCategoria(SolicitudDeCategoria solicitud, string usuarioId)
        {
            var usuario = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId, Constantes.ADMINISTRADOR);

            var nombre = UtilidadesTexto.NormalizarTexto(solicitud.Nombre);

            if (string.IsNullOrWhiteSpace(nombre))
            {
                throw new CategoriaInvalidaException();
            }

            var fechaActual = DateTime.UtcNow;

            var categoria = new Categoria
            {
                Nombre = nombre,
                Descripcion = UtilidadesTexto.NormalizarTexto(solicitud.Descripcion),
                Activo = true,
                CreadoPor = new Colaborador
                {
                    Id = usuario.Id,
                    Nombre = usuario.Nombre,
                    Rol = usuario.Rol
                },
                FechaCreacion = fechaActual,
                FechaModificacion = fechaActual
            };
            return await _repositorioDeCategorias.InsertarCategoria(categoria);
        }

        public async Task<Categoria?> ModificarCategoria(string id, SolicitudDeCategoria solicitud, string usuarioId)
        {
            var usuario = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId, Constantes.ADMINISTRADOR);

            var nombre = UtilidadesTexto.NormalizarTexto(solicitud.Nombre);

            if (string.IsNullOrWhiteSpace(nombre))
            {
                throw new CategoriaInvalidaException();
            }

            var categoria = new Categoria
            {
                Nombre = nombre,
                Descripcion = UtilidadesTexto.NormalizarTexto(solicitud.Descripcion),
                ModificadoPor = new Colaborador
                {
                    Id = usuario.Id,
                    Nombre = usuario.Nombre,
                    Rol = usuario.Rol
                },
                FechaModificacion = DateTime.UtcNow
            };
            return await _repositorioDeCategorias.ModificarCategoria(id, categoria);
        }

        public async Task<ResultadoDeDesactivarCategoria> DesactivarCategoria(string id, string usuarioId)
        {
            var usuario = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId, Constantes.ADMINISTRADOR);

            var modificador = new Colaborador
            {
                Id = usuario.Id,
                Nombre = usuario.Nombre,
                Rol = usuario.Rol
            };

            var categoria = await _repositorioDeCategorias.DesactivarCategoria(id, modificador);

            if (categoria != null)
            {
                return ResultadoDeDesactivarCategoria.Desactivada;
            }

            var categoriaExistente = await _repositorioDeCategorias.ObtenerCategoriaPorId(id);

            return categoriaExistente == null
                ? ResultadoDeDesactivarCategoria.NoEncontrada
                : ResultadoDeDesactivarCategoria.YaInactiva;
        }
    }
}
