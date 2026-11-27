namespace PROG7312_POE_PT1_ST10434031.Models
{
    public class MeshNode
    {
        public string Mac { get; set; } = "";
        public string Name { get; set; } = "";
        public string Kind { get; set; } = "";       // "Gateway", "Relay" or "Sensor"
        public string Zone { get; set; } = "";
        public string Room { get; set; } = "";
        public double X { get; set; }                // metres from the facility's west wall
        public double Y { get; set; }                // metres from the facility's north wall
        public bool IsUp { get; set; }
        public string DownReason { get; set; } = "";
        public int Hops { get; set; } = -1;          // hops to the gateway over working nodes, -1 = cut off
        public string? MstParent { get; set; }       // next hop towards the gateway on the power-efficient tree
    }

    public class MeshLink
    {
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public int Cost { get; set; }
        public int Rssi { get; set; }
        public bool InMst { get; set; }
        public bool Active { get; set; }             // both ends are up
    }

    public class TopologyResult
    {
        public string GatewayMac { get; set; } = "";
        public List<MeshNode> Nodes { get; set; } = new List<MeshNode>();
        public List<MeshLink> Links { get; set; } = new List<MeshLink>();
        public List<string> DownNodes { get; set; } = new List<string>();
        public List<string> CutOffNodes { get; set; } = new List<string>();   // up, but no working path to the gateway
        public List<string> BfsOrder { get; set; } = new List<string>();
        public int ReachableCount { get; set; }
        public int MstCost { get; set; }
        public int AllActiveLinksCost { get; set; }
        public double BfsMicroseconds { get; set; }
        public double MstMicroseconds { get; set; }
        public double DijkstraMicroseconds { get; set; }
    }

    public class RouteResult
    {
        public string Mac { get; set; } = "";
        public string Name { get; set; } = "";
        public bool Found { get; set; }
        public bool IsUp { get; set; }
        public bool Reachable { get; set; }
        public List<string> MstPath { get; set; } = new List<string>();         // power-efficient route, node -> gateway
        public int MstPathCost { get; set; }
        public List<string> FewestHopsPath { get; set; } = new List<string>();  // BFS route, node -> gateway
        public int FewestHopsCost { get; set; }
        public List<string> CheapestPath { get; set; } = new List<string>();    // Dijkstra route, node -> gateway
        public int CheapestPathCost { get; set; }
        public List<string> NormalPath { get; set; } = new List<string>();      // MST route with every node up
        public bool Rerouted { get; set; }
        public List<string> DownOnNormalPath { get; set; } = new List<string>();
        public List<string> DownNeighbours { get; set; } = new List<string>();
        public string Message { get; set; } = "";
    }
}