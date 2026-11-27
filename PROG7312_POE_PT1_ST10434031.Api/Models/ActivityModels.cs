namespace PROG7312_POE_PT1_ST10434031.Models
{
    // One logged user action. Kind is: search, command, undo or alert.
    public class ActivityEvent
    {
        public string Kind { get; set; } = "";
        public string Term { get; set; } = "";           // search text (kind = search)
        public string DeviceId { get; set; } = "";       // MAC address
        public string DeviceName { get; set; } = "";
        public string CommandType { get; set; } = "";    // Reboot / TurnOn / TurnOff
        public DateTime At { get; set; }                 // UTC
    }

    // Body of POST /api/activity.
    public class ActivityRequest
    {
        public string Kind { get; set; } = "";
        public string Term { get; set; } = "";
        public string DeviceId { get; set; } = "";
        public string DeviceName { get; set; } = "";
        public string CommandType { get; set; } = "";
    }

    // A one-click action the engine recommends
    public class Suggestion
    {
        public string Title { get; set; } = "";
        public string Reason { get; set; } = "";
        public string Kind { get; set; } = "";           // "search" or "command"
        public string Term { get; set; } = "";
        public string DeviceId { get; set; } = "";
        public string CommandType { get; set; } = "";
        public double Confidence { get; set; }           // 0 - 1
        public int Support { get; set; }                 // how many times the pattern was seen
        public double Score { get; set; }                // ranking only
    }

    // A read-only observation about the user's habits.
    public class Insight
    {
        public string Title { get; set; } = "";
        public string Detail { get; set; } = "";
    }

    public class PredictionResult
    {
        public int EventCount { get; set; }
        public int HiddenCount { get; set; }             // learned commands hidden because the device can't accept them now
        public List<Suggestion> Suggestions { get; set; } = new List<Suggestion>();
        public List<Insight> Insights { get; set; } = new List<Insight>();
    }
}