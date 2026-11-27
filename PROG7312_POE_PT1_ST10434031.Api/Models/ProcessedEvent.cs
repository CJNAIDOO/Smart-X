namespace PROG7312_POE_PT1_ST10434031.Models
{
    // A packet after the processor has handled it. These form the timeline.
    public class ProcessedEvent
    {
        public DateTime Timestamp { get; set; }
        public string DeviceId { get; set; } = "";
        public string DeviceName { get; set; } = "";
        public string Metric { get; set; } = "";
        public double Value { get; set; }
        public string Unit { get; set; } = "";
        public int Priority { get; set; }
        public bool IsCritical { get; set; }
        public string Message { get; set; } = "";
    }
}