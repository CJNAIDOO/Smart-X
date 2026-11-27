using System.Text.Json.Serialization;

namespace PROG7312_POE_PT1_ST10434031.Models
{
    public class Sensor
    {
        //Device MAC address
        public string MacAddress { get; set; } = "";
        //Sensor Name
        public string Name { get; set; } = "";
        //The sub-zone/room this sensor is deployed in
        public string Room { get; set; } = "";
        //The zone this sensor's room belongs to
        public string Zone { get; set; } = "";
        //A specific node ID within that room
        public string Node { get; set; } = "";
        //Sensor Category
        public SensorCategory Category { get; set; }
        //List<T> tracking every file uploaded against this sensor
        public List<AttachmentRecord> Attachments { get; set; } = new();

        //This is server-side proof the Room/Zone strings above were validated against the real tree
        [JsonIgnore]
        //The actual LocationNode this sensor's Room resolved to post-validation
        public LocationNode? ResolvedLocation { get; set; } 
    }
}
