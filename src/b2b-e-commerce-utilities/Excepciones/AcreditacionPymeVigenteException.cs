namespace b2b_e_commerce_utilities.Excepciones
{
    public class AcreditacionPymeVigenteException : Exception
    {
        public AcreditacionPymeVigenteException() : base("El comprador ya tiene una acreditación PYME vigente.")
        {

        }
    }
}
