using PROG7312_POE_PT1_ST10434031.Data;
using PROG7312_POE_PT1_ST10434031.Models;
using System.Text.RegularExpressions;
using PROG7312_POE_PT1_ST10434031.Structures;

namespace PROG7312_POE_PT1_ST10434031.Endpoints;

public static class SensorEndpoints
{
    //code attribution
    //The minimal API endpoint mapping was adapted from
    //Microsoft Learn - Minimal APIs quick reference
    //https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis
    //Microsoft

    //Matches standard colon-separated MAC address format, e.g. 24:6F:28:AA:01:01.
    private static readonly Regex MacAddressPattern = new(@"^([0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}$");

    public static void MapSensorEndpoints(this WebApplication app, InMemoryStore store)
    {
        app.MapGet("/api/sensors", () => store.Sensors);

        app.MapPost("/api/sensors", (Sensor sensor) =>
        {
            if (string.IsNullOrWhiteSpace(sensor.MacAddress) || string.IsNullOrWhiteSpace(sensor.Node))
                return Results.BadRequest("MAC address and Node are required.");

            if (!MacAddressPattern.IsMatch(sensor.MacAddress))
                return Results.BadRequest("MAC address must be in the format XX:XX:XX:XX:XX:XX (hex pairs).");

            if (store.Sensors.Any(s => s.MacAddress.Equals(sensor.MacAddress, StringComparison.OrdinalIgnoreCase)))
                return Results.Conflict("A sensor with that MAC address is already registered.");

            LocationNode? resolved = store.ResolveAndValidate(sensor.Room, sensor.Zone);
            if (resolved is null)
                return Results.BadRequest($"'{sensor.Room}' is not validly configured within zone '{sensor.Zone}'.");

            sensor.ResolvedLocation = resolved;
            store.Sensors.Add(sensor);
            store.HistoryBatches[sensor.MacAddress] = new SensorBatchHistory();

            return Results.Ok(new { Sensor = sensor, FullPath = resolved.GetFullPath() });
        });

        app.MapPost("/api/sensors/{mac}/batch", (string mac) =>
        {
            if (!store.HistoryBatches.ContainsKey(mac))
                return Results.NotFound("Sensor not registered.");

            int sampleCount = Random.Shared.Next(3, 8);
            float[] batch = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
                batch[i] = MathF.Round(18f + Random.Shared.NextSingle() * 10f, 1);

            store.HistoryBatches[mac].Add(batch);
            return Results.Ok(new { Mac = mac, BatchSize = sampleCount, Readings = batch });
        });

        //Returns the jagged array itself: float[][] serialises as an array of arrays, same shape as before
        app.MapGet("/api/sensors/{mac}/history", (string mac) =>
            store.HistoryBatches.TryGetValue(mac, out var batches) ? Results.Ok(batches.ToJaggedArray()) : Results.NotFound());

        //Rectangular float[,] summary (min / average / max per batch). JSON has no 2-D array type,
        //so each row is sent as a small object.
        app.MapGet("/api/sensors/{mac}/history/summary", (string mac) =>
        {
            if (!store.HistoryBatches.TryGetValue(mac, out var batches))
                return Results.NotFound();

            float[,] summary = batches.Summary();
            var rows = new List<object>();
            for (int row = 0; row < summary.GetLength(0); row++)
            {
                rows.Add(new
                {
                    Batch = row + 1,
                    Min = summary[row, SensorBatchHistory.MinColumn],
                    Average = summary[row, SensorBatchHistory.AverageColumn],
                    Max = summary[row, SensorBatchHistory.MaxColumn]
                });
            }

            return Results.Ok(new { Mac = mac, batches.BatchCount, batches.ReadingCount, Rows = rows });
        });

        //Recursively validates the whole facility hierarchy (cycles, depth, duplicate codes, broken links)
        app.MapGet("/api/locations/validate", () =>
        {
            List<string> problems = store.Root.Validate();
            return Results.Ok(new
            {
                Valid = problems.Count == 0,
                Problems = problems,
                Nodes = store.Root.CountNodes(),
                Depth = store.Root.Depth(),
                MaxDepth = LocationNode.MaxDepth
            });
        });
    }
}