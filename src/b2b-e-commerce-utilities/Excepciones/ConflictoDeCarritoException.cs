namespace b2b_e_commerce_utilities.Excepciones
{
    public class ConflictoDeCarritoException : Exception
    {
        public ConflictoDeCarritoException() : base("La operación produjo un conflicto en el carrito.")
        {

        }

        public ConflictoDeCarritoException(string mensaje) : base(mensaje)
        {

        }
    }
}
