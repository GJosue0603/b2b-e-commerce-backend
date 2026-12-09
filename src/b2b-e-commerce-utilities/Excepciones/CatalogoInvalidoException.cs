namespace b2b_e_commerce_utilities.Excepciones
{
    public class CatalogoInvalidoException : Exception
    {
        public CatalogoInvalidoException(string mensaje) : base(mensaje)
        {
        }
    }
}
