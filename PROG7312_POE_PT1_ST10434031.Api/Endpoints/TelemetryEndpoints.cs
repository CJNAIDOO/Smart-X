using PROG7312_POE_PT1_ST10434031.Data;

namespace PROG7312_POE_PT1_ST10434031.Endpoints;

public static class TelemetryEndpoints
{
    //code attribution
    //The minimal API endpoint mapping was adapted from
    //Microsoft Learn - Minimal APIs quick reference
    //https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis
    //Microsoft
    public static void MapTelemetryEndpoints(this WebApplication app, InMemoryStore store)
    {
        //TelemetryPacket<T> wraps float / int / bool data types without boxing.
        app.MapGet("/api/telemetry", () => store.GenerateTelemetry());
    }
}