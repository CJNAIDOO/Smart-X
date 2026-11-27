using System;

namespace PROG7312_POE_PT1_ST10434031.Wpf.Models
{
    // A managed IoT device as returned by GET /api/devices.
    public class DeviceDto
    {
        public string MacAddress { get; set; } = "";
        public string Name { get; set; } = "";
        public string Zone { get; set; } = "";
        public string Room { get; set; } = "";
        public int Category { get; set; }                 // API sends a number (0, 1, 2)
        public string Status { get; set; } = "Online";    // Online / Error / Disconnected
        public bool IsPoweredOn { get; set; }
        public DateTime? LastSeen { get; set; }           // null until the first packet
        public string LastMetric { get; set; } = "";
        public double? LastValue { get; set; }            // null until the first packet
        public string LastUnit { get; set; } = "";
        public int PacketsReceived { get; set; }

        // ----- Display helpers (bound from XAML) -----

        public string StatusLabel
        {
            get
            {
                if (!IsPoweredOn) return "⏻ Off";
                if (Status == "Error") return "▲ Error";
                if (Status == "Disconnected") return "○ Disconnected";
                return "● Online";
            }
        }

        public string LastReading
        {
            get
            {
                if (string.IsNullOrEmpty(LastMetric) || !LastValue.HasValue)
                {
                    return "No data yet";
                }
                return LastMetric + " " + LastValue.Value.ToString("0.#") + " " + LastUnit;
            }
        }

        public string LastSeenText
        {
            get
            {
                if (!LastSeen.HasValue) return "-";
                return LastSeen.Value.ToLocalTime().ToString("HH:mm:ss");
            }
        }
    }

    // One entry of the command history (the undo stack source).
    public class DeviceCommandDto
    {
        public object? Id { get; set; }                   // object: tolerant of Guid or number
        public string DeviceId { get; set; } = "";
        public string Type { get; set; } = "";            // Reboot / TurnOn / TurnOff
        public DateTime IssuedAt { get; set; }
        public string Description { get; set; } = "";
        public bool Undone { get; set; }
        public string PreviousStatus { get; set; } = "";
        public bool PreviousPoweredOn { get; set; }
        public bool IsNextUndo { get; set; }              // set by the view, not by the API

        public string Summary
        {
            get
            {
                if (Undone) return Description + " (undone)";
                return Description;
            }
        }

        public string TimeText
        {
            get { return IssuedAt.ToLocalTime().ToString("HH:mm:ss"); }
        }
    }

    // Result of POST /api/devices/{mac}/command and POST /api/commands/undo.
    public class CommandResultDto
    {
        public bool Success { get; set; }
        public bool NotFound { get; set; }
        public string Message { get; set; } = "";
        public DeviceCommandDto? Command { get; set; }
    }

    // GET /api/stream/stats. Field names match the API's JSON exactly.
    public class StreamStatsDto
    {
        public int StandardQueueDepth { get; set; }
        public int CriticalQueueDepth { get; set; }
        public int UndoDepth { get; set; }
        public int TotalProcessed { get; set; }
        public int ActiveErrorNodes { get; set; }
    }

    // One recommended action from GET /api/predictions.
    public class SuggestionDto
    {
        public string Title { get; set; } = "";
        public string Reason { get; set; } = "";
        public string Kind { get; set; } = "";            // "search" or "command"
        public string Term { get; set; } = "";
        public string DeviceId { get; set; } = "";
        public string CommandType { get; set; } = "";
        public double Confidence { get; set; }
        public int Support { get; set; }
        public double Score { get; set; }

        public string Evidence
        {
            get { return "Seen " + Support + "x  |  " + Math.Round(Confidence * 100) + "% confidence"; }
        }
    }

    // One observation about the user's habits.
    public class InsightDto
    {
        public string Title { get; set; } = "";
        public string Detail { get; set; } = "";
    }

    public class PredictionResultDto
    {
        public int EventCount { get; set; }
        public List<SuggestionDto> Suggestions { get; set; } = new List<SuggestionDto>();
        public List<InsightDto> Insights { get; set; } = new List<InsightDto>();
    }

    // One processed packet from GET /api/timeline (the SortedDictionary, newest first).
    public class TimelineEventDto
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

        public string TimeText
        {
            get { return Timestamp.ToLocalTime().ToString("HH:mm:ss"); }
        }

        public string Headline
        {
            get { return (IsCritical ? "▲ " : "") + DeviceName; }
        }

        public string Detail
        {
            get
            {
                return Metric + " " + Value.ToString("0.#") + " " + Unit + "  |  priority " + Priority;
            }
        }
    }
}