namespace b2b_e_commerce_models
{
    public class SolicitudDePago
    {
        public string NumeroTarjeta { get; set; }
        public string NombreTitular { get; set; }
        public int MesExpiracion { get; set; }
        public int AnioExpiracion { get; set; }
        public string Cvv { get; set; }
    }
}
