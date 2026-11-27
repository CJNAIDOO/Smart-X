using System.Globalization;
using PROG7312_POE_PT1_ST10434031.Data;
using PROG7312_POE_PT1_ST10434031.Models;

namespace PROG7312_POE_PT1_ST10434031.Endpoints;

//code attribution
//The minimal API endpoint mapping was adapted from
//Microsoft Learn - Minimal APIs quick reference
//https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis
//Microsoft
public static class HistoryEndpoints
{
    private const int DefaultMaxReturned = 500;

    public static void MapHistoryEndpoints(this WebApplication app, StreamState state, TelemetryHistory history)
    {
        // Range query: GET /api/history/{mac}?from=2026-11-12T12:00:00Z&to=2026-11-12T14:00:00Z&max=500
        // from/to default to the last 2 hours. Times are ISO 8601. Without a Z they are treated as UTC.
        app.MapGet("/api/history/{mac}", (string mac, string? from, string? to, int? max) =>
        {
            if (state.FindDevice(mac) is null)
            {
                return Results.NotFound(new { error = "Unknown device: " + mac });
            }

            DateTime end = DateTime.UtcNow;
            DateTime start = end.AddHours(-2);

            if (!string.IsNullOrWhiteSpace(to) && !TryParseUtc(to, out end))
            {
                return Results.BadRequest(new { error = "'to' must be an ISO 8601 date/time." });
            }

            if (!string.IsNullOrWhiteSpace(from) && !TryParseUtc(from, out start))
            {
                return Results.BadRequest(new { error = "'from' must be an ISO 8601 date/time." });
            }

            if (start > end)
            {
                return Results.BadRequest(new { error = "'from' must be before 'to'." });
            }

            int limit = Math.Clamp(max ?? DefaultMaxReturned, 2, 5000);
            HistoryQueryResult result = history.Query(mac, start, end, limit);
            return Results.Ok(result);
        });

        // How much history a device has (size, height, first and last timestamps)
        app.MapGet("/api/history/{mac}/summary", (string mac) =>
        {
            if (state.FindDevice(mac) is null)
            {
                return Results.NotFound(new { error = "Unknown device: " + mac });
            }

            return Results.Ok(history.Summary(mac));
        });

        // AVL range query vs. a linear List scan on the same data: GET /api/history-benchmark?size=100000
        app.MapGet("/api/history-benchmark", (int? size, int? queries) =>
        {
            int n = Math.Clamp(size ?? 100_000, 1_000, 1_000_000);
            int q = Math.Clamp(queries ?? 200, 10, 2_000);
            return Results.Ok(TelemetryHistory.Benchmark(n, q));
        });
    }

    //code attribution
    //Parsing ISO 8601 strings to UTC with DateTimeStyles was adapted from
    //Microsoft Learn - DateTime.TryParse Method
    //https://learn.microsoft.com/en-us/dotnet/api/system.datetime.tryparse
    //Microsoft
    private static bool TryParseUtc(string text, out DateTime value)
    {
        return DateTime.TryParse(text, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out value);
    }
}