using PROG7312_POE_PT1_ST10434031.Models;
using PROG7312_POE_PT1_ST10434031.Services;
using PROG7312_POE_PT1_ST10434031.Data;

namespace PROG7312_POE_PT1_ST10434031.Endpoints
{
    //code attribution
    //The minimal API endpoint mapping was adapted from
    //Microsoft Learn - Minimal APIs quick reference
    //https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis
    //Microsoft
    public static class ActivityEndpoints
    {
        private static readonly string[] ValidKinds = { "search", "command", "undo", "alert" };

        public static void MapActivityEndpoints(this WebApplication app)
        {
            // Record one user action
            app.MapPost("/api/activity", (ActivityRequest request, ActivityLog log) =>
            {
                string kind = (request.Kind ?? "").Trim().ToLowerInvariant();

                if (!ValidKinds.Contains(kind))
                {
                    return Results.BadRequest(new { message = "Kind must be search, command, undo or alert." });
                }

                if (kind == "search" && (request.Term ?? "").Trim().Length < 2)
                {
                    return Results.BadRequest(new { message = "A search needs a term of at least 2 characters." });
                }

                if (kind != "search" && string.IsNullOrWhiteSpace(request.DeviceId))
                {
                    return Results.BadRequest(new { message = "DeviceId is required for this kind of activity." });
                }

                if ((kind == "command" || kind == "undo") && string.IsNullOrWhiteSpace(request.CommandType))
                {
                    return Results.BadRequest(new { message = "CommandType is required for commands and undos." });
                }

                var activity = new ActivityEvent();
                activity.Kind = kind;
                activity.Term = (request.Term ?? "").Trim();
                activity.DeviceId = (request.DeviceId ?? "").Trim();
                activity.DeviceName = (request.DeviceName ?? "").Trim();
                activity.CommandType = (request.CommandType ?? "").Trim();
                activity.At = DateTime.UtcNow;

                log.Record(activity);
                return Results.Ok(new { recorded = true });
            });

            // Recent activity, newest first
            app.MapGet("/api/activity", (ActivityLog log, int? take) =>
            {
                int count = take.HasValue && take.Value > 0 ? Math.Min(take.Value, 200) : 50;
                List<ActivityEvent> recent = log.Snapshot()
                    .OrderByDescending(e => e.At)
                    .Take(count)
                    .ToList();
                return Results.Ok(recent);
            });

            // Wipe the history (used to demonstrate the engine from a clean start)
            app.MapDelete("/api/activity", (ActivityLog log) =>
            {
                log.Clear();
                return Results.Ok(new { cleared = true });
            });

            // Suggestions and insights. search = what is typed now; alerts = comma-separated MACs currently in error.
            app.MapGet("/api/predictions", (ActivityLog log, StreamState state, string? search, string? alerts) =>
            {
                var active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (!string.IsNullOrWhiteSpace(alerts))
                {
                    foreach (string mac in alerts.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        active.Add(mac);
                    }
                }

                PredictionResult result = PredictiveEngine.Analyse(log.Snapshot(), search, active, state.SnapshotDevices(), DateTime.UtcNow);
                return Results.Ok(result);
            });
        }
    }
}