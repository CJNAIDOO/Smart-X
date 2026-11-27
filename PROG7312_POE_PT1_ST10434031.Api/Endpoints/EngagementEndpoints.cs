using PROG7312_POE_PT1_ST10434031.Data;
using PROG7312_POE_PT1_ST10434031.Models;

namespace PROG7312_POE_PT1_ST10434031.Endpoints;

public static class EngagementEndpoints
{
    //code attribution
    //The minimal API endpoint mapping was adapted from
    //Microsoft Learn - Minimal APIs quick reference
    //https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis
    //Microsoft
    public static void MapEngagementEndpoints(this WebApplication app, InMemoryStore store)
    {
        app.MapPost("/api/engagement/log", (EngagementLogEntry entry) =>
        {
            entry.Timestamp = DateTime.UtcNow;
            store.EngagementLog.Add(entry);
            return Results.Ok(entry);
        });

        app.MapGet("/api/engagement/log", () =>
            store.EngagementLog.OrderByDescending(l => l.Timestamp).Take(20));
    }
}