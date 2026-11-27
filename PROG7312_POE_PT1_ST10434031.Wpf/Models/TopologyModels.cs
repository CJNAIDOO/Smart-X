namespace PROG7312_POE_PT1_ST10434031.Wpf.Models
{
    // Mirrors of the API's Part 3 models (System.Text.Json matches names case-insensitively)

    public class MeshNodeDto
    {
        public string Mac { get; set; } = "";
        public string Name { get; set; } = "";
        public string Kind { get; set; } = "";       // Gateway, Relay or Sensor
        public string Zone { get; set; } = "";
        public string Room { get; set; } = "";
        public double X { get; set; }
        public double Y { get; set; }
        public bool IsUp { get; set; }
        public string DownReason { get; set; } = "";
        public int Hops { get; set; }
        public string? MstParent { get; set; }
    }

    public class MeshLinkDto
    {
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public int Cost { get; set; }
        public int Rssi { get; set; }
        public bool InMst { get; set; }
        public bool Active { get; set; }
    }

    public class TopologyDto
    {
        public string GatewayMac { get; set; } = "";
        public List<MeshNodeDto> Nodes { get; set; } = new List<MeshNodeDto>();
        public List<MeshLinkDto> Links { get; set; } = new List<MeshLinkDto>();
        public List<string> DownNodes { get; set; } = new List<string>();
        public List<string> CutOffNodes { get; set; } = new List<string>();
        public List<string> BfsOrder { get; set; } = new List<string>();
        public int ReachableCount { get; set; }
        public int MstCost { get; set; }
        public int AllActiveLinksCost { get; set; }
        public double BfsMicroseconds { get; set; }
        public double MstMicroseconds { get; set; }
        public double DijkstraMicroseconds { get; set; }
    }

    public class RouteDto
    {
        public string Mac { get; set; } = "";
        public string Name { get; set; } = "";
        public bool Found { get; set; }
        public bool IsUp { get; set; }
        public bool Reachable { get; set; }
        public List<string> MstPath { get; set; } = new List<string>();
        public int MstPathCost { get; set; }
        public List<string> FewestHopsPath { get; set; } = new List<string>();
        public int FewestHopsCost { get; set; }
        public List<string> CheapestPath { get; set; } = new List<string>();
        public int CheapestPathCost { get; set; }
        public List<string> NormalPath { get; set; } = new List<string>();
        public bool Rerouted { get; set; }
        public List<string> DownOnNormalPath { get; set; } = new List<string>();
        public List<string> DownNeighbours { get; set; } = new List<string>();
        public string Message { get; set; } = "";
    }

    public class HistoricalReadingDto
    {
        public DateTime Timestamp { get; set; }
        public string DeviceId { get; set; } = "";
        public string Metric { get; set; } = "";
        public double Value { get; set; }
        public string Unit { get; set; } = "";
        public bool IsCritical { get; set; }

        // Display helpers for the history list
        public string LocalTime
        {
            get { return Timestamp.ToLocalTime().ToString("ddd dd MMM  HH:mm:ss"); }
        }

        public string ValueText
        {
            get { return Value + " " + Unit; }
        }

        public string Flag
        {
            get { return IsCritical ? "CRITICAL" : ""; }
        }
    }

    public class HistoryQueryDto
    {
        public string DeviceId { get; set; } = "";
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public int MatchCount { get; set; }
        public int ReturnedCount { get; set; }
        public int TreeSize { get; set; }
        public int TreeHeight { get; set; }
        public int NodesVisited { get; set; }
        public double ElapsedMicroseconds { get; set; }
        public List<HistoricalReadingDto> Readings { get; set; } = new List<HistoricalReadingDto>();
    }

    // One step of a route, shown in the route list
    public class RouteHopRow
    {
        public string Step { get; set; } = "";
        public string Name { get; set; } = "";
        public string Mac { get; set; } = "";
    }
}