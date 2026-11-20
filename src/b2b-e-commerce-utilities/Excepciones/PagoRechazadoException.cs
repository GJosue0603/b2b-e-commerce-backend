namespace b2b_e_commerce_utilities.Excepciones
{
    public class PagoRechazadoException : Exception
    {
        public PagoRechazadoException() : base("El pago fue rechazado. Tu carrito se conservó para que lo intentes nuevamente.")
        {

        }

        public PagoRechazadoException(string mensaje) : base(mensaje)
        {

        }
    }
}
