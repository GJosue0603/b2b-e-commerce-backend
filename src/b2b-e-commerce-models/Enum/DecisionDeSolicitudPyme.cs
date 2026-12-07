using System.Text.Json.Serialization;

namespace b2b_e_commerce_models.Enum
{
    [JsonConverter(typeof(JsonStringEnumConverter<DecisionDeSolicitudPyme>))]
    public enum DecisionDeSolicitudPyme
    {
        Aprobada,
        Rechazada
    }
}
