namespace PROG7312_POE_PT1_ST10434031.Models
{
    // Outcome of running or undoing a command, so endpoints can map it to 200/404/409.
    public class CommandResult
    {
        public bool Success { get; set; }
        public bool NotFound { get; set; }
        public string Message { get; set; } = "";
        public DeviceCommand? Command { get; set; }
    }
}