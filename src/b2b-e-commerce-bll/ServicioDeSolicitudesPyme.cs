using Amazon.S3;
using Amazon.S3.Model;
using b2b_e_commerce_models;
using b2b_e_commerce_utilities;
using b2b_e_commerce_models.Enum;
using b2b_e_commerce_repository;
using b2b_e_commerce_utilities.Excepciones;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace b2b_e_commerce_bll
{
    public interface IServicioDeSolicitudesPyme
    {
        Task<RespuestaDeCreacionDeSolicitudPyme> CrearSolicitud(string usuarioId, string nombreEmpresa, string identificacionEmpresa, string? observaciones, Stream constancia);
        Task<ResultadoPaginado<RespuestaDeSolicitudPyme>> ObtenerSolicitudes(string usuarioId, EstadoSolicitudPyme? estado, int numeroDePagina, int cantidadPorPagina, bool mias);
        Task<RespuestaDeSolicitudPyme> ObtenerSolicitud(string usuarioId, string solicitudId);
        Task<Stream> DescargarConstancia(string usuarioId, string solicitudId);
        Task<RespuestaDeSolicitudPyme> ResolverSolicitud(string usuarioId, string solicitudId, SolicitudDeResolucionPyme resolucion);
    }

    public class ServicioDeSolicitudesPyme : IServicioDeSolicitudesPyme
    {
        private const int MESES_VIGENCIA_ACREDITACION_PYME = 6;
        private readonly IRepositorioDeSolicitudesPyme _repositorioDeSolicitudesPyme;
        private readonly IRepositorioDeAcreditacionesPyme _repositorioDeAcreditacionesPyme;
        private readonly IServicioDeValidacionDeUsuarios _servicioDeValidacionDeUsuarios;
        private readonly IMongoClient _mongoClient;
        private readonly IRepositorioDeUsuarios _usuarios;
        private readonly IAmazonS3 _s3;
        private readonly IConfiguration _configuracion;
        private readonly ILogger<ServicioDeSolicitudesPyme> _logger;

        public ServicioDeSolicitudesPyme(IRepositorioDeUsuarios usuarios, IRepositorioDeSolicitudesPyme repositorioDeSolicitudesPyme, IRepositorioDeAcreditacionesPyme repositorioDeAcreditacionesPyme, IServicioDeValidacionDeUsuarios servicioDeValidacionDeUsuarios, IMongoClient mongoClient, IAmazonS3 s3, IConfiguration configuracion, ILogger<ServicioDeSolicitudesPyme> logger)
        {
            _repositorioDeSolicitudesPyme = repositorioDeSolicitudesPyme;
            _repositorioDeAcreditacionesPyme = repositorioDeAcreditacionesPyme;
            _servicioDeValidacionDeUsuarios = servicioDeValidacionDeUsuarios;
            _mongoClient = mongoClient;
            _usuarios = usuarios;
            _s3 = s3;
            _configuracion = configuracion;
            _logger = logger;
        }

        public async Task<RespuestaDeCreacionDeSolicitudPyme> CrearSolicitud(string usuarioId, string nombreEmpresa, string identificacionEmpresa, string? observaciones, Stream constancia)
        {
            var usuario = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId, Constantes.COMPRADOR);
            if (string.IsNullOrWhiteSpace(nombreEmpresa) || string.IsNullOrWhiteSpace(identificacionEmpresa))
            {
                throw new SolicitudPymeInvalidaException("El nombre y la identificación de la empresa son obligatorios.");
            }

            if (!constancia.CanSeek || constancia.Length < 5)
            {
                throw new SolicitudPymeInvalidaException("La constancia debe ser un archivo PDF.");
            }

            if (constancia.Length > Constantes.MAXIMO_BYTES_CONSTANCIA_PYME)
            {
                throw new ConstanciaPymeDemasiadoGrandeException();
            }

            constancia.Position = 0;
            var encabezado = new byte[5];
            await constancia.ReadExactlyAsync(encabezado);
            if (!encabezado.AsSpan().SequenceEqual("%PDF-"u8))
            {
                throw new SolicitudPymeInvalidaException("La constancia debe ser un archivo PDF.");
            }

            constancia.Position = 0;
            var solicitudPendiente = await _repositorioDeSolicitudesPyme.ObtenerSolicitudPendientePorUsuario(usuario.Id);
            if (solicitudPendiente != null)
            {
                throw new SolicitudPymePendienteException();
            }

            await ValidarQueNoTengaAcreditacionVigente(usuario.Id, DateTime.UtcNow);

            var bucket = ObtenerBucketDeDocumentos();

            var solicitudId = ObjectId.GenerateNewId().ToString();
            var fecha = DateTime.UtcNow;
            var solicitud = new SolicitudPyme
            {
                Id = solicitudId,
                UsuarioId = usuario.Id,
                Usuario = MapeadorDeUsuarios.ARespuestaDeUsuario(usuario),
                NombreEmpresa = nombreEmpresa.Trim(),
                IdentificacionEmpresa = identificacionEmpresa.Trim(),
                Observaciones = string.IsNullOrWhiteSpace(observaciones) ? null : observaciones.Trim(),
                ClaveConstancia = $"solicitudes/{solicitudId}.pdf",
                FechaCreacion = fecha,
                FechaModificacion = fecha,
                CreadoPor = new Colaborador { Id = usuario.Id, Nombre = usuario.Nombre, Rol = usuario.Rol }
            };

            var carga = new PutObjectRequest
            {
                BucketName = bucket,
                Key = solicitud.ClaveConstancia,
                ContentType = "application/pdf",
                InputStream = constancia,
                AutoCloseStream = false
            };

            try
            {
                await _s3.PutObjectAsync(carga);
            }
            catch
            {
                await LimpiarConstancia(bucket, solicitud.ClaveConstancia, solicitudId);
                throw;
            }

            try
            {
                using var sesion = await _mongoClient.StartSessionAsync();
                await sesion.WithTransactionAsync(async (sesionActiva, _) =>
                {
                    // La inserción reclama el índice único de pendientes antes de comprobar la vigencia.
                    await _repositorioDeSolicitudesPyme.InsertarSolicitud(solicitud, sesionActiva);
                    await ValidarQueNoTengaAcreditacionVigente(solicitud.UsuarioId, DateTime.UtcNow, sesionActiva);
                    return true;
                });
            }
            catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
            {
                await LimpiarConstancia(bucket, solicitud.ClaveConstancia, solicitudId);
                throw new SolicitudPymePendienteException();
            }
            catch (AcreditacionPymeVigenteException)
            {
                await LimpiarConstancia(bucket, solicitud.ClaveConstancia, solicitudId);
                throw;
            }
            catch
            {
                // La escritura puede haberse confirmado aunque MongoDB no haya devuelto respuesta.
                _logger.LogWarning("Resultado incierto al registrar la solicitud PYME {SolicitudId}. Se conserva su constancia.", solicitudId);
                throw;
            }

            return new RespuestaDeCreacionDeSolicitudPyme { Id = solicitudId, Estado = solicitud.Estado, FechaCreacion = solicitud.FechaCreacion };
        }

        public async Task<ResultadoPaginado<RespuestaDeSolicitudPyme>> ObtenerSolicitudes(string usuarioId, EstadoSolicitudPyme? estado, int numeroDePagina, int cantidadPorPagina, bool mias)
        {
            var usuario = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);
            if (usuario.Rol != Constantes.ADMINISTRADOR && (!mias || usuario.Rol != Constantes.COMPRADOR))
            {
                throw new AccesoDenegadoException();
            }

            if (numeroDePagina < 1 || cantidadPorPagina < 1 || cantidadPorPagina > 100 || ((long)numeroDePagina - 1) * cantidadPorPagina > int.MaxValue)
            {
                throw new SolicitudPymeInvalidaException("La paginación debe indicar una página válida y entre 1 y 100 solicitudes por página.");
            }

            if (estado.HasValue && !Enum.IsDefined(estado.Value))
            {
                throw new SolicitudPymeInvalidaException("El estado de solicitud PYME no es válido.");
            }

            var titularId = mias ? usuario.Id : null;
            var resultado = await _repositorioDeSolicitudesPyme.ObtenerSolicitudes(estado, numeroDePagina, cantidadPorPagina, titularId);
            return resultado;
        }

        public async Task<RespuestaDeSolicitudPyme> ObtenerSolicitud(string usuarioId, string solicitudId)
        {
            var solicitud = await ObtenerSolicitudAutorizada(usuarioId, solicitudId);
            return ConstruirRespuesta(solicitud);
        }

        private static RespuestaDeSolicitudPyme ConstruirRespuesta(SolicitudPyme solicitud)
        {
            return new RespuestaDeSolicitudPyme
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
            };
        }

        public async Task<Stream> DescargarConstancia(string usuarioId, string solicitudId)
        {
            var solicitud = await ObtenerSolicitudAutorizada(usuarioId, solicitudId);
            var bucket = ObtenerBucketDeDocumentos();
            try
            {
                var respuesta = await _s3.GetObjectAsync(bucket, solicitud.ClaveConstancia);
                // El resultado HTTP cierra el flujo de S3 al terminar la descarga.
                return respuesta.ResponseStream;
            }
            catch (AmazonS3Exception ex) when (ex.ErrorCode is "NoSuchKey" or "NotFound")
            {
                throw new SolicitudPymeNoEncontradaException("No se encontró la constancia PYME.");
            }
        }

        public async Task<RespuestaDeSolicitudPyme> ResolverSolicitud(string usuarioId, string solicitudId, SolicitudDeResolucionPyme resolucion)
        {
            ValidarIdDeSolicitud(solicitudId);
            var usuario = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId, Constantes.ADMINISTRADOR);
            var estado = resolucion.Estado switch
            {
                DecisionDeSolicitudPyme.Aprobada => EstadoSolicitudPyme.Aprobada,
                DecisionDeSolicitudPyme.Rechazada => EstadoSolicitudPyme.Rechazada,
                _ => throw new SolicitudPymeInvalidaException("La resolución debe ser Aprobada o Rechazada.")
            };
            var motivoRechazo = estado == EstadoSolicitudPyme.Rechazada ? resolucion.MotivoRechazo?.Trim() : null;
            if (estado == EstadoSolicitudPyme.Rechazada && string.IsNullOrWhiteSpace(motivoRechazo))
            {
                throw new SolicitudPymeInvalidaException("El motivo de rechazo es obligatorio.");
            }

            var administrador = new Colaborador { Id = usuario.Id, Nombre = usuario.Nombre, Rol = usuario.Rol };
            var fechaUtc = DateTime.UtcNow;
            var actualizada = estado == EstadoSolicitudPyme.Aprobada
                ? await AprobarSolicitud(solicitudId, administrador, fechaUtc)
                : await _repositorioDeSolicitudesPyme.ResolverSolicitudPendiente(solicitudId, estado, motivoRechazo, administrador, fechaUtc);

            if (actualizada != null)
            {
                return ConstruirRespuesta(actualizada);
            }

            var existente = await _repositorioDeSolicitudesPyme.ObtenerSolicitudPorId(solicitudId);
            if (existente == null)
            {
                throw new SolicitudPymeNoEncontradaException();
            }

            throw new SolicitudPymeResueltaException();
        }

        private async Task<SolicitudPyme?> AprobarSolicitud(string solicitudId, Colaborador administrador, DateTime fechaUtc)
        {
            using var sesion = await _mongoClient.StartSessionAsync();
            return await sesion.WithTransactionAsync(async (sesionActiva, _) =>
            {
                var solicitud = await _repositorioDeSolicitudesPyme.ResolverSolicitudPendiente(solicitudId, EstadoSolicitudPyme.Aprobada, null, administrador, fechaUtc, sesionActiva);
                if (solicitud == null)
                {
                    return null;
                }

                if (solicitud.Usuario == null && await _usuarios.ObtenerUsuarioPorId(solicitud.UsuarioId) is { } titular)
                    solicitud.Usuario = MapeadorDeUsuarios.ARespuestaDeUsuario(titular);

                var inicioDeVigencia = solicitud.FechaModificacion;
                await ValidarQueNoTengaAcreditacionVigente(solicitud.UsuarioId, inicioDeVigencia, sesionActiva);

                var acreditacion = new AcreditacionPyme
                {
                    SolicitudId = solicitudId,
                    UsuarioId = solicitud.UsuarioId,
                    Usuario = solicitud.Usuario,
                    NombreEmpresa = solicitud.NombreEmpresa,
                    IdentificacionEmpresa = solicitud.IdentificacionEmpresa,
                    FechaInicioVigencia = inicioDeVigencia,
                    FechaFinVigencia = inicioDeVigencia.AddMonths(MESES_VIGENCIA_ACREDITACION_PYME),
                    FechaCreacion = inicioDeVigencia,
                    CreadoPor = administrador,
                    FechaModificacion = inicioDeVigencia
                };
                await _repositorioDeAcreditacionesPyme.InsertarAcreditacion(acreditacion, sesionActiva);
                return solicitud;
            });
        }

        private async Task ValidarQueNoTengaAcreditacionVigente(string usuarioId, DateTime fechaUtc, IClientSessionHandle? sesion = null)
        {
            var acreditacion = await _repositorioDeAcreditacionesPyme.ObtenerAcreditacionVigente(usuarioId, fechaUtc, sesion);
            if (acreditacion != null)
            {
                throw new AcreditacionPymeVigenteException();
            }
        }

        private async Task<SolicitudPyme> ObtenerSolicitudAutorizada(string usuarioId, string solicitudId)
        {
            ValidarIdDeSolicitud(solicitudId);
            var usuario = await _servicioDeValidacionDeUsuarios.ValidarUsuario(usuarioId);
            if (usuario.Rol is not (Constantes.COMPRADOR or Constantes.ADMINISTRADOR))
            {
                throw new AccesoDenegadoException();
            }

            var titularId = usuario.Rol == Constantes.COMPRADOR ? usuario.Id : null;
            var solicitud = await _repositorioDeSolicitudesPyme.ObtenerSolicitudPorId(solicitudId, titularId);
            if (solicitud == null)
            {
                throw new SolicitudPymeNoEncontradaException();
            }

            return solicitud;
        }

        private static void ValidarIdDeSolicitud(string solicitudId)
        {
            if (!ObjectId.TryParse(solicitudId, out _))
            {
                throw new SolicitudPymeInvalidaException("El identificador de la solicitud PYME no es válido.");
            }
        }

        private string ObtenerBucketDeDocumentos()
        {
            var bucket = _configuracion["AWS:S3:BucketDocumentosPyme"];
            if (string.IsNullOrWhiteSpace(bucket) || string.Equals(bucket, _configuracion["AWS:S3:BucketImagenesProductos"], StringComparison.Ordinal))
            {
                throw new InvalidOperationException("El bucket de documentos PYME debe estar configurado y ser independiente del bucket de imágenes.");
            }

            return bucket;
        }

        private async Task LimpiarConstancia(string bucket, string clave, string solicitudId)
        {
            try
            {
                await _s3.DeleteObjectAsync(bucket, clave);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("No se pudo limpiar la constancia de la solicitud PYME {SolicitudId}. Tipo de error: {TipoExcepcion}.", solicitudId, ex.GetType().Name);
            }
        }
    }
}
