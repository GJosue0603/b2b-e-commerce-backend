namespace b2b_e_commerce_utilities.Excepciones
{
    public class ServicioDePagosNoDisponibleException : Exception
    {
        public ServicioDePagosNoDisponibleException(string mensaje) : base(mensaje)
        {

        }
    }
}
