namespace b2b_e_commerce_utilities.Excepciones
{
    public class SolicitudPymeNoEncontradaException : Exception
    {
        public SolicitudPymeNoEncontradaException() : base("No se encontró la solicitud PYME.")
        {

        }

        public SolicitudPymeNoEncontradaException(string mensaje) : base(mensaje)
        {

        }
    }
}
