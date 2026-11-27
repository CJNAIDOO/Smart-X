using System.Diagnostics;
using PROG7312_POE_PT1_ST10434031.Data;
using PROG7312_POE_PT1_ST10434031.Models;
using PROG7312_POE_PT1_ST10434031.Structures;

namespace PROG7312_POE_PT1_ST10434031.Services;

// The physical ESP32 mesh for Facility A, modelled as a weighted graph.
// Vertices - the gateway, 12 ESP32 relay nodes, and every registered sensor
// Edges    - a radio link between any two nodes within RadioRangeMetres of each other
// A node is down if its radio has failed (simulated from the dashboard) or,
// for a sensor, if it is powered off or Disconnected in the Part 2 device dictionary.
// BFS and Prim's only travel through working nodes, so the routes heal around failures automatically.
public class MeshNetwork
{
    public const string GatewayMac = "24:6F:28:00:00:01";

    // ESP-NOW / Wi-Fi indoors through walls and racking: about 24 m is a realistic link
    private const double RadioRangeMetres = 24;

    private readonly InMemoryStore store;
    private readonly StreamState state;
    private readonly object sync = new object();

    // HashSet: unique nodes whose radio has failed from the dashboard
    private readonly HashSet<string> failedRadios = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private MeshGraph graph = new MeshGraph();
    private Dictionary<string, MeshNode> nodes = new Dictionary<string, MeshNode>(StringComparer.OrdinalIgnoreCase);
    private int builtForSensorCount = -1;

    // Fixed infrastructure: the gateway and relay nodes (name, x, y)
    private static readonly (string Mac, string Name, double X, double Y)[] Infrastructure =
    {
        (GatewayMac,          "Central Gateway",       50, 55),
        ("24:6F:28:BB:00:01", "Relay R1",              35, 48),
        ("24:6F:28:BB:00:02", "Relay R2",              62, 47),
        ("24:6F:28:BB:00:03", "Relay R3",              50, 35),
        ("24:6F:28:BB:00:04", "Relay R4",              25, 30),
        ("24:6F:28:BB:00:05", "Relay R5",              40, 22),
        ("24:6F:28:BB:00:06", "Relay R6",              65, 28),
        ("24:6F:28:BB:00:07", "Relay R7",              78, 40),
        ("24:6F:28:BB:00:08", "Relay R8",              30, 10),
        ("24:6F:28:BB:00:09", "Relay R9",              55, 12),
        ("24:6F:28:BB:00:0A", "Relay R10",             72, 10),
        ("24:6F:28:BB:00:0B", "Relay R11",             88, 28),
        ("24:6F:28:BB:00:0C", "Relay R12",             12, 25)
    };

    // Where the three seeded sensors are physically installed
    private static readonly Dictionary<string, (double X, double Y)> SensorPositions =
        new Dictionary<string, (double X, double Y)>(StringComparer.OrdinalIgnoreCase)
        {
            ["24:6F:28:AA:01:01"] = (15, 12),
            ["24:6F:28:AA:02:02"] = (18, 40),
            ["24:6F:28:AA:03:03"] = (85, 15)
        };

    // Centre of each room, for placing sensors registered later through the Part 1 form
    private static readonly Dictionary<string, (double X, double Y)> RoomCentres =
        new Dictionary<string, (double X, double Y)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Sub-Zone B"] = (20, 15),
            ["Sub-Zone C"] = (22, 38),
            ["Sub-Zone D"] = (80, 22)
        };

    public MeshNetwork(InMemoryStore store, StreamState state)
    {
        this.store = store;
        this.state = state;
    }

    // Building the graph

    // Rebuilds the vertices and links when a sensor has been registered since the last build.
    // Must be called inside lock (sync).
    private void EnsureBuilt()
    {
        List<Sensor> sensors = store.Sensors.ToList();
        if (sensors.Count == builtForSensorCount)
        {
            return;
        }

        var newNodes = new Dictionary<string, MeshNode>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in Infrastructure)
        {
            newNodes[item.Mac] = new MeshNode
            {
                Mac = item.Mac,
                Name = item.Name,
                Kind = item.Mac == GatewayMac ? "Gateway" : "Relay",
                Zone = item.X < 50 ? "Zone 1" : "Zone 2",
                X = item.X,
                Y = item.Y
            };
        }

        foreach (Sensor sensor in sensors)
        {
            (double x, double y) = PositionFor(sensor);
            newNodes[sensor.MacAddress] = new MeshNode
            {
                Mac = sensor.MacAddress,
                Name = sensor.Name,
                Kind = "Sensor",
                Zone = sensor.Zone,
                Room = sensor.Room,
                X = x,
                Y = y
            };
        }

        // Link every pair of nodes that are within radio range of each other
        var newGraph = new MeshGraph();
        List<MeshNode> all = newNodes.Values.ToList();

        foreach (MeshNode node in all)
        {
            newGraph.AddVertex(node.Mac);
        }

        for (int i = 0; i < all.Count; i++)
        {
            for (int j = i + 1; j < all.Count; j++)
            {
                double metres = Distance(all[i], all[j]);
                if (metres <= RadioRangeMetres)
                {
                    newGraph.AddEdge(all[i].Mac, all[j].Mac, LinkCost(metres), Rssi(metres));
                }
            }
        }

        nodes = newNodes;
        graph = newGraph;
        builtForSensorCount = sensors.Count;
    }

    private static (double X, double Y) PositionFor(Sensor sensor)
    {
        if (SensorPositions.TryGetValue(sensor.MacAddress, out var fixedPosition))
        {
            return fixedPosition;
        }

        // A stable offset from the room centre, so the same MAC always lands in the same spot
        (double cx, double cy) = RoomCentres.TryGetValue(sensor.Room, out var centre) ? centre : (50, 45);
        int hash = 17;
        foreach (char c in sensor.MacAddress)
        {
            hash = unchecked(hash * 31 + c);
        }
        double dx = (Math.Abs(hash) % 13) - 6;          // -6 .. +6 m
        double dy = (Math.Abs(hash / 13) % 13) - 6;

        return (Math.Clamp(cx + dx, 2, 98), Math.Clamp(cy + dy, 2, 58));
    }

    private static double Distance(MeshNode a, MeshNode b)
    {
        double dx = a.X - b.X;
        double dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    // Radio energy needed to reach a neighbour rises with the square of the distance (free-space path loss), so two short hops can cost less than one long one.
    private static int LinkCost(double metres)
    {
        return Math.Max(1, (int)Math.Round(metres * metres / 10));
    }

    // Simple log-distance estimate: -40 dBm at 1 m, losing 20 dB per tenfold distance
    private static int Rssi(double metres)
    {
        return (int)Math.Round(-40 - 20 * Math.Log10(Math.Max(1, metres)));
    }

    // Node health

    // Copies node data and works out whether each one is up. Must be called inside lock .
    private Dictionary<string, MeshNode> CurrentNodes()
    {
        Dictionary<string, Device> devices = state.SnapshotDevices();
        var current = new Dictionary<string, MeshNode>(StringComparer.OrdinalIgnoreCase);

        foreach (MeshNode template in nodes.Values)
        {
            var node = new MeshNode
            {
                Mac = template.Mac,
                Name = template.Name,
                Kind = template.Kind,
                Zone = template.Zone,
                Room = template.Room,
                X = template.X,
                Y = template.Y,
                IsUp = true
            };

            if (failedRadios.Contains(node.Mac))
            {
                node.IsUp = false;
                node.DownReason = "Radio failure";
            }
            else if (node.Kind == "Sensor" && devices.TryGetValue(node.Mac, out Device? device))
            {
                if (!device.IsPoweredOn)
                {
                    node.IsUp = false;
                    node.DownReason = "Powered off";
                }
                else if (device.Status == DeviceStatus.Disconnected)
                {
                    node.IsUp = false;
                    node.DownReason = "Disconnected (no telemetry)";
                }
            }

            current[node.Mac] = node;
        }

        return current;
    }

    // Simulates a node's radio failing, or being repaired. The gateway cannot fail.
    public (bool ok, string message, bool isFailed) ToggleRadio(string mac)
    {
        lock (sync)
        {
            EnsureBuilt();

            if (!nodes.ContainsKey(mac))
            {
                return (false, "Unknown mesh node: " + mac, false);
            }

            if (mac.Equals(GatewayMac, StringComparison.OrdinalIgnoreCase))
            {
                return (false, "The gateway is the root of the mesh and cannot be failed.", false);
            }

            if (failedRadios.Remove(mac))
            {
                return (true, nodes[mac].Name + " radio restored.", false);
            }

            failedRadios.Add(mac);
            return (true, nodes[mac].Name + " radio failed. Traffic will route around it.", true);
        }
    }

    public int RestoreAll()
    {
        lock (sync)
        {
            int count = failedRadios.Count;
            failedRadios.Clear();
            return count;
        }
    }

    // Topology

    public TopologyResult GetTopology()
    {
        lock (sync)
        {
            EnsureBuilt();
            Dictionary<string, MeshNode> current = CurrentNodes();
            Func<string, bool> isUp = mac => current[mac].IsUp;

            long t0 = Stopwatch.GetTimestamp();
            BfsResult bfs = graph.BreadthFirst(GatewayMac, isUp);
            double bfsMicros = Stopwatch.GetElapsedTime(t0).TotalMicroseconds;

            t0 = Stopwatch.GetTimestamp();
            MstResult mst = graph.PrimMst(GatewayMac, isUp);
            double mstMicros = Stopwatch.GetElapsedTime(t0).TotalMicroseconds;

            t0 = Stopwatch.GetTimestamp();
            graph.CheapestPaths(GatewayMac, isUp);
            double dijkstraMicros = Stopwatch.GetElapsedTime(t0).TotalMicroseconds;

            var result = new TopologyResult
            {
                GatewayMac = GatewayMac,
                BfsOrder = bfs.VisitOrder,
                ReachableCount = bfs.Hops.Count,
                MstCost = mst.TotalCost,
                BfsMicroseconds = Math.Round(bfsMicros, 1),
                MstMicroseconds = Math.Round(mstMicros, 1)
            };

            foreach (MeshNode node in current.Values.OrderBy(n => n.Kind).ThenBy(n => n.Name))
            {
                node.Hops = bfs.Hops.TryGetValue(node.Mac, out int hops) ? hops : -1;
                node.MstParent = mst.Parent.TryGetValue(node.Mac, out string? parent) ? parent : null;
                result.Nodes.Add(node);

                if (!node.IsUp)
                {
                    result.DownNodes.Add(node.Mac);
                }
                else if (node.Hops < 0)
                {
                    result.CutOffNodes.Add(node.Mac);
                }
            }

            // HashSet of "a|b" keys makes is this link in the MST? an O(1) check
            var mstLinks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (MeshEdge e in mst.Edges)
            {
                mstLinks.Add(LinkKey(e.From, e.To));
            }

            foreach (MeshEdge e in graph.UniqueEdges())
            {
                bool active = current[e.From].IsUp && current[e.To].IsUp;
                result.Links.Add(new MeshLink
                {
                    From = e.From,
                    To = e.To,
                    Cost = e.Cost,
                    Rssi = e.Rssi,
                    Active = active,
                    InMst = mstLinks.Contains(LinkKey(e.From, e.To))
                });

                if (active)
                {
                    result.AllActiveLinksCost += e.Cost;
                }
            }

            return result;
        }
    }

    // Route for one node

    public RouteResult GetRoute(string mac)
    {
        lock (sync)
        {
            EnsureBuilt();
            var result = new RouteResult { Mac = mac };

            if (!nodes.ContainsKey(mac))
            {
                result.Message = "No mesh node has the MAC address " + mac + ".";
                return result;
            }

            Dictionary<string, MeshNode> current = CurrentNodes();
            MeshNode node = current[mac];
            result.Found = true;
            result.Mac = node.Mac;
            result.Name = node.Name;
            result.IsUp = node.IsUp;

            // The route it takes when the whole mesh is healthy, for comparison
            MstResult normal = graph.PrimMst(GatewayMac, _ => true);
            result.NormalPath = MeshGraph.PathToRoot(normal.Parent, node.Mac, GatewayMac);

            foreach (MeshEdge e in graph.Neighbours(node.Mac))
            {
                if (!current[e.To].IsUp)
                {
                    result.DownNeighbours.Add(e.To);
                }
            }

            if (!node.IsUp)
            {
                result.Message = node.Name + " is down (" + node.DownReason + "), so it is not sending anything.";
                return result;
            }

            Func<string, bool> isUp = m => current[m].IsUp;
            MstResult mst = graph.PrimMst(GatewayMac, isUp);
            BfsResult bfs = graph.BreadthFirst(GatewayMac, isUp);
            ShortestPathResult cheapest = graph.CheapestPaths(GatewayMac, isUp);

            result.MstPath = MeshGraph.PathToRoot(mst.Parent, node.Mac, GatewayMac);
            result.FewestHopsPath = MeshGraph.PathToRoot(bfs.Parent, node.Mac, GatewayMac);
            result.CheapestPath = MeshGraph.PathToRoot(cheapest.Parent, node.Mac, GatewayMac);
            result.Reachable = result.MstPath.Count > 0;
            result.MstPathCost = graph.PathCost(result.MstPath);
            result.FewestHopsCost = graph.PathCost(result.FewestHopsPath);
            result.CheapestPathCost = graph.PathCost(result.CheapestPath);

            foreach (string hop in result.NormalPath)
            {
                if (!current[hop].IsUp)
                {
                    result.DownOnNormalPath.Add(hop);
                }
            }

            result.Rerouted = result.Reachable && !result.MstPath.SequenceEqual(result.NormalPath, StringComparer.OrdinalIgnoreCase);

            if (!result.Reachable)
            {
                result.Message = node.Name + " is working but cut off: every neighbour that could relay its data is down ("
                                 + string.Join(", ", result.DownNeighbours.Select(m => current[m].Name)) + ").";
            }
            else if (result.Rerouted && result.DownOnNormalPath.Count > 0)
            {
                result.Message = "Self-healed: the usual route goes through "
                                 + string.Join(", ", result.DownOnNormalPath.Select(m => current[m].Name))
                                 + (result.DownOnNormalPath.Count == 1 ? ", which is down" : ", which are down")
                                 + ", so data now hops " + (result.MstPath.Count - 1) + " times via a new path.";
            }
            else if (result.Rerouted)
            {
                result.Message = "The cheapest tree changed because other nodes failed, so this node uses a different path.";
            }
            else
            {
                result.Message = "Using its normal power-efficient route: " + (result.MstPath.Count - 1) + " hop(s), cost " + result.MstPathCost + ".";
            }

            return result;
        }
    }

    private static string LinkKey(string a, string b)
    {
        return string.Compare(a, b, StringComparison.OrdinalIgnoreCase) < 0 ? a + "|" + b : b + "|" + a;
    }
}