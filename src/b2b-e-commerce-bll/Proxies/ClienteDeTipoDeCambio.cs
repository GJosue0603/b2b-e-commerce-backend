using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using b2b_e_commerce_utilities.Excepciones;

namespace b2b_e_commerce_bll.Proxies
{
    public interface IClienteDeTipoDeCambio
    {
        Task<(decimal ColonesPorDolar, string Fecha)> ObtenerTipoDeCambioDeVenta();
    }

    public class ClienteDeTipoDeCambio : IClienteDeTipoDeCambio
    {
        private static readonly TimeZoneInfo _zonaDeCostaRica = TimeZoneInfo.FindSystemTimeZoneById("America/Costa_Rica");
        private readonly HttpClient _clienteHttp;

        public ClienteDeTipoDeCambio(HttpClient clienteHttp)
        {
            _clienteHttp = clienteHttp;
        }

        public async Task<(decimal ColonesPorDolar, string Fecha)> ObtenerTipoDeCambioDeVenta()
        {
            const string mensaje = "No hay un tipo de cambio de venta válido para hoy.";
            JsonElement respuesta;
            try
            {
                respuesta = await _clienteHttp.GetFromJsonAsync<JsonElement>("indicadores/tc/dolar");
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                throw new ServicioDePagosNoDisponibleException(mensaje);
            }

            var hoyEnCostaRica = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _zonaDeCostaRica));
            if (respuesta.ValueKind != JsonValueKind.Object || !respuesta.TryGetProperty("venta", out var venta) || venta.ValueKind != JsonValueKind.Object ||
                !venta.TryGetProperty("fecha", out var fecha) || fecha.ValueKind != JsonValueKind.String || !DateOnly.TryParseExact(fecha.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fechaPublicada) || fechaPublicada != hoyEnCostaRica ||
                !venta.TryGetProperty("valor", out var valor) || valor.ValueKind != JsonValueKind.Number || !valor.TryGetDecimal(out var tasa) || tasa <= 0)
            {
                throw new ServicioDePagosNoDisponibleException(mensaje);
            }

            return (tasa, fechaPublicada.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
    }
}
