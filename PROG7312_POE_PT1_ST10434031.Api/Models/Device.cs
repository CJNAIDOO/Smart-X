namespace PROG7312_POE_PT1_ST10434031.Models
{
    // Live runtime view of a sensor. Looked up by MAC in O(1) via a Dictionary.
    public class Device
    {
        public string MacAddress { get; set; } = "";
        public string Name { get; set; } = "";
        public string Zone { get; set; } = "";
        public string Room { get; set; } = "";
        public SensorCategory Category { get; set; }
        public DeviceStatus Status { get; set; } = DeviceStatus.Online;
        public bool IsPoweredOn { get; set; } = true;

        public DateTime? LastSeen { get; set; }
        public string LastMetric { get; set; } = "";
        public double? LastValue { get; set; }
        public string LastUnit { get; set; } = "";
        public int PacketsReceived { get; set; }

        // A copy for the API to return, so JSON serialization never reads a device
        // while the background processor is modifying it.
        public Device Snapshot()
        {
            return (Device)MemberwiseClone();
        }
    }
}