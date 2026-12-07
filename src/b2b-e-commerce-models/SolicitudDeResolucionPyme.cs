using System.ComponentModel.DataAnnotations;
using b2b_e_commerce_models.Enum;

namespace b2b_e_commerce_models
{
    public class SolicitudDeResolucionPyme
    {
        [Required]
        public DecisionDeSolicitudPyme? Estado { get; set; }
        public string? MotivoRechazo { get; set; }
    }
}
