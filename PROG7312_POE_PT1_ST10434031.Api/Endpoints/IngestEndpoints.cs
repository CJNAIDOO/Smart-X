using PROG7312_POE_PT1_ST10434031.Data;
using PROG7312_POE_PT1_ST10434031.Models;

namespace PROG7312_POE_PT1_ST10434031.Endpoints;

public static class IngestEndpoints
{
    //code attribution
    //The minimal API endpoint mapping was adapted from
    //Microsoft Learn - Minimal APIs quick reference
    //https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis
    //Microsoft
    private const int MaxStandardBacklog = 5000;

    public static void MapIngestEndpoints(this WebApplication app, StreamState state)
    {
        // Devices POST packets here.
        // The endpoint only validates and queues; the background processor does the real work.
        app.MapPost("/api/ingest", (IncomingPacket packet) =>
        {
            if (string.IsNullOrWhiteSpace(packet.DeviceId) || string.IsNullOrWhiteSpace(packet.Metric))
            {
                return Results.BadRequest(new { error = "DeviceId and Metric are required." });
            }

            if (!double.IsFinite(packet.Value))
            {
                return Results.BadRequest(new { error = "Value must be a finite number." });
            }

            if (state.FindDevice(packet.DeviceId) is null)
            {
                return Results.NotFound(new { error = "Unknown device: " + packet.DeviceId });
            }

            packet.Priority = Math.Clamp(packet.Priority, 1, 10);
            packet.ReceivedAt = DateTime.UtcNow;

            EscalateIfAnomalous(packet);

            if (packet.IsCritical)
            {
                state.EnqueueCritical(packet);
                return Results.Accepted(value: new { queue = "critical", priority = packet.Priority });
            }

            //code attribution
            //Returning 429 Too Many Requests for back-pressure was adapted from
            //MDN Web Docs - 429 Too Many Requests
            //https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Status/429
            //Mozilla contributors

            // Refuse routine traffic if backlog is huge
            if (state.StandardQueue.Count >= MaxStandardBacklog)
            {
                return Results.StatusCode(StatusCodes.Status429TooManyRequests);
            }

            state.StandardQueue.Enqueue(packet);
            return Results.Accepted(value: new { queue = "standard", priority = packet.Priority });
        });
    }

    // Same thresholds as the Part 1 anomaly rules, so an out-of-range reading is always critical.
    private static void EscalateIfAnomalous(IncomingPacket packet)
    {
        bool anomalous = false;

        if (packet.Metric.Equals("SoilMoisture", StringComparison.OrdinalIgnoreCase) && packet.Value < 25)
        {
            anomalous = true;
        }

        if (packet.Metric.Equals("PowerDraw", StringComparison.OrdinalIgnoreCase) && packet.Value > 850)
        {
            anomalous = true;
        }

        if (anomalous && packet.Priority < IncomingPacket.CriticalThreshold)
        {
            packet.Priority = IncomingPacket.CriticalThreshold;
        }
    }
}