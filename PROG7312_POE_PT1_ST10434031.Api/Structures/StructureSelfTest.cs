using PROG7312_POE_PT1_ST10434031.Models;
using PROG7312_POE_PT1_ST10434031.Services;

namespace PROG7312_POE_PT1_ST10434031.Structures
{
    // Runs once at API startup and prints PASS/FAIL lines to the console.
    public static class StructureSelfTest
    {
        private static int failures;

        public static void Run()
        {
            failures = 0;

            // Queue: 10 items forces two resizes; order must survive them.
            MyQueue<int> queue = new MyQueue<int>();
            for (int i = 1; i <= 10; i++)
            {
                queue.Enqueue(i);
            }

            bool queueOrder = true;
            for (int i = 1; i <= 10; i++)
            {
                if (queue.Dequeue() != i)
                {
                    queueOrder = false;
                }
            }
            Check(queueOrder && queue.IsEmpty, "Queue keeps FIFO order across resizes");

            // Queue: wrap-around (dequeue some, then enqueue past the end of the array).
            MyQueue<int> wrap = new MyQueue<int>(4);
            wrap.Enqueue(1);
            wrap.Enqueue(2);
            wrap.Enqueue(3);
            wrap.Dequeue();
            wrap.Dequeue();
            wrap.Enqueue(4);
            wrap.Enqueue(5);
            wrap.Enqueue(6);
            int[] snapshot = wrap.ToArray();
            Check(snapshot.Length == 4 && snapshot[0] == 3 && snapshot[3] == 6, "Queue wraps around correctly");

            // Queue: empty behaviour.
            bool emptyThrows = false;
            try
            {
                new MyQueue<int>().Dequeue();
            }
            catch (InvalidOperationException)
            {
                emptyThrows = true;
            }
            Check(emptyThrows && !new MyQueue<int>().TryDequeue(out int _), "Queue handles empty correctly");

            // Priority queue: highest priority first, ties stay in arrival order.
            MyPriorityQueue<string> pq = new MyPriorityQueue<string>();
            pq.Enqueue("low", 1);
            pq.Enqueue("critical-A", 10);
            pq.Enqueue("medium", 5);
            pq.Enqueue("critical-B", 10);
            pq.Enqueue("low-2", 1);
            string order = pq.Dequeue() + "," + pq.Dequeue() + "," + pq.Dequeue() + "," + pq.Dequeue() + "," + pq.Dequeue();
            Check(order == "critical-A,critical-B,medium,low,low-2", "Priority queue orders by priority then arrival (" + order + ")");

            // Priority queue: many items to exercise heap growth.
            MyPriorityQueue<int> big = new MyPriorityQueue<int>();
            for (int i = 0; i < 100; i++)
            {
                big.Enqueue(i, i);
            }
            bool descending = true;
            for (int i = 99; i >= 0; i--)
            {
                if (big.Dequeue() != i)
                {
                    descending = false;
                }
            }
            Check(descending, "Priority queue handles 100 items in priority order");

            // Stack: LIFO and resize.
            MyStack<int> stack = new MyStack<int>();
            for (int i = 1; i <= 10; i++)
            {
                stack.Push(i);
            }
            bool stackOrder = stack.Peek() == 10 && stack.Count == 10;
            for (int i = 10; i >= 1; i--)
            {
                if (stack.Pop() != i)
                {
                    stackOrder = false;
                }
            }
            Check(stackOrder && stack.IsEmpty && !stack.TryPop(out int _), "Stack is LIFO and handles empty correctly");

            // Part 1 feedback: jagged float[][] batches and recursive hierarchy validation
            CheckJaggedBatches();
            CheckHierarchyValidation();

            // AVL tree (Part 3)
            CheckAvlTree();

            // Mesh graph: BFS, Prim's MST and self-healing (Part 3)
            CheckMeshGraph();

            // Predictive engine (Part 2 feedback): a powered-off device must not be offered TurnOff.
            CheckSuggestionsRespectLiveState();

            Console.WriteLine(failures == 0
                ? "[SelfTest] All data structure checks passed."
                : "[SelfTest] " + failures + " check(s) FAILED.");
        }

        private static void CheckJaggedBatches()
        {
            var history = new SensorBatchHistory();
            for (int i = 1; i <= 10; i++)
            {
                // Batches of different lengths: 1, 2, 3 ... 10 readings, forcing the outer array to grow twice
                float[] batch = new float[i];
                for (int j = 0; j < i; j++)
                {
                    batch[j] = i * 10 + j;
                }
                history.Add(batch);
            }

            float[][] jagged = history.ToJaggedArray();
            float[,] summary = history.Summary();

            Check(jagged.Length == 10 && jagged[0].Length == 1 && jagged[9].Length == 10 && history.ReadingCount == 55
                  && summary.GetLength(0) == 10 && summary[9, SensorBatchHistory.MinColumn] == 100 && summary[9, SensorBatchHistory.MaxColumn] == 109,
                "Jagged float[][] keeps 10 batches of different lengths in order, with a float[,] summary");

            bool rejectedEmpty = false;
            try
            {
                history.Add(new float[0]);
            }
            catch (ArgumentException)
            {
                rejectedEmpty = true;
            }
            Check(rejectedEmpty && history.BatchCount == 10, "Jagged history rejects an empty batch");
        }

        private static void CheckHierarchyValidation()
        {
            // Valid and deep: Facility -> Zone -> Room -> Rack -> Shelf -> Tray (5 levels)
            var root = new LocationNode { Code = "Facility T" };
            LocationNode current = root;
            string[] levels = { "Zone T", "Room T", "Rack T", "Shelf T", "Tray T" };
            foreach (string code in levels)
            {
                var child = new LocationNode { Code = code };
                current.AddChild(child);
                current = child;
            }
            Check(root.Validate().Count == 0 && root.Depth() == 5
                  && current.GetFullPath() == "Facility T -> Zone T -> Room T -> Rack T -> Shelf T -> Tray T",
                "Recursion walks a valid 5-level hierarchy and builds the full path");

            // Too deep: a 1,000-level chain is stopped at the depth limit instead of recursing to the bottom
            var deepRoot = new LocationNode { Code = "Deep 0" };
            LocationNode deep = deepRoot;
            for (int i = 1; i <= 1000; i++)
            {
                var next = new LocationNode { Code = "Deep " + i };
                deep.AddChild(next);
                deep = next;
            }
            List<string> deepProblems = deepRoot.Validate();
            Check(deepProblems.Count == 1 && deepProblems[0].Contains("9 levels deep"),
                "Validation stops a 1,000-level hierarchy at the depth limit");

            // Invalid: duplicate code, empty code, broken parent link and a cycle
            var bad = new LocationNode { Code = "Facility X" };
            var zoneA = new LocationNode { Code = "Zone A" };
            var zoneDuplicate = new LocationNode { Code = "zone a" };     // same code, different case
            var unnamed = new LocationNode { Code = "" };
            bad.AddChild(zoneA);
            bad.AddChild(zoneDuplicate);
            zoneA.AddChild(unnamed);

            var orphan = new LocationNode { Code = "Orphan" };
            zoneA.Children.Add(orphan);                                  // added without setting Parent

            orphan.Children.Add(bad);                                    // loops back to the root

            List<string> badProblems = bad.Validate();
            bool all = badProblems.Any(p => p.Contains("Duplicate"))
                       && badProblems.Any(p => p.Contains("no code"))
                       && badProblems.Any(p => p.Contains("broken parent"))
                       && badProblems.Any(p => p.Contains("Cycle"));
            Check(all, "Validation reports duplicate, unnamed, broken-link and cyclic nodes (" + badProblems.Count + " problems)");

            // The real facility tree must be valid
            var store = new PROG7312_POE_PT1_ST10434031.Data.InMemoryStore();
            Check(store.Root.Validate().Count == 0, "Seeded facility hierarchy is valid");
        }

        private static void CheckAvlTree()
        {
            // Sorted keys are the worst case for a plain BST (it becomes a 10,000-deep list).
            // An AVL tree must stay within 1.44 * log2(n) levels.
            var sorted = new AvlTree<int, int>();
            for (int i = 0; i < 10_000; i++)
            {
                sorted.Insert(i, i);
            }
            int limit = (int)Math.Ceiling(1.44 * Math.Log2(10_000 + 2));
            Check(sorted.Count == 10_000 && sorted.Height <= limit && sorted.IsValidAvl(),
                "AVL stays balanced on 10,000 sorted inserts (height " + sorted.Height + ", limit " + limit + ")");

            // Range query must return exactly what a full scan returns, in time order, while visiting far fewer nodes.
            var random = new Random(42);
            var tree = new AvlTree<HistoryKey, HistoricalReading>();
            var all = new List<HistoricalReading>();
            DateTime start = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);

            for (int i = 0; i < 20_000; i++)
            {
                // Random order, and many readings share a timestamp to exercise the tie-breaker
                var reading = new HistoricalReading { Timestamp = start.AddMinutes(random.Next(0, 10_000)), Value = i };
                tree.Insert(new HistoryKey(reading.Timestamp, i), reading);
                all.Add(reading);
            }

            DateTime from = start.AddHours(14);
            DateTime to = start.AddHours(16);
            var found = new List<HistoricalReading>();
            int visited = tree.RangeQuery(HistoryKey.StartOf(from), HistoryKey.EndOf(to), found);

            int expected = all.Count(r => r.Timestamp >= from && r.Timestamp <= to);
            bool inOrder = true;
            for (int i = 1; i < found.Count; i++)
            {
                if (found[i].Timestamp < found[i - 1].Timestamp) inOrder = false;
            }

            Check(found.Count == expected && inOrder && tree.IsValidAvl() && visited < all.Count / 10,
                "AVL range query matches a full scan (" + found.Count + " readings, visited " + visited + " of " + all.Count + " nodes)");

            // Empty tree and an empty range behave
            var empty = new AvlTree<int, int>();
            var none = new List<int>();
            Check(empty.RangeQuery(0, 10, none) == 0 && none.Count == 0 && !empty.TryGetMin(out int _) && empty.Height == 0,
                "AVL handles an empty tree");
        }

        private static void CheckMeshGraph()
        {
            //   A --4-- B --5-- D --3-- E
            //    \      |      /
            //     1     2     8
            //      \    |    /
            //       ---- C ---
            var graph = new MeshGraph();
            graph.AddEdge("A", "B", 4, -60);
            graph.AddEdge("A", "C", 1, -50);
            graph.AddEdge("B", "C", 2, -55);
            graph.AddEdge("B", "D", 5, -62);
            graph.AddEdge("C", "D", 8, -70);
            graph.AddEdge("D", "E", 3, -58);

            var down = new HashSet<string>();
            Func<string, bool> isUp = node => !down.Contains(node);

            // Healthy: MST = A-C(1) + C-B(2) + B-D(5) + D-E(3) = 11, E routes E-D-B-C-A
            MstResult mst = graph.PrimMst("A", isUp);
            List<string> route = MeshGraph.PathToRoot(mst.Parent, "E", "A");
            Check(mst.TotalCost == 11 && mst.Edges.Count == 4 && string.Join("-", route) == "E-D-B-C-A",
                "Prim's MST picks the cheapest links (cost " + mst.TotalCost + ", route " + string.Join("-", route) + ")");

            // BFS: fewest hops from A to E is 3
            BfsResult bfs = graph.BreadthFirst("A", isUp);
            Check(bfs.Hops.Count == 5 && bfs.Hops["E"] == 3 && bfs.VisitOrder[0] == "A",
                "BFS reaches every node with correct hop counts (E is " + bfs.Hops["E"] + " hops)");

            // B fails: the mesh heals through C-D instead (A-C 1 + C-D 8 + D-E 3 = 12)
            down.Add("B");
            MstResult healed = graph.PrimMst("A", isUp);
            List<string> healedRoute = MeshGraph.PathToRoot(healed.Parent, "E", "A");
            Check(healed.TotalCost == 12 && string.Join("-", healedRoute) == "E-D-C-A",
                "Mesh self-heals around a failed node (route " + string.Join("-", healedRoute) + ")");

            // Dijkstra: add a direct A-D link (7).
            // The MST does not change (total still 11),
            // but the cheapest single route for E is now A-D-E (7 + 3 = 10), cheaper than its MST path (11).
            var shortcut = new MeshGraph();
            shortcut.AddEdge("A", "B", 4, -60);
            shortcut.AddEdge("A", "C", 1, -50);
            shortcut.AddEdge("B", "C", 2, -55);
            shortcut.AddEdge("B", "D", 5, -62);
            shortcut.AddEdge("C", "D", 8, -70);
            shortcut.AddEdge("D", "E", 3, -58);
            shortcut.AddEdge("A", "D", 7, -66);
            Func<string, bool> allUp = _ => true;

            ShortestPathResult dijkstra = shortcut.CheapestPaths("A", allUp);
            List<string> cheapestRoute = MeshGraph.PathToRoot(dijkstra.Parent, "E", "A");
            MstResult shortcutMst = shortcut.PrimMst("A", allUp);
            int mstRouteCost = shortcut.PathCost(MeshGraph.PathToRoot(shortcutMst.Parent, "E", "A"));
            Check(dijkstra.Cost["E"] == 10 && string.Join("-", cheapestRoute) == "E-D-A" && shortcutMst.TotalCost == 11 && mstRouteCost == 11,
                "Dijkstra finds the cheapest single route (E-D-A cost 10) while the MST keeps the cheapest network (11)");

            // D fails as well: E is still working but cut off from the gateway
            down.Add("D");
            BfsResult cut = graph.BreadthFirst("A", isUp);
            Check(!cut.Hops.ContainsKey("E") && MeshGraph.PathToRoot(graph.PrimMst("A", isUp).Parent, "E", "A").Count == 0,
                "BFS detects a node cut off when all its relays are down");
        }

        private static void CheckSuggestionsRespectLiveState()
        {
            DateTime start = DateTime.UtcNow.AddMinutes(-30);
            var events = new List<ActivityEvent>();

            // The user has turned off two devices three times each.
            for (int i = 0; i < 3; i++)
            {
                events.Add(new ActivityEvent { Kind = "command", DeviceId = "AA:AA:AA:AA:AA:01", CommandType = "TurnOff", At = start.AddMinutes(i) });
                events.Add(new ActivityEvent { Kind = "command", DeviceId = "AA:AA:AA:AA:AA:02", CommandType = "TurnOff", At = start.AddMinutes(i).AddSeconds(10) });
            }

            var live = new Dictionary<string, Device>(StringComparer.OrdinalIgnoreCase);
            live["AA:AA:AA:AA:AA:01"] = new Device { MacAddress = "AA:AA:AA:AA:AA:01", IsPoweredOn = false };   // already off
            live["AA:AA:AA:AA:AA:02"] = new Device { MacAddress = "AA:AA:AA:AA:AA:02", IsPoweredOn = true };    // still on

            PredictionResult result = PredictiveEngine.Analyse(events, null, new HashSet<string>(), live, DateTime.UtcNow);

            bool offHidden = !result.Suggestions.Any(s => s.DeviceId == "AA:AA:AA:AA:AA:01" && s.CommandType == "TurnOff");
            bool onShown = result.Suggestions.Any(s => s.DeviceId == "AA:AA:AA:AA:AA:02" && s.CommandType == "TurnOff");
            Check(offHidden && onShown && result.HiddenCount == 1,
                "Suggestions skip TurnOff for a device that is already off (hidden " + result.HiddenCount + ")");

            // Rules shared with the command API
            var healthy = new Device { IsPoweredOn = true, Status = DeviceStatus.Online };
            var faulty = new Device { IsPoweredOn = true, Status = DeviceStatus.Error };
            var off = new Device { IsPoweredOn = false, Status = DeviceStatus.Online };
            Check(CommandRules.WhyNotSuggested(healthy, "Reboot") != null
                  && CommandRules.WhyNotSuggested(faulty, "Reboot") == null
                  && CommandRules.WhyNotSuggested(off, "TurnOn") == null
                  && CommandRules.WhyNotSuggested(healthy, "TurnOn") != null
                  && CommandRules.WhyNotSuggested(null, "TurnOff") != null,
                "Command rules match device power and status");
        }

        private static void Check(bool condition, string description)
        {
            if (!condition)
            {
                failures++;
            }

            Console.WriteLine("[SelfTest] " + (condition ? "PASS: " : "FAIL: ") + description);
        }
    }
}