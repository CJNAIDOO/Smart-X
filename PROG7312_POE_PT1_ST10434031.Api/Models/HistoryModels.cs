namespace PROG7312_POE_PT1_ST10434031.Models
{
    // Key for the history tree.
    // Two readings can share a timestamp,
    // so a running sequence number breaks ties and every key stays unique while still sorting by time.
    public readonly struct HistoryKey : IComparable<HistoryKey>
    {
        public DateTime At { get; }
        public long Sequence { get; }

        public HistoryKey(DateTime at, long sequence)
        {
            At = at;
            Sequence = sequence;
        }

        public int CompareTo(HistoryKey other)
        {
            int byTime = At.CompareTo(other.At);
            return byTime != 0 ? byTime : Sequence.CompareTo(other.Sequence);
        }

        // Range bounds that include every reading
        public static HistoryKey StartOf(DateTime at)
        {
            return new HistoryKey(at, long.MinValue);
        }

        public static HistoryKey EndOf(DateTime at)
        {
            return new HistoryKey(at, long.MaxValue);
        }
    }

    // One stored telemetry reading
    public class HistoricalReading
    {
        public DateTime Timestamp { get; set; }
        public string DeviceId { get; set; } = "";
        public string Metric { get; set; } = "";
        public double Value { get; set; }
        public string Unit { get; set; } = "";
        public bool IsCritical { get; set; }
    }

    // What /api/history/{mac} returns: the readings plus proof of how much work the tree did
    public class HistoryQueryResult
    {
        public string DeviceId { get; set; } = "";
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public int MatchCount { get; set; }          // readings in the range
        public int ReturnedCount { get; set; }       // readings sent back (evenly sampled if over the limit)
        public int TreeSize { get; set; }            // readings stored for this device
        public int TreeHeight { get; set; }
        public int NodesVisited { get; set; }
        public double ElapsedMicroseconds { get; set; }
        public List<HistoricalReading> Readings { get; set; } = new List<HistoricalReading>();
    }

    public class HistorySummary
    {
        public string DeviceId { get; set; } = "";
        public int Count { get; set; }
        public int Height { get; set; }
        public DateTime? First { get; set; }
        public DateTime? Last { get; set; }
    }

    public class HistoryBenchmarkResult
    {
        public int Size { get; set; }
        public int Queries { get; set; }
        public int TreeHeight { get; set; }
        public double AvgNodesVisited { get; set; }
        public double AvgTreeMicroseconds { get; set; }
        public double AvgListScanMicroseconds { get; set; }
        public double Speedup { get; set; }
    }
}