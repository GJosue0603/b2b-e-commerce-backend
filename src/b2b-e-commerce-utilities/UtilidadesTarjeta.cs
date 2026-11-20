using b2b_e_commerce_models;

namespace b2b_e_commerce_utilities
{
    public static class UtilidadesTarjeta
    {
        public static string? ObtenerErrorDeTarjeta(SolicitudDePago solicitud, DateTime fechaActual)
        {
            if (string.IsNullOrWhiteSpace(solicitud.NombreTitular))
            {
                return "El nombre del titular es requerido.";
            }

            var numero = NormalizarNumero(solicitud.NumeroTarjeta ?? "");

            if (numero.Length < 13 || numero.Length > 19 || !numero.All(char.IsAsciiDigit) || !CumpleLuhn(numero))
            {
                return "El número de tarjeta no es válido.";
            }

            if (solicitud.MesExpiracion < 1 || solicitud.MesExpiracion > 12 || solicitud.AnioExpiracion < 2000 || solicitud.AnioExpiracion > 2100)
            {
                return "La fecha de expiración no es válida.";
            }

            if (new DateTime(solicitud.AnioExpiracion, solicitud.MesExpiracion, 1).AddMonths(1) <= fechaActual)
            {
                return "La tarjeta está vencida.";
            }

            if (solicitud.Cvv == null || solicitud.Cvv.Length < 3 || solicitud.Cvv.Length > 4 || !solicitud.Cvv.All(char.IsAsciiDigit))
            {
                return "El CVV no es válido.";
            }

            return null;
        }

        public static string NormalizarNumero(string numeroTarjeta)
        {
            return numeroTarjeta.Replace(" ", "").Replace("-", "");
        }

        private static bool CumpleLuhn(string numero)
        {
            var suma = 0;
            var duplicar = false;

            for (var i = numero.Length - 1; i >= 0; i--)
            {
                var digito = numero[i] - '0';

                if (duplicar)
                {
                    digito *= 2;
                    if (digito > 9) digito -= 9;
                }

                suma += digito;
                duplicar = !duplicar;
            }

            return suma % 10 == 0;
        }
    }
}
