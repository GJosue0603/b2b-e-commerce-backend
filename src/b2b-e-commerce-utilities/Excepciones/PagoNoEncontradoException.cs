namespace b2b_e_commerce_utilities.Excepciones
{
    public class PagoNoEncontradoException : Exception
    {
        public PagoNoEncontradoException() : base("El pago no existe.")
        {

        }

        public PagoNoEncontradoException(string mensaje) : base(mensaje)
        {

        }
    }
}
