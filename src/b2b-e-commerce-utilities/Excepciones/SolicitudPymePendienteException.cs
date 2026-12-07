namespace b2b_e_commerce_utilities.Excepciones
{
    public class SolicitudPymePendienteException : Exception
    {
        public SolicitudPymePendienteException() : base("Ya tienes una solicitud PYME pendiente.")
        {

        }
    }
}
