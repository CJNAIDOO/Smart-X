namespace PROG7312_POE_PT1_ST10434031.Models;

public class EngagementLogEntry
{
    //Which sensor/device
    public string DeviceId { get; set; } = "";
    //Category of event
    public string EventType { get; set; } = ""; 
    public string Detail { get; set; } = "";    
    public DateTime Timestamp { get; set; }      
}