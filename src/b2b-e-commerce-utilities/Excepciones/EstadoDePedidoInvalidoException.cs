namespace b2b_e_commerce_utilities.Excepciones
{
    public class EstadoDePedidoInvalidoException : Exception
    {
        public EstadoDePedidoInvalidoException() : base("El cambio de estado del pedido no es válido.")
        {

        }

        public EstadoDePedidoInvalidoException(string mensaje) : base(mensaje)
        {

        }
    }
}
