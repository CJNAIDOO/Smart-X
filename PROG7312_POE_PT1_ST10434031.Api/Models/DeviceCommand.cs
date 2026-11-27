namespace PROG7312_POE_PT1_ST10434031.Models
{
    // One operator command. Stores the device's previous state so Undo can restore it.
    public class DeviceCommand
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public string DeviceId { get; set; } = "";
        public CommandType Type { get; set; }
        public DateTime IssuedAt { get; set; } = DateTime.UtcNow;
        public string Description { get; set; } = "";
        public bool Undone { get; set; }

        public DeviceStatus PreviousStatus { get; set; }
        public bool PreviousPoweredOn { get; set; }
    }
}