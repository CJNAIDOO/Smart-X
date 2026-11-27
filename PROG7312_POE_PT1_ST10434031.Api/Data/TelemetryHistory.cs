using System.Diagnostics;
using PROG7312_POE_PT1_ST10434031.Models;
using PROG7312_POE_PT1_ST10434031.Structures;

namespace PROG7312_POE_PT1_ST10434031.Data;

// Long-term telemetry history: one AVL tree per device, keyed by timestamp.
// Dictionary  - MAC -> that device's tree
// AvlTree     - readings in time order
// The Part 2 SortedDictionary timeline only keeps the last 500 events for the live feed;
// this keeps everything, so "all moisture readings between 14:00 and 16:00 for Node A" never needs a scan of the whole history.
public class TelemetryHistory
{
    private const double SoilMoistureCritical = 25;   // same thresholds as IngestEndpoints
    private const double PowerDrawCritical = 850;

    private readonly Dictionary<string, AvlTree<HistoryKey, HistoricalReading>> trees =
        new Dictionary<string, AvlTree<HistoryKey, HistoricalReading>>(StringComparer.OrdinalIgnoreCase);

    private readonly object sync = new object();
    private long sequence;

    public void Add(HistoricalReading reading)
    {
        lock (sync)
        {
            if (!trees.TryGetValue(reading.DeviceId, out AvlTree<HistoryKey, HistoricalReading>? tree))
            {
                tree = new AvlTree<HistoryKey, HistoricalReading>();
                trees[reading.DeviceId] = tree;
            }

            sequence++;
            tree.Insert(new HistoryKey(reading.Timestamp, sequence), reading);
        }
    }

    // Readings for one device between from and to (inclusive).
    // If more than maxReturned match, an evenly spaced sample is returned so a chart still spans the whole range
    // MatchCount always reports the true number.
    public HistoryQueryResult Query(string mac, DateTime from, DateTime to, int maxReturned)
    {
        var result = new HistoryQueryResult { DeviceId = mac, From = from, To = to };
        var matches = new List<HistoricalReading>();

        lock (sync)
        {
            if (!trees.TryGetValue(mac, out AvlTree<HistoryKey, HistoricalReading>? tree))
            {
                return result;
            }

            //code attribution
            //High-resolution timing with Stopwatch was adapted from
            //Microsoft Learn - Stopwatch Class
            //https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.stopwatch
            //Microsoft
            long started = Stopwatch.GetTimestamp();
            result.NodesVisited = tree.RangeQuery(HistoryKey.StartOf(from), HistoryKey.EndOf(to), matches);
            result.ElapsedMicroseconds = Math.Round(Stopwatch.GetElapsedTime(started).TotalMicroseconds, 1);

            result.TreeSize = tree.Count;
            result.TreeHeight = tree.Height;
        }

        result.MatchCount = matches.Count;
        result.Readings = Sample(matches, maxReturned);
        result.ReturnedCount = result.Readings.Count;
        return result;
    }

    public HistorySummary Summary(string mac)
    {
        var summary = new HistorySummary { DeviceId = mac };

        lock (sync)
        {
            if (trees.TryGetValue(mac, out AvlTree<HistoryKey, HistoricalReading>? tree))
            {
                summary.Count = tree.Count;
                summary.Height = tree.Height;

                if (tree.TryGetMin(out HistoricalReading first)) summary.First = first.Timestamp;
                if (tree.TryGetMax(out HistoricalReading last)) summary.Last = last.Timestamp;
            }
        }

        return summary;
    }

    private static List<HistoricalReading> Sample(List<HistoricalReading> matches, int max)
    {
        if (max <= 0 || matches.Count <= max)
        {
            return matches;
        }

        var sampled = new List<HistoricalReading>(max);
        double step = (double)(matches.Count - 1) / (max - 1);

        for (int i = 0; i < max; i++)
        {
            sampled.Add(matches[(int)Math.Round(i * step)]);
        }

        return sampled;
    }

    // Seeding

    // Fills every sensor with 'days' of history at one reading per 'interval', ending now.
    // Values follow a realistic daily pattern per category (irrigation cycles, pump load), with occasional out-of-range readings so range queries find real anomalies.
    // A fixed seed per MAC makes the data identical on every run (repeatable demos).
    public void Seed(IEnumerable<Sensor> sensors, int days, TimeSpan interval)
    {
        DateTime end = DateTime.UtcNow;
        DateTime start = end.AddDays(-days);

        foreach (Sensor sensor in sensors)
        {
            var random = new Random(StableSeed(sensor.MacAddress));

            for (DateTime at = start; at <= end; at = at.Add(interval))
            {
                Add(Generate(sensor, at, random));
            }
        }
    }

    private static HistoricalReading Generate(Sensor sensor, DateTime at, Random random)
    {
        var reading = new HistoricalReading { Timestamp = at, DeviceId = sensor.MacAddress };

        // Irrigation runs at 06:00 and 18:00 local farm time (UTC+2)
        double hour = (at.AddHours(2).TimeOfDay.TotalHours) % 24;
        double hoursSinceWatering = hour >= 18 ? hour - 18 : hour >= 6 ? hour - 6 : hour + 6;

        switch (sensor.Category)
        {
            case SensorCategory.Environmental:
                // Jumps to ~72% when watered, then dries out ~3.6% an hour, with noise
                double moisture = 72 - hoursSinceWatering * 3.6 + (random.NextDouble() - 0.5) * 6;
                if (random.NextDouble() < 0.004) moisture -= 20;   // rare sudden drop (leak / blocked drip)
                reading.Metric = "SoilMoisture";
                reading.Unit = "%";
                reading.Value = Math.Round(Math.Clamp(moisture, 5, 95), 1);
                reading.IsCritical = reading.Value < SoilMoistureCritical;
                break;

            case SensorCategory.Power:
                // Base load, plus the pump while it is irrigating, plus rare spikes
                double watts = 420 + random.Next(-40, 40);
                if (hoursSinceWatering < 0.5) watts += 330;
                if (random.NextDouble() < 0.003) watts += 450;
                reading.Metric = "PowerDraw";
                reading.Unit = "W";
                reading.Value = Math.Round(watts);
                reading.IsCritical = reading.Value > PowerDrawCritical;
                break;

            default:
                // Valve flows for the first 15 minutes of each irrigation cycle (same FlowRate metric the simulator sends)
                reading.Metric = "FlowRate";
                reading.Unit = "L/min";
                reading.Value = hoursSinceWatering < 0.25 ? Math.Round(8 + random.NextDouble() * 6, 1) : 0;
                reading.IsCritical = false;
                break;
        }

        return reading;
    }

    // string.GetHashCode() changes on every run in .NET, so build a stable seed instead
    private static int StableSeed(string text)
    {
        int hash = 17;
        foreach (char c in text)
        {
            hash = unchecked(hash * 31 + c);
        }
        return hash;
    }

    // Benchmark

    // Builds a tree and a plain List with the same 'size' readings
    // then times the same random 2-hour range queries against both. Used for the README performance table.
    public static HistoryBenchmarkResult Benchmark(int size, int queries)
    {
        var tree = new AvlTree<HistoryKey, HistoricalReading>();
        var list = new List<HistoricalReading>(size);
        DateTime start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        for (int i = 0; i < size; i++)
        {
            var reading = new HistoricalReading { Timestamp = start.AddMinutes(i), Value = i };
            tree.Insert(new HistoryKey(reading.Timestamp, i), reading);
            list.Add(reading);
        }

        var random = new Random(7312);
        long treeTicks = 0;
        long listTicks = 0;
        long visitedTotal = 0;
        var found = new List<HistoricalReading>();

        for (int q = 0; q < queries; q++)
        {
            DateTime from = start.AddMinutes(random.Next(0, Math.Max(1, size - 120)));
            DateTime to = from.AddHours(2);

            found.Clear();
            long t0 = Stopwatch.GetTimestamp();
            visitedTotal += tree.RangeQuery(HistoryKey.StartOf(from), HistoryKey.EndOf(to), found);
            treeTicks += Stopwatch.GetTimestamp() - t0;

            found.Clear();
            t0 = Stopwatch.GetTimestamp();
            foreach (HistoricalReading r in list)
            {
                if (r.Timestamp >= from && r.Timestamp <= to)
                {
                    found.Add(r);
                }
            }
            listTicks += Stopwatch.GetTimestamp() - t0;
        }

        double toMicros = 1_000_000.0 / Stopwatch.Frequency;
        double treeAvg = treeTicks * toMicros / queries;
        double listAvg = listTicks * toMicros / queries;

        return new HistoryBenchmarkResult
        {
            Size = size,
            Queries = queries,
            TreeHeight = tree.Height,
            AvgNodesVisited = Math.Round((double)visitedTotal / queries, 1),
            AvgTreeMicroseconds = Math.Round(treeAvg, 2),
            AvgListScanMicroseconds = Math.Round(listAvg, 2),
            Speedup = treeAvg > 0 ? Math.Round(listAvg / treeAvg, 1) : 0
        };
    }
}