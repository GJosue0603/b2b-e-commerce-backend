namespace b2b_e_commerce_utilities.Excepciones
{
    public class AccesoDenegadoException : Exception
    {
        public AccesoDenegadoException() : base("Usuario no autorizado o inactivo.")
        {

        }

        public AccesoDenegadoException(string mensaje) : base(mensaje)
        {

        }
    }
}
