namespace b2b_e_commerce_utilities.Excepciones
{
    public class ImagenDeProductoNoEncontradaException : Exception
    {
        public ImagenDeProductoNoEncontradaException() : base("La imagen no existe o no está disponible para este producto.")
        {
        }
    }
}
