using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using b2b_e_commerce_models;
using Microsoft.Extensions.Configuration;

namespace b2b_e_commerce_bll.Proxies
{
    public interface IClienteDePayPal
    {
        Task<OrdenDePayPal> CrearOrden(string referencia, decimal montoUsd, Guid idDeSolicitud);
        Task<OrdenDePayPal> ObtenerOrden(string ordenId);
        Task<OrdenDePayPal> CapturarOrden(string ordenId, Guid idDeSolicitud);
    }

    public class ClienteDePayPal : IClienteDePayPal
    {
        private const string RUTA_ORDENES = "v2/checkout/orders";
        private readonly HttpClient _clienteHttp;
        private readonly string _clientId;
        private readonly string _clientSecret;
        private readonly string _urlDeRetorno;
        private readonly string _urlDeCancelacion;

        public ClienteDePayPal(HttpClient clienteHttp, IConfiguration configuracion)
        {
            _clienteHttp = clienteHttp;
            _clientId = ObtenerCredencial(configuracion, "PayPal:ClientId");
            _clientSecret = ObtenerCredencial(configuracion, "PayPal:ClientSecret");
            _urlDeRetorno = ObtenerUrl(configuracion, "PayPal:ReturnUrl");
            _urlDeCancelacion = ObtenerUrl(configuracion, "PayPal:CancelUrl");
        }

        public async Task<OrdenDePayPal> CrearOrden(string referencia, decimal montoUsd, Guid idDeSolicitud)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(referencia);
            if (montoUsd <= 0 || decimal.Round(montoUsd, 2) != montoUsd)
            {
                throw new ArgumentOutOfRangeException(nameof(montoUsd), "PayPal requiere un importe positivo en USD con hasta dos decimales.");
            }

            using var solicitud = new HttpRequestMessage(HttpMethod.Post, RUTA_ORDENES);
            solicitud.Content = JsonContent.Create(new
            {
                intent = "CAPTURE",
                purchase_units = new[]
                {
                    new
                    {
                        reference_id = referencia,
                        amount = new { currency_code = "USD", value = montoUsd.ToString("0.00", CultureInfo.InvariantCulture) }
                    }
                },
                payment_source = new
                {
                    paypal = new
                    {
                        experience_context = new { return_url = _urlDeRetorno, cancel_url = _urlDeCancelacion }
                    }
                }
            });
            AgregarIdempotencia(solicitud, idDeSolicitud);
            return await EnviarOrden(solicitud);
        }

        public async Task<OrdenDePayPal> ObtenerOrden(string ordenId)
        {
            using var solicitud = new HttpRequestMessage(HttpMethod.Get, ObtenerRutaDeOrden(ordenId));
            return await EnviarOrden(solicitud);
        }

        public async Task<OrdenDePayPal> CapturarOrden(string ordenId, Guid idDeSolicitud)
        {
            using var solicitud = new HttpRequestMessage(HttpMethod.Post, $"{ObtenerRutaDeOrden(ordenId)}/capture");
            solicitud.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            AgregarIdempotencia(solicitud, idDeSolicitud);
            return await EnviarOrden(solicitud);
        }

        private async Task<OrdenDePayPal> EnviarOrden(HttpRequestMessage solicitud)
        {
            var token = await ObtenerToken();
            solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var respuesta = await _clienteHttp.SendAsync(solicitud);
            ValidarRespuesta(respuesta);
            var orden = await respuesta.Content.ReadFromJsonAsync<OrdenDePayPal>();
            if (orden == null || string.IsNullOrWhiteSpace(orden.Id) || string.IsNullOrWhiteSpace(orden.Estado))
            {
                throw new HttpRequestException("PayPal Sandbox no devolvió una orden válida.");
            }

            return orden;
        }

        private async Task<string> ObtenerToken()
        {
            using var solicitud = new HttpRequestMessage(HttpMethod.Post, "v1/oauth2/token");
            var credenciales = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_clientId}:{_clientSecret}"));
            solicitud.Headers.Authorization = new AuthenticationHeaderValue("Basic", credenciales);
            solicitud.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "client_credentials" });

            using var respuesta = await _clienteHttp.SendAsync(solicitud);
            ValidarRespuesta(respuesta);
            var contenido = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
            if (contenido.ValueKind != JsonValueKind.Object || !contenido.TryGetProperty("access_token", out var valor) || valor.ValueKind != JsonValueKind.String || valor.GetString() is not { Length: > 0 } token)
            {
                throw new HttpRequestException("PayPal Sandbox no devolvió un token de acceso válido.");
            }

            return token;
        }

        private static string ObtenerCredencial(IConfiguration configuracion, string clave)
        {
            var valor = configuracion[clave];
            if (string.IsNullOrWhiteSpace(valor) || valor.StartsWith("__", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Configura {clave} para usar PayPal Sandbox.");
            }

            return valor;
        }

        private static string ObtenerUrl(IConfiguration configuracion, string clave)
        {
            if (!Uri.TryCreate(configuracion[clave], UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps || string.IsNullOrEmpty(url.Host))
            {
                throw new InvalidOperationException($"Configura {clave} con una URL HTTPS válida para usar PayPal Sandbox.");
            }

            return url.AbsoluteUri;
        }

        private static string ObtenerRutaDeOrden(string ordenId)
        {
            if (string.IsNullOrWhiteSpace(ordenId) || !ordenId.All(char.IsAsciiLetterOrDigit))
            {
                throw new ArgumentException("El identificador de la orden PayPal no es válido.", nameof(ordenId));
            }

            return $"{RUTA_ORDENES}/{ordenId}";
        }

        private static void AgregarIdempotencia(HttpRequestMessage solicitud, Guid idDeSolicitud)
        {
            if (idDeSolicitud == Guid.Empty)
            {
                throw new ArgumentException("La operación requiere un identificador de idempotencia.", nameof(idDeSolicitud));
            }

            solicitud.Headers.Add("PayPal-Request-Id", idDeSolicitud.ToString());
            solicitud.Headers.Add("Prefer", "return=representation");
        }

        private static void ValidarRespuesta(HttpResponseMessage respuesta)
        {
            if (!respuesta.IsSuccessStatusCode)
            {
                throw new HttpRequestException("PayPal Sandbox rechazó la solicitud.", null, respuesta.StatusCode);
            }
        }
    }
}
