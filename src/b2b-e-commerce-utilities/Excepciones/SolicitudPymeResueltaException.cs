namespace b2b_e_commerce_utilities.Excepciones
{
    public class SolicitudPymeResueltaException : Exception
    {
        public SolicitudPymeResueltaException() : base("La solicitud PYME ya fue resuelta.")
        {

        }
    }
}
