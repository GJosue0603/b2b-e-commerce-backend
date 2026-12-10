using b2b_e_commerce_utilities.Excepciones;
using Microsoft.AspNetCore.Diagnostics;

namespace b2b_e_commerce_api;

public sealed class ManejadorDeExcepciones(ILogger<ManejadorDeExcepciones> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext contexto, Exception excepcion, CancellationToken cancellationToken)
    {
        var estado = excepcion switch
        {
            CatalogoInvalidoException => StatusCodes.Status400BadRequest,
            ConflictoDeCatalogoException => StatusCodes.Status409Conflict,
            CarritoInvalidoException or CategoriaInvalidaException or CodigoVerificacionExpiradoException or CodigoVerificacionInvalidoException or CodigoVerificacionNoExpiradoException or SolicitudPymeInvalidaException => StatusCodes.Status400BadRequest,
            CredencialesInvalidasException => StatusCodes.Status401Unauthorized,
            AccesoDenegadoException => StatusCodes.Status403Forbidden,
            ProductoNoEncontradoException or ImagenDeProductoNoEncontradaException or RegistroPendienteNoEncontradoException or ItemDeCarritoNoEncontradoException or SolicitudPymeNoEncontradaException => StatusCodes.Status404NotFound,
            ExistenciasInsuficientesException or CorreoDuplicadoException or ConflictoDeCarritoException or SolicitudPymePendienteException or SolicitudPymeResueltaException or AcreditacionPymeVigenteException => StatusCodes.Status409Conflict,
            ConstanciaPymeDemasiadoGrandeException or BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } => StatusCodes.Status413PayloadTooLarge,
            LimiteIntentosExcedidoException => StatusCodes.Status429TooManyRequests,
            ServicioDePagosNoDisponibleException => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };

        var mensaje = excepcion is BadHttpRequestException ? "La solicitud supera el tamaño permitido." : excepcion.Message;
        if (estado == StatusCodes.Status500InternalServerError)
        {
            logger.LogError("Error de tipo {TipoExcepcion} en la solicitud {SolicitudId}.", excepcion.GetType().Name, contexto.TraceIdentifier);
            mensaje = "Ocurrió un error interno al procesar la solicitud.";
        }

        contexto.Response.StatusCode = estado;
        await contexto.Response.WriteAsJsonAsync(mensaje, cancellationToken);
        return true;
    }
}
