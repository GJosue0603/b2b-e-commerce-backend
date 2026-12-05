namespace b2b_e_commerce_utilities.Excepciones
{
    public class CategoriaInvalidaException : Exception
    {
        public CategoriaInvalidaException() : base("El nombre de la categoría es requerido.")
        {

        }

        public CategoriaInvalidaException(string mensaje) : base(mensaje)
        {

        }
    }
}
