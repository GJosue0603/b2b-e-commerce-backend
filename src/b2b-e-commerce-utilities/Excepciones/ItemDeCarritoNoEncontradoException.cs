namespace b2b_e_commerce_utilities.Excepciones
{
    public class ItemDeCarritoNoEncontradoException : Exception
    {
        public ItemDeCarritoNoEncontradoException() : base("El producto no está en el carrito.")
        {

        }

        public ItemDeCarritoNoEncontradoException(string mensaje) : base(mensaje)
        {

        }
    }
}
