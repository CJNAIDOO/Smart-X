namespace PROG7312_POE_PT1_ST10434031.Structures
{
    // One wireless link stored once per direction in the adjacency list.
    // Cost = transmit energy needed to cover the distance (grows with distance squared).
    public class MeshEdge
    {
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public int Cost { get; set; }
        public int Rssi { get; set; }    // expected signal strength in dBm (closer to 0 = stronger)
    }

    public class BfsResult
    {
        // Hops from the start node, for every node that can be reached
        public Dictionary<string, int> Hops { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // The node each one was first reached from 
        public Dictionary<string, string> Parent { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Order the nodes were visited in: level by level outwards from the start
        public List<string> VisitOrder { get; } = new List<string>();
    }

    public class MstResult
    {
        public List<MeshEdge> Edges { get; } = new List<MeshEdge>();
        public int TotalCost { get; set; }

        // Parent of each node in the tree, pointing one hop closer to the root (the gateway)
        public Dictionary<string, string> Parent { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    public class ShortestPathResult
    {
        // Cheapest total cost from the start node to every reachable node
        public Dictionary<string, int> Cost { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // Previous node on that cheapest path 
        public Dictionary<string, string> Parent { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    // Undirected weighted graph of the IoT mesh, stored as an adjacency list:
    // vertex -> list of links to its neighbours.
    // With only a few links per node this uses O(V + E) memory and lists a node's neighbours directly, unlike an adjacency matrix (O(V^2)).
    public class MeshGraph
    {
        private readonly Dictionary<string, List<MeshEdge>> adjacency =
            new Dictionary<string, List<MeshEdge>>(StringComparer.OrdinalIgnoreCase);

        public int VertexCount
        {
            get { return adjacency.Count; }
        }

        public IEnumerable<string> Vertices
        {
            get { return adjacency.Keys; }
        }

        public void AddVertex(string id)
        {
            if (!adjacency.ContainsKey(id))
            {
                adjacency[id] = new List<MeshEdge>();
            }
        }

        public void AddEdge(string a, string b, int cost, int rssi)
        {
            AddVertex(a);
            AddVertex(b);
            adjacency[a].Add(new MeshEdge { From = a, To = b, Cost = cost, Rssi = rssi });
            adjacency[b].Add(new MeshEdge { From = b, To = a, Cost = cost, Rssi = rssi });
        }

        public List<MeshEdge> Neighbours(string id)
        {
            return adjacency.TryGetValue(id, out List<MeshEdge>? edges) ? edges : new List<MeshEdge>();
        }

        // Every link once (From < To), for drawing the network
        public List<MeshEdge> UniqueEdges()
        {
            var unique = new List<MeshEdge>();
            foreach (List<MeshEdge> edges in adjacency.Values)
            {
                foreach (MeshEdge e in edges)
                {
                    if (string.Compare(e.From, e.To, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        unique.Add(e);
                    }
                }
            }
            return unique;
        }

        //code attribution
        //Breadth-first traversal with a FIFO queue and a visited set was adapted from
        //Jamro, M. 2018. C# Data Structures and Algorithms. Birmingham: Packt Publishing. (Exploring graphs - Traversal)
        //and GeeksforGeeks - Breadth First Search or BFS for a Graph
        //https://www.geeksforgeeks.org/dsa/breadth-first-search-or-bfs-for-a-graph/
        //GeeksforGeeks

        // Breadth-First Search

        // Explores outwards from 'start' one hop at a time, only through nodes that are up.
        // Anything not in the result is cut off from the start node.
        // Because BFS finishes each hop level before the next, Parent gives the fewest-hops path.
        public BfsResult BreadthFirst(string start, Func<string, bool> isUp)
        {
            var result = new BfsResult();
            if (!adjacency.ContainsKey(start) || !isUp(start))
            {
                return result;
            }

            // Part 2 custom FIFO queue
            var queue = new MyQueue<string>();
            queue.Enqueue(start);
            result.Hops[start] = 0;

            while (queue.TryDequeue(out string current))
            {
                result.VisitOrder.Add(current);

                foreach (MeshEdge edge in adjacency[current])
                {
                    // Hops doubles as the visited set: each node is queued once
                    if (result.Hops.ContainsKey(edge.To) || !isUp(edge.To))
                    {
                        continue;
                    }

                    result.Hops[edge.To] = result.Hops[current] + 1;
                    result.Parent[edge.To] = current;
                    queue.Enqueue(edge.To);
                }
            }

            return result;
        }

        //code attribution
        //Prim's minimum spanning tree with a priority queue of candidate edges was adapted from
        //Jamro, M. 2018. C# Data Structures and Algorithms. Birmingham: Packt Publishing. (Exploring graphs - Minimum spanning tree)
        //and GeeksforGeeks - Prim's Algorithm for Minimum Spanning Tree (MST)
        //https://www.geeksforgeeks.org/dsa/prims-minimum-spanning-tree-mst-greedy-algo-5/
        //GeeksforGeeks

        // Prim's Minimum Spanning Tree

        // Connects every reachable, working node to 'root' using the cheapest possible set of links.
        // Starting with just the root, it repeatedly takes the cheapest link from the tree to a node not yet in it.
        // A min-heap (the Part 2 MyPriorityQueue) always hands back that cheapest link.
        public MstResult PrimMst(string root, Func<string, bool> isUp)
        {
            var result = new MstResult();
            if (!adjacency.ContainsKey(root) || !isUp(root))
            {
                return result;
            }

            var inTree = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var heap = new MyPriorityQueue<MeshEdge>();

            inTree.Add(root);
            PushLinks(root, inTree, heap, isUp);

            while (heap.TryDequeue(out MeshEdge cheapest))
            {
                // Both ends already connected: this link would make a loop
                if (inTree.Contains(cheapest.To))
                {
                    continue;
                }

                inTree.Add(cheapest.To);
                result.Edges.Add(cheapest);
                result.TotalCost += cheapest.Cost;
                result.Parent[cheapest.To] = cheapest.From;

                PushLinks(cheapest.To, inTree, heap, isUp);
            }

            return result;
        }

        private void PushLinks(string node, HashSet<string> inTree, MyPriorityQueue<MeshEdge> heap, Func<string, bool> isUp)
        {
            foreach (MeshEdge edge in adjacency[node])
            {
                if (!inTree.Contains(edge.To) && isUp(edge.To))
                {
                    // MyPriorityQueue serves the HIGHEST priority first,
                    // so a negative cost makes it behave as a min-heap: the cheapest link comes out first.
                    heap.Enqueue(edge, -edge.Cost);
                }
            }
        }

        //code attribution
        //Dijkstra's shortest paths with a priority queue and edge relaxation were adapted from
        //Jamro, M. 2018. C# Data Structures and Algorithms. Birmingham: Packt Publishing. (Exploring graphs - Shortest path)
        //and GeeksforGeeks - Dijkstra's Algorithm
        //https://www.geeksforgeeks.org/dsa/dijkstras-shortest-path-algorithm-greedy-algo-7/
        //GeeksforGeeks

        // Dijkstra's shortest paths

        // The cheapest route from 'start' to every working node, one route per node.
        // Prim's MST answers "what is the cheapest set of links that keeps the WHOLE mesh connected?";
        // Dijkstra answers "what is the cheapest way for ONE packet to reach the gateway?".
        // Both use the same min-heap.
        // Because links are undirected, running it once from the gateway gives every sensor's cheapest route back to the gateway. 
        public ShortestPathResult CheapestPaths(string start, Func<string, bool> isUp)
        {
            var result = new ShortestPathResult();
            if (!adjacency.ContainsKey(start) || !isUp(start))
            {
                return result;
            }

            var settled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var heap = new MyPriorityQueue<string>();

            result.Cost[start] = 0;
            heap.Enqueue(start, 0);

            while (heap.TryDequeue(out string node))
            {
                // A node can be queued more than once as cheaper routes are found;
                // only the first (cheapest) time it comes out of the heap counts
                if (!settled.Add(node))
                {
                    continue;
                }

                foreach (MeshEdge edge in adjacency[node])
                {
                    if (settled.Contains(edge.To) || !isUp(edge.To))
                    {
                        continue;
                    }

                    int candidate = result.Cost[node] + edge.Cost;

                    // "Relax" the link: keep it only if it beats the best route known so far
                    if (!result.Cost.TryGetValue(edge.To, out int known) || candidate < known)
                    {
                        result.Cost[edge.To] = candidate;
                        result.Parent[edge.To] = node;
                        heap.Enqueue(edge.To, -candidate);   // negative = lowest cost first
                    }
                }
            }

            return result;
        }

        // Paths

        // Follows a parent map from 'node' back to the root. Empty if the node is not connected.
        public static List<string> PathToRoot(Dictionary<string, string> parent, string node, string root)
        {
            var path = new List<string>();

            if (node.Equals(root, StringComparison.OrdinalIgnoreCase))
            {
                path.Add(root);
                return path;
            }

            if (!parent.ContainsKey(node))
            {
                return path;
            }

            string current = node;
            path.Add(current);

            while (!current.Equals(root, StringComparison.OrdinalIgnoreCase))
            {
                current = parent[current];
                path.Add(current);
            }

            return path;
        }

        // Sum of link costs along a path
        public int PathCost(List<string> path)
        {
            int total = 0;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                foreach (MeshEdge e in Neighbours(path[i]))
                {
                    if (e.To.Equals(path[i + 1], StringComparison.OrdinalIgnoreCase))
                    {
                        total += e.Cost;
                        break;
                    }
                }
            }
            return total;
        }
    }
}