namespace b2b_e_commerce_utilities.Excepciones
{
    public class CredencialesInvalidasException : Exception
    {
        public CredencialesInvalidasException() : base("Correo o contraseña incorrectos.")
        {

        }

        public CredencialesInvalidasException(string mensaje) : base(mensaje)
        {

        }
    }
}
