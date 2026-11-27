//Mirrors the API's current DTOs so the WPF client can deserialize responses correctly. Kept in sync manually since WPF and the API are separate projects.
using System.Text.Json.Serialization;

namespace PROG7312_POE_PT1_ST10434031.Wpf;

/*
    Represents one row of telemetry as displayed in the Live Telemetry
    grid. The API returns a mix of float/int/bool packets in one array,
    so on the client side Value is read loosely as a JsonElement and only
    converted to a display string when actually needed.
*/
public class TelemetryRow
{
    public string DeviceId { get; set; } = "";
    public string Metric { get; set; } = "";
    public System.Text.Json.JsonElement Value { get; set; }
    public string Unit { get; set; } = "";
    public bool IsAnomaly { get; set; }

    // Converts the loosely-typed Value into a clean string for the grid,
    // regardless of whether the underlying type to avoid the grid showing raw JSON syntax.
    public string DisplayValue => Value.ValueKind switch
    {
        System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False => Value.GetBoolean().ToString(),
        System.Text.Json.JsonValueKind.Number => Value.GetDouble().ToString("0.0"),
        _ => Value.ToString()
    };

    // Human-readable status label bound to the grid's Status column.
    public string StatusText => IsAnomaly ? "⚠ ANOMALY" : "Normal";
}

// Mirrors the API's SensorCategory enum for IngestionView.xaml.cs to work correctly.
public enum SensorCategory { Environmental, Power, Actuator }

public class Sensor
{
    public string MacAddress { get; set; } = "";
    public string Name { get; set; } = "";
    public string Room { get; set; } = "";
    public string Zone { get; set; } = "";
    public string Node { get; set; } = "";
    public SensorCategory Category { get; set; }
    public List<AttachmentRecord> Attachments { get; set; } = new();
}

// One uploaded evidence file's metadata, as tracked server-side.
public class AttachmentRecord
{
    public string OriginalName { get; set; } = "";
    public string SavedName { get; set; } = "";
    public DateTime UploadedAt { get; set; }
}

// Result of GET /api/power/aggregate -  returned here for display
public class PowerAggregateResult
{
    public int Meter1 { get; set; }
    public int Meter2 { get; set; }
    public int Meter3 { get; set; }
    public int Delta { get; set; }
    public bool Meter1DrawsMore { get; set; }
}

// One entry in the Engagement Activity Feed 
public class EngagementLogEntry
{
    public string DeviceId { get; set; } = "";
    public string EventType { get; set; } = "";
    public string Detail { get; set; } = "";
    public DateTime Timestamp { get; set; }
}