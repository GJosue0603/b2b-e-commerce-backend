namespace b2b_e_commerce_utilities.Excepciones
{
    public class ConstanciaPymeDemasiadoGrandeException : Exception
    {
        public ConstanciaPymeDemasiadoGrandeException() : base("La constancia PYME no puede superar los 10 MB.")
        {

        }
    }
}
