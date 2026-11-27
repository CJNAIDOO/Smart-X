# Smart-X IoT Mesh Ecosystem

A desktop app for monitoring an ESP32 sensor mesh in a smart facility. A .NET 10 Minimal API ingests sensor telemetry,
processes it in real time with device commands and undo, and maps the mesh network with self-healing, power-efficient
routing and fast historical queries. A Fluent WPF app is the front end. The data structures behind it (queues, a binary
heap, an AVL tree and a graph with BFS, Prim's and Dijkstra) are written from scratch.

> **Origin:** built on my own for PROG7312 at IIE Emeris Waterfall, in three stages: sensor data ingestion, then the
> command stream, then network topology and mesh routing.

<!-- Demo video: add a YouTube link here -->

![Network topology screen](docs/screenshots/topology.png)

---

## The three pillars

All three are live in one window, reached from the nav bar or the landing cards. Screens are cached, so searches,
selections and query ranges survive moving between pillars.

| Pillar | Stage | What it does | Key structures |
|---|---|---|---|
| **Sensor data ingestion** | 1 | Register sensors with MAC, zone and room validation; upload evidence files; record reading batches | `List<T>`, generic `TelemetryPacket<T>`, operator overloading, `float[][]` jagged batches, recursive `LocationNode` tree |
| **Command stream and history** | 2 | Live packet pipeline with priority escalation, device commands with undo, predictive suggestions | `MyQueue<T>`, `MyPriorityQueue<T>` (heap), `MyStack<T>`, `Dictionary`, `SortedDictionary`, `HashSet` |
| **Network topology and mesh routing** | 3 | Visual mesh map, route lookup by MAC, failure simulation with self-healing, historical telemetry range queries | `AvlTree<TKey,TValue>`, `MeshGraph` (adjacency list), BFS, Prim's MST, Dijkstra, min-heap |

---

## Requirements

- Windows 10 or 11 (the front end is WPF)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) - check with `dotnet --version`
- Port `5219` free (the API listens on `http://localhost:5219`)
- Optional: Visual Studio with the **.NET desktop development** workload

No database or external service is needed: all state is in memory, seeded on start-up.

---

## Restore, build and run

Run these from the repository root (the folder containing `PROG7312_POE_PT2_ST10434031.slnx`).

**1. Restore dependencies**

```
dotnet restore PROG7312_POE_PT1_ST10434031.Api
dotnet restore PROG7312_POE_PT1_ST10434031.Wpf
```

**2. Build both projects**

```
dotnet build PROG7312_POE_PT1_ST10434031.Api
dotnet build PROG7312_POE_PT1_ST10434031.Wpf
```

Both should end with `Build succeeded`.

**3. Boot the API (terminal 1)**

```
dotnet run --project PROG7312_POE_PT1_ST10434031.Api
```

On start-up it seeds 7 days of history for each sensor, prints **22 `[SelfTest] PASS` lines**, then
`Now listening on: http://localhost:5219`. Leave this terminal open.

**4. Run the WPF client (terminal 2)**

```
dotnet run --project PROG7312_POE_PT1_ST10434031.Wpf
```

**Visual Studio alternative:** open `PROG7312_POE_PT2_ST10434031.slnx`, right-click the solution → **Configure Startup
Projects** → **Multiple startup projects** → set both projects to **Start**, API first. Press **Ctrl+F5** (run without
debugging; the debugger otherwise pauses on the network exceptions the app handles deliberately when the API is stopped).

Always start the API first. If it is not running, the app shows a red offline banner and reconnects by itself within
about 3 seconds of the API coming back.

### Troubleshooting

| Problem | Fix |
|---|---|
| `Could not load file or assembly ... An Application Control policy has blocked this file` | Windows Smart App Control blocked a fresh unsigned build. **Build → Clean Solution**, delete the Wpf `bin` and `obj` folders, rebuild. Both projects already set `UseAppHost=false` so no unsigned `.exe` is produced. |
| `Address already in use` on port 5219 | Another API instance is still running. Close it, or run `netstat -ano \| findstr 5219` and end that process. |
| Red offline banner in the app | The API is not running or has not finished starting. Start it and wait for `Now listening`. |
| Topology map is empty | The WPF app was started before the API. It recovers by itself once the API answers. |

---

## Using the Network Topology page

Open **Network topology** from the nav bar.

![Route comparison for the Pump Power Meter](docs/screenshots/route-comparison.png)

### The map

The facility is drawn to scale (100 m × 60 m) with its two zones. The mesh has **16 nodes**: the central gateway
(square), 12 ESP32 relay nodes (hollow) and every registered sensor (green). Grey lines are radio links between nodes
within 24 m of each other; purple lines are the **Minimum Spanning Tree**. Hover a node or link for its MAC, hop count,
link cost and signal strength (RSSI).

The four tiles at the top update every 2 seconds:

| Tile | Meaning |
|---|---|
| Nodes reaching the gateway | Found by BFS from the gateway through working nodes only |
| Down / cut off | Down = radio failed or sensor powered off; cut off = working, but every route to the gateway is broken |
| Power cost: MST vs all links | The MST keeps the whole mesh connected for about a third of the energy of using every link (350 vs 1039) |
| Algorithm time | BFS + Prim's + Dijkstra, recalculated on every refresh, typically well under a millisecond |

### Track a sensor's route by MAC address

Type a MAC into **Route lookup** and press **Trace** (or Enter), or click a node. Try these:

| Node | MAC | What it shows |
|---|---|---|
| Pump Power Meter 1 | `24:6F:28:AA:02:02` | MST backbone route is 8 hops (cost 176); the cheapest single route is 2 hops via R1 (cost 62) |
| Irrigation Valve 1 | `24:6F:28:AA:03:03` | Cheapest route costs 93, but the fewest-hops route costs 115: fewer hops is not always less energy |
| Hydro Tray Moisture 1 | `24:6F:28:AA:01:01` | Three different routes from the three algorithms |
| Relay R8 | `24:6F:28:BB:00:08` | A relay: routes, but no telemetry |
| Central Gateway | `24:6F:28:00:00:01` | The root of every route; cannot be failed |

The **amber** line is the node's route along the MST backbone, the **teal dashed** line is its cheapest route
(Dijkstra), and the panel compares both with the fewest-hops route (BFS).

### Simulate a failure and watch the mesh heal

1. Select **Relay R1** and press **Fail radio**. R1 turns red and its links go dashed.
2. Select **Pump Power Meter 1**. Its cheapest route moves from `R1 → Gateway` to `R4 → R5 → R3 → Gateway` (cost 111).
3. Select **Hydro Tray Moisture 1** and fail **Relay R8**: the panel reports *Self-healed: the usual route goes through
   Relay R8, which is down…* and draws the new route.
4. Fail R12, R4 and R8 together to cut the moisture sensor off completely: it turns amber and the panel names the
   neighbours that are down.
5. **Turn sensor off** uses the command API, so the action also appears in **Command stream → Undo history**,
   and undoing it there brings the sensor back on the map.
6. Press **Restore all radios** to reset.

### Query a sensor's history

Selecting a sensor loads its last 2 hours. Use **Last 2 h / Last 24 h / Last 7 days**, or set a custom range and press
**Run range query**. Example from the brief - *all moisture readings between 14:00 and 16:00 for Node A*: select
**Hydro Tray Moisture 1**, set both dates to today, From `14:00`, To `16:00`.

The status line reports the matches and how much of the tree was visited, for example
*120 readings … Visited 128 of 10,081 tree nodes (height 14) in 13.2 µs.* Readings appear newest first, with a chart
(critical readings marked red). Large ranges return an evenly spaced sample of 500 so the chart still spans the range.
With the simulator running (Command stream page), live packets are added to the same tree and show at the top.

![Historical telemetry range query](docs/screenshots/history-query.png)

---

## Data structures behind the Network Topology feature

| Structure | File | Role in the Network Topology feature |
|---|---|---|
| `AvlTree<TKey,TValue>` | `Api/Structures/AvlTree.cs` | One per sensor: timestamped history, range queries |
| `MeshGraph` (adjacency list) | `Api/Structures/MeshGraph.cs` | Vertices = ESP32 nodes, edges = radio links weighted by transmit energy |
| Breadth-First Search | `MeshGraph.BreadthFirst` | Which nodes can reach the gateway, which are down or cut off, fewest hops |
| Prim's MST | `MeshGraph.PrimMst` | Cheapest set of links that keeps the whole mesh connected: the routing backbone |
| Dijkstra's shortest paths | `MeshGraph.CheapestPaths` | Cheapest individual route from each sensor to the gateway |
| `MyPriorityQueue<T>` (binary heap) | `Api/Structures/MyPriorityQueue.cs` | Built for critical packets; reused as the min-heap for Prim's and Dijkstra |
| `MyQueue<T>` | `Api/Structures/MyQueue.cs` | Built for routine packets; reused as the BFS frontier |
| `HashSet<string>` | `Api/Services/MeshNetwork.cs` | Failed radios; MST link lookup while drawing |
| `Dictionary<string, AvlTree<…>>` | `Api/Data/TelemetryHistory.cs` | lookup from MAC address to that sensor's tree |

### 1. AVL tree: historical telemetry queries

**The problem.** Each sensor has 10,081 seeded readings (7 days, one per minute) plus every live packet. The
`SortedDictionary` timeline only keeps the last 500 events for the live feed. Answering *"all readings between 14:00
and 16:00"* by scanning a list touches every reading, so it gets slower as history grows.

**Why a self-balancing tree.** A binary search tree keyed by timestamp can skip whole branches that fall outside the
range. But telemetry always arrives in time order, which is the worst case for a plain BST: each new reading becomes
the right child of the last one, the tree turns into a 10,000-node linked list, and every query is O(n) again. An
AVL tree checks the height of both sides of every node on the way back up from each insert and rotates when they
differ by more than one, so the height stays below 1.44 log₂ n.

**Key design.** Two readings can share a timestamp, so the key is a `HistoryKey`: the timestamp plus a running
sequence number. Keys stay unique while still sorting by time, and `HistoryKey.StartOf(t)` / `EndOf(t)` build range
bounds that include every reading at exactly `t`.

**Rebalancing** (`AvlTree.cs`): four cases, two rotations.

```csharp
private static Node Rebalance(Node node)
{
    int balance = BalanceOf(node);            // left height - right height

    if (balance > 1)                          // left-heavy
    {
        if (BalanceOf(node.Left!) < 0)
            node.Left = RotateLeft(node.Left!);   // Left-Right case: straighten first
        return RotateRight(node);                 // Left-Left case
    }

    if (balance < -1)                         // right-heavy
    {
        if (BalanceOf(node.Right!) > 0)
            node.Right = RotateRight(node.Right!); // Right-Left case
        return RotateLeft(node);                   // Right-Right case (sorted timestamps hit this)
    }

    return node;
}
```

**Range query with pruning.** The query only goes left if smaller keys could still be in range, and only goes right if
larger keys could be. Results come out in time order because the traversal is in-order. It also counts the nodes it
visits, which the dashboard shows as proof of the pruning.

```csharp
private static void RangeQuery(Node? node, TKey low, TKey high, List<TValue> results, ref int visited)
{
    if (node == null) return;
    visited++;

    int vsLow = node.Key.CompareTo(low);
    int vsHigh = node.Key.CompareTo(high);

    if (vsLow > 0)                    // keys in the left subtree might still be >= low
        RangeQuery(node.Left, low, high, results, ref visited);

    if (vsLow >= 0 && vsHigh <= 0)    // this key is inside the range
        results.Add(node.Value);

    if (vsHigh < 0)                   // keys in the right subtree might still be <= high
        RangeQuery(node.Right, low, high, results, ref visited);
}
```

**Cost:** O(log n + k), where k is the number of matching readings. A 2-hour window over 10,081 readings visits about
130 nodes. A 7-day window visits nearly all of them, because k ≈ n. The tree cannot beat returning every reading.

### 2. Graph: modelling the ESP32 mesh

**Model.** Vertices are ESP32 nodes (gateway, relays, sensors) keyed by MAC address. An undirected edge joins any two
nodes within 24 m, a realistic indoor range for ESP-NOW/Wi-Fi through walls and racking. The layout has no single point
of failure. Any one node can go down and every other node can still reach the gateway.

**Edge weights.** Each link stores:
- **Cost** = distance² / 10 - the radio energy needed to reach a neighbour grows with the square of the distance
  (free-space path loss), so two short hops can cost less than one long hop.
- **RSSI** = -40 - 20 log₁₀(distance) dBm - the expected signal strength, shown on hover.

**Why an adjacency list.** Each node only has 2-6 neighbours. An adjacency list (`Dictionary<string, List<MeshEdge>>`)
uses O(V + E) memory and lists a node's neighbours directly, which is exactly what BFS, Prim's and Dijkstra do in their
inner loops. An adjacency matrix would use O(V²) memory and force a scan of a whole row to find the neighbours.

```csharp
public void AddEdge(string a, string b, int cost, int rssi)
{
    AddVertex(a);
    AddVertex(b);
    adjacency[a].Add(new MeshEdge { From = a, To = b, Cost = cost, Rssi = rssi });
    adjacency[b].Add(new MeshEdge { From = b, To = a, Cost = cost, Rssi = rssi });   // undirected
}
```

**Node health.** A node is down if its radio has been failed from the dashboard (`HashSet<string> failedRadios`) or,
for a sensor, if it is powered off or `Disconnected` in the device dictionary. Every algorithm receives an
`isUp` function and simply never steps onto a down node, which is what makes the routing self-heal: the next refresh
recalculates around the failure.

Sensors registered through the ingestion form join the mesh automatically: they are placed in their room on the map and
linked to every node in range.

### 3. Breadth-First Search: who is connected, who is down

BFS starts at the gateway and explores one hop level at a time, through working nodes only. Any node it does not reach
is either down or cut off. Because it finishes each level before the next, the parent map it builds gives every node's
**fewest-hops** route. It reuses the `MyQueue<T>` as its frontier.

```csharp
var queue = new MyQueue<string>();
queue.Enqueue(start);
result.Hops[start] = 0;

while (queue.TryDequeue(out string current))
{
    result.VisitOrder.Add(current);

    foreach (MeshEdge edge in adjacency[current])
    {
        if (result.Hops.ContainsKey(edge.To) || !isUp(edge.To))   // visited, or down
            continue;

        result.Hops[edge.To] = result.Hops[current] + 1;
        result.Parent[edge.To] = current;
        queue.Enqueue(edge.To);
    }
}
```

**Cost:** O(V + E). It powers the *Nodes reaching the gateway* and *Down / cut off* tiles, and the *cut off* state
when every relay around a working sensor is down.

### 4. Prim's Minimum Spanning Tree: the power-efficient backbone

Keeping every radio link active wastes energy. Prim's algorithm finds the cheapest set of links that still connects
every working node to the gateway. It grows a tree from the gateway, always adding the cheapest link from the tree to
a node not yet in it. The `MyPriorityQueue<T>` is a max-heap, so links are pushed with a **negative** cost to
make it hand back the cheapest link first.

```csharp
inTree.Add(root);
PushLinks(root, inTree, heap, isUp);              // heap.Enqueue(edge, -edge.Cost)

while (heap.TryDequeue(out MeshEdge cheapest))
{
    if (inTree.Contains(cheapest.To))             // both ends already connected: would make a loop
        continue;

    inTree.Add(cheapest.To);
    result.Edges.Add(cheapest);
    result.TotalCost += cheapest.Cost;
    result.Parent[cheapest.To] = cheapest.From;  // one hop closer to the gateway

    PushLinks(cheapest.To, inTree, heap, isUp);
}
```

**Result:** 15 of the 32 links, total cost **350 against 1,039** for every link - about a third of the energy. Each
node's route along the tree (its `Parent` chain) is the amber line on the map. When a node fails, Prim's is re-run
without it, and the tree reconnects through the remaining links.

**Cost:** O(E log E) with the heap.

### 5. Dijkstra's shortest paths: the cheapest route for one packet

The MST minimises the energy of the **whole network**, not of each sensor's own route, so a sensor's MST route can be
long. Dijkstra answers the per-packet question: what is the cheapest way for *this* sensor's data to reach the
gateway? It uses the same heap. Links are undirected, so one run from the gateway gives every sensor its cheapest
route.

```csharp
while (heap.TryDequeue(out string node))
{
    if (!settled.Add(node))                       // a cheaper copy was already settled
        continue;

    foreach (MeshEdge edge in adjacency[node])
    {
        if (settled.Contains(edge.To) || !isUp(edge.To))
            continue;

        int candidate = result.Cost[node] + edge.Cost;
        if (!result.Cost.TryGetValue(edge.To, out int known) || candidate < known)
        {
            result.Cost[edge.To] = candidate;     // "relax" the link
            result.Parent[edge.To] = node;
            heap.Enqueue(edge.To, -candidate);
        }
    }
}
```

**The three algorithms answer three different questions:**

| Sensor | MST backbone (Prim's) | Cheapest route (Dijkstra) | Fewest hops (BFS) |
|---|---|---|---|
| Pump Power Meter 1 | 8 hops, cost 176 | **2 hops, cost 62** | 2 hops, cost 62 |
| Hydro Tray Moisture 1 | 5 hops, cost 124 | **4 hops, cost 106** | 3 hops, cost 111 |
| Irrigation Valve 1 | 4 hops, cost 93 | **4 hops, cost 93** | 3 hops, cost 115 |

The Irrigation Valve row shows why hop count is the wrong measure in a power-constrained mesh: the 3-hop route uses
**24% more** energy than the 4-hop route, because one of its links is long.

**Cost:** O((V + E) log V).

---

## How performance scales

### AVL range query vs a linear scan

`GET /api/history-benchmark?size=N` builds an AVL tree and a plain `List<T>` holding the same N readings (one per
minute), then times 200 random 2-hour range queries against both. Measured on the development laptop:

| Readings (n) | Tree height | Nodes visited | AVL query | List scan | Speed-up |
|---|---|---|---|---|---|
| 10,000 | 14 | 134.3 | 3.4 µs | 92.7 µs | 27× |
| 100,000 | 17 | 138.0 | 4.7 µs | 886.9 µs | 189× |
| 1,000,000 | 20 | 140.6 | **21.4 µs** | **27,324 µs** | **1,274×** |

Multiplying the data by 100 (10,000 to 1,000,000 readings) multiplies the list scan time by about 295, but the tree
query only by about 6: the tree height grows by just 6 levels (log₂ n), and the nodes visited stay almost constant
(134 to 141) because a 2-hour window always holds about 120 readings. Run the benchmark yourself with the API running:

```
http://localhost:5219/api/history-benchmark?size=1000000
```

The first query after start-up includes .NET JIT compilation (around 1 ms); repeat it for steady-state timings.

### Complexity summary

| Operation | Structure | Time | Space |
|---|---|---|---|
| Insert a reading | AVL tree | O(log n) | O(n) |
| Range query | AVL tree | O(log n + k) | O(k) results |
| Find a sensor's tree | Dictionary | O(1) average | |
| Reachability / fewest hops | BFS on adjacency list | O(V + E) | O(V) |
| Power-efficient backbone | Prim's with binary heap | O(E log E) | O(E) |
| Cheapest route per sensor | Dijkstra with binary heap | O((V + E) log V) | O(V) |
| Is this link in the MST? (drawing) | HashSet of link keys | O(1) | O(E) |

For this 16-node mesh all three graph algorithms together take about 60-170 µs per refresh (shown on the
*Algorithm time* tile), so recalculating every 2 seconds costs nothing noticeable.

---

## Testing the earlier pillars

### Sensor data ingestion

1. Register a sensor - MAC `24:6F:28:AA:05:05`, name `Irrigation Valve 2`, Zone `Zone 2`, room `Sub-Zone D`,
   node `Node-05`, category Actuator. It appears in the table and, on the Topology page, on the map with 5 links.
2. Validation - each of these is rejected with a clear message:
   - a duplicate MAC (409)
   - `24-6F-28-AA-07-07` (wrong format)
   - Zone 1 with `Sub-Zone D` (the recursive tree check: Sub-Zone D belongs to Zone 2)
3. Record a few reading batches for a sensor, then open `/api/sensors/24:6F:28:AA:01:01/history` (the `float[][]`
   jagged array) and `/api/sensors/24:6F:28:AA:01:01/history/summary` (the `float[,]` min/average/max per batch).
4. Validate the whole facility hierarchy: `/api/locations/validate` returns `valid: true`, 6 nodes, depth 2.
5. Attach an evidence file (log or photo) to a sensor: it can be downloaded and deleted again.

### Command stream and history

Open **Command stream and history** from the nav bar.

### 1. Real-time stream and the priority queue
1. Press **Start simulator**. Each powered-on device sends a reading once a second.
2. Watch **Packets processed** climb and the **Routine (FIFO queue)** lane move.
3. Each device's **Last reading** and **Seen** columns fill in.

### 2. Simulate a high-priority alert
Either use the UI or the API directly.

- **UI:** select a device (a moisture sensor is the clearest) and press **Send critical alert**.
- **curl (Git Bash):**
```
  curl -X POST http://localhost:5219/api/ingest -H "Content-Type: application/json" -d '{"deviceId":"24:6F:28:AA:01:01","metric":"SoilMoisture","value":12,"unit":"%"}'
```
  Response: `{"queue":"critical","priority":8}`.

Expected: the packet is escalated to the **priority queue**, processed ahead of the waiting routine packets, the
**Critical lane** blips, a red **critical alert banner** appears, the device chip turns `▲ Error` and **Nodes in error** increments.
Escalation rules: `SoilMoisture` below 25 or `PowerDraw` above 850 become priority 8; priority 8 or higher is critical.

### 3. Dictionaries
- Type in the search box (for example `pump`): the table filters by name, MAC, zone or room.
- Devices are looked up by MAC through the case-insensitive dictionary; the **event timeline** (`GET /api/timeline`) is
  returned in time order from the `SortedDictionary`.
- The Recent events panel shows the SortedDictionary timeline in time order (newest first). Critical packets are highlighted in red.

### 4. Commands and the undo stack
1. Select a device, press **Reboot**, **Turn on** or **Turn off**. Each command is pushed onto the undo stack and appears in **Undo history**.
2. Press **Undo last**. The most recent command is popped (LIFO) and the device returns to the exact state it had before.
3. Invalid commands are rejected by the API (404 for an unknown device, 409 when the command cannot be applied).

### 5. Sets - alert once, track disconnects
- A device in error is added to the error set once; repeated critical packets do not raise repeated banners.
- Select a device and press **Silence selected device**. After 15 seconds with no packets it becomes `○ Disconnected`.
  Un-silence it and it returns to `● Online`.
- The Tracked nodes panel lists the devices currently in the error or disconnected set. Send several critical alerts to one device: it still appears once.

### 6. Predictive engine
The engine only suggests something once a pattern has repeated at least twice and holds at least 50% of the time.
To see it learn from a clean start:

```
curl -X DELETE http://localhost:5219/api/activity
```

Then, in the app:
1. Type `pump`, pause for a second, select **Pump Power Meter 1**, press **Reboot**, clear the search box. Repeat 3 times.
   **Suggested actions** now shows *Reboot Pump Power Meter 1 - After you search 'pump', you do this 3 of 3 times.*
2. Type `pump` again: that suggestion rises to the top. Click it to run it.
3. Select a moisture sensor, press **Send critical alert**, then **Reboot device** in the banner. Do this twice, then send a third alert:
   the top suggestion becomes *Reboot ... - It is in error now. After 2 of this device's 2 earlier alerts, you ran this.*
4. **Automated insights** reports habits found in the same history: repeat reboots, alert hotspots, alert response time, undo rate.

Every suggestion is counted from the logged activity (`activity-log.json`, saved next to the API binaries), never random.
With no history the panel honestly reads *Still learning your habits*.
A device that is already off is never offered **Turn off**: suggestions are filtered against each device's live power
and status before they are shown.

### 7. Resilience
- Stop the API: an offline banner appears on every screen within 3 seconds. Start it again and the screen reloads.
- Flood the API with more than 5000 queued routine packets and it answers `429` (back-pressure) instead of growing without limit.

---

## Architecture

```
WPF client (Fluent, dark)
  Landing · Ingestion · Command stream · Topology      (cached views, async polling, offline banner)
        │  HTTP/JSON  (ApiClient, StreamClient, TopologyClient)
        ▼
.NET 10 Minimal API  (localhost:5219)
  Endpoints ─► InMemoryStore      sensors, LocationNode tree, float[][] batches
            ─► StreamState        device Dictionary, SortedDictionary timeline, HashSet errors, MyStack undo
            ─► TelemetryHistory   Dictionary<MAC, AvlTree<HistoryKey, HistoricalReading>>
            ─► MeshNetwork        MeshGraph + BFS / Prim's / Dijkstra, failed-radio HashSet
  PacketProcessor (BackgroundService) ─► MyPriorityQueue / MyQueue ─► StreamState + TelemetryHistory
```

| File (API) | Responsibility |
|---|---|
| `Structures/MyQueue.cs` | Circular-buffer FIFO queue (routine packets) |
| `Structures/MyPriorityQueue.cs` | Array-based binary max-heap, stable via a sequence number (critical packets) |
| `Structures/MyStack.cs` | LIFO stack (undo history) |
| `Structures/StructureSelfTest.cs` | Start-up checks that print `PASS` lines |
| `Data/StreamState.cs` | Owns all structures: device dictionary, timeline, error set, command execution and undo |
| `Services/PacketProcessor.cs` | `BackgroundService`: takes one packet every 100 ms, critical queue first, flags devices silent for 15 s as disconnected |
| `Services/ActivityLog.cs` | Thread-safe, persisted log of searches, commands, undos and alerts |
| `Services/PredictiveEngine.cs` | Derives suggestions and insights from the log |
| `Endpoints/*` | Ingest, stream, command and activity/prediction routes |
| `Structures/AvlTree.cs` | Generic self-balancing AVL tree with pruned range queries |
| `Structures/MeshGraph.cs` | Adjacency-list graph with BFS, Prim's MST and Dijkstra |
| `Structures/SensorBatchHistory.cs` | `float[][]` jagged batch storage with a `float[,]` summary |
| `Data/TelemetryHistory.cs` | One AVL tree per sensor, seeding and the benchmark |
| `Services/MeshNetwork.cs` | ESP32 layout, node health, failures and routes |
| `Services/CommandRules.cs` | When a command is valid; shared by the command API and the predictive engine |

### Command stream endpoints

| Method | Route | Purpose |
|---|---|---|
| POST | `/api/ingest` | Submit a packet (`deviceId`, `metric`, `value`, `unit`, optional `priority`) |
| GET | `/api/devices?search=&status=` | List devices |
| GET | `/api/devices/{mac}` | One device |
| GET | `/api/timeline?take=` | Recent processed events, in time order |
| GET | `/api/stream/stats` | Queue depths, processed count, error nodes, undo depth |
| POST | `/api/devices/{mac}/command` | Body `{"type":"Reboot"}` (`Reboot`, `TurnOn`, `TurnOff`) |
| POST | `/api/commands/undo` | Undo the most recent command |
| GET | `/api/commands` | Command history |
| POST / GET / DELETE | `/api/activity` | Record, list or clear logged user activity |
| GET | `/api/predictions?search=&alerts=` | Suggested actions and automated insights |

### Topology endpoints

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/topology` | Every node (up/down, hops, MST parent) and link (cost, RSSI, in MST), plus totals and algorithm timings |
| GET | `/api/topology/route/{mac}` | One node's MST, Dijkstra and BFS routes with costs, its normal route, and whether it self-healed |
| POST | `/api/topology/nodes/{mac}/toggle` | Fail or restore a node's radio (the gateway is refused) |
| POST | `/api/topology/restore` | Restore every failed radio |
| GET | `/api/history/{mac}?from=&to=&max=` | AVL range query (ISO 8601 times, default last 2 h) with nodes visited and µs taken |
| GET | `/api/history/{mac}/summary` | Readings stored, tree height, first and last timestamps |
| GET | `/api/history-benchmark?size=&queries=` | AVL range query vs list scan |
| GET | `/api/locations/validate` | Recursive validation of the facility hierarchy |
| GET | `/api/sensors/{mac}/history/summary` | `float[,]` min/average/max per batch |

### Ingestion endpoints

| Method | Route | Purpose |
|---|---|---|
| GET / POST | `/api/sensors` | List or register sensors |
| POST | `/api/sensors/{mac}/batch` | Record a batch of readings (`float[]` into the `float[][]` history) |
| GET | `/api/sensors/{mac}/history` | The sensor's batches as a jagged array |
| POST / GET / DELETE | `/api/sensors/{mac}/evidence…` | Upload, download and delete evidence files |
| GET | `/api/telemetry` | Generated `TelemetryPacket<T>` readings |
| GET | `/api/power/aggregate` | Power readings combined with the overloaded `+` operator |
| GET / POST | `/api/engagement/log` | User-reported dashboard issues |

### Design decisions
- **Custom structures with locks** because the background processor and the HTTP endpoints touch them concurrently.
- **Undo restores prior state** (status and power), so undoing a Reboot of a device in error puts it back exactly as it was.
- **Polling, not push**: the WPF app polls once a second while the screen is active and stops when it is not, which keeps the code simple and testable.
- **Status is never colour-only**: every status chip also has a shape and a word (`▲ Error`, `● Online`, `○ Disconnected`).
- **Every live packet also goes into history**: `PacketProcessor` inserts each accepted packet into that sensor's AVL
  tree, so the topology page's history always includes the latest readings.
- **One rule, enforced twice**: `CommandRules` is used by both the command API and the predictive engine, so the engine
  can never suggest a command the API would reject.

---

## Start-up self-tests

Every start-up runs `StructureSelfTest` and prints a `PASS` or `FAIL` line for each check, so the structures can be
verified on any machine the program is run on. The topology stage adds 16 checks to the 6 from the command-stream stage:

| Area | What is proved |
|---|---|
| AVL tree | Height 14 (limit 20) after 10,000 **sorted** inserts; a range query returns exactly what a full scan returns, in order, while visiting 254 of 20,000 nodes; an empty tree is handled |
| Graph | Prim's MST is used to pick the cheapest links (cost 11); BFS counts hops; the mesh self-heals around a failed node and a node with every relay down is detected as cut off |
| Dijkstra | Finds a cheaper single route than the node's MST route on the same graph |
| Jagged batches and hierarchy | `float[][]` batches of different lengths with a `float[,]` summary; empty batch rejected; recursion over a valid 5-level hierarchy; a 1,000-level chain is stopped at the depth limit; duplicate, unnamed, broken-link and cyclic nodes all reported |
| Command suggestions | TurnOff is never suggested for a device that is already off; command rules match power and status |

---

## Known limitations
- State is in memory (except the activity log), so restarting the API resets registered sensors, failed radios
  and live history. The 7 days of seeded history are regenerated identically on every start.
- Relays only forward packets, so they have routes but no telemetry history.
- The mesh layout is fixed for Facility A; sensors registered later are placed in their room automatically.
- The WPF app polls every 1-2 seconds rather than receiving pushed updates (see the technology
  recommendations: SignalR would remove the polling).