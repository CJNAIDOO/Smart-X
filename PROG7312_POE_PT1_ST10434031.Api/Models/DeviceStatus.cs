using System.Text.Json.Serialization;

namespace PROG7312_POE_PT1_ST10434031.Models
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum DeviceStatus
    {
        Online,
        Error,
        Disconnected
    }
}