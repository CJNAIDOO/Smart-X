namespace PROG7312_POE_PT1_ST10434031.Models
{
    // What a device (real or simulated) POSTs to /api/ingest.
    public class IncomingPacket
    {
        public string DeviceId { get; set; } = "";
        public string Metric { get; set; } = "";
        public double Value { get; set; }
        public string Unit { get; set; } = "";

        // 1 = routine. 8 or higher counts as critical and uses the priority queue.
        public int Priority { get; set; } = 1;

        public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;

        public const int CriticalThreshold = 8;

        public bool IsCritical
        {
            get
            {
                return Priority >= CriticalThreshold;
            }
        }
    }
}