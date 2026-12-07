using System.Text.Json.Serialization;

namespace b2b_e_commerce_models.Enum
{
    [JsonConverter(typeof(JsonStringEnumConverter<EstadoSolicitudPyme>))]
    public enum EstadoSolicitudPyme
    {
        Pendiente,
        Aprobada,
        Rechazada
    }
}
