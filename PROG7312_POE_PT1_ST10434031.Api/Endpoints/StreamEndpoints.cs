using PROG7312_POE_PT1_ST10434031.Data;
using PROG7312_POE_PT1_ST10434031.Models;

namespace PROG7312_POE_PT1_ST10434031.Endpoints;

public static class StreamEndpoints
{
    //code attribution
    //The minimal API endpoint mapping was adapted from
    //Microsoft Learn - Minimal APIs quick reference
    //https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis
    //Microsoft
    public static void MapStreamEndpoints(this WebApplication app, StreamState state)
    {
        // Device list with optional search text and status filter.
        app.MapGet("/api/devices", (string? search, DeviceStatus? status) =>
        {
            return Results.Ok(state.GetDevices(search, status));
        });

        app.MapGet("/api/devices/{mac}", (string mac) =>
        {
            Device? device = state.FindDevice(mac);
            return device is null ? Results.NotFound(new { error = "Unknown device: " + mac }) : Results.Ok(device);
        });

        // Most recent processed events, newest first.
        app.MapGet("/api/timeline", (int? take) =>
        {
            int count = Math.Clamp(take ?? 50, 1, 200);
            return Results.Ok(state.GetTimeline(count));
        });

        // Unique devices currently in Error or Disconnected state.
        app.MapGet("/api/errors", () =>
        {
            return Results.Ok(state.GetActiveErrorNodes());
        });

        app.MapGet("/api/stream/stats", () =>
        {
            return Results.Ok(new
            {
                standardQueueDepth = state.StandardQueue.Count,
                criticalQueueDepth = state.TakeCriticalPeak(),   // peak since the last read, so short-lived alerts show
                undoDepth = state.UndoStack.Count,
                totalProcessed = state.TotalProcessed,
                activeErrorNodes = state.GetActiveErrorNodes().Count
            });
        });
    }
}