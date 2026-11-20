namespace b2b_e_commerce_utilities.Excepciones
{
    public class PedidoNoEncontradoException : Exception
    {
        public PedidoNoEncontradoException() : base("El pedido no existe.")
        {

        }

        public PedidoNoEncontradoException(string mensaje) : base(mensaje)
        {

        }
    }
}
