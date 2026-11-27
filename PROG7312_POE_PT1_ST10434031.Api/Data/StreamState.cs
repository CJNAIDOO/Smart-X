using PROG7312_POE_PT1_ST10434031.Models;
using PROG7312_POE_PT1_ST10434031.Structures;
using PROG7312_POE_PT1_ST10434031.Services;

//code attribution
//The background processing loop (BackgroundService.ExecuteAsync) was adapted from
//Microsoft Learn - Background tasks with hosted services in ASP.NET Core
//https://learn.microsoft.com/en-us/aspnet/core/fundamentals/host/hosted-services
//Microsoft

namespace PROG7312_POE_PT1_ST10434031.Data;

// Owns every Part 2 data structure:
//   MyQueue          - standard telemetry (FIFO)
//   MyPriorityQueue  - critical alerts (jump the queue)
//   MyStack          - command undo history (LIFO)
//   Dictionary       - MAC -> Device, O(1) lookup
//   SortedDictionary - timeline ordered by timestamp
//   HashSet          - unique nodes currently in Error / Disconnected
public class StreamState
{
    private const int MaxTimelineEntries = 500;

    private readonly InMemoryStore store;
    private readonly object sync = new object();

    public MyQueue<IncomingPacket> StandardQueue { get; } = new MyQueue<IncomingPacket>();
    public MyPriorityQueue<IncomingPacket> CriticalQueue { get; } = new MyPriorityQueue<IncomingPacket>();
    public MyStack<DeviceCommand> UndoStack { get; } = new MyStack<DeviceCommand>();

    private readonly Dictionary<string, Device> devices = new Dictionary<string, Device>(StringComparer.OrdinalIgnoreCase);

    //code attribution
    //The SortedDictionary timeline (keys kept in order) was adapted from
    //Microsoft Learn - SortedDictionary<TKey,TValue> Class
    //https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.sorteddictionary-2
    //Microsoft
    private readonly SortedDictionary<DateTime, ProcessedEvent> timeline = new SortedDictionary<DateTime, ProcessedEvent>();

    //code attribution
    //The HashSet used to alert once per node was adapted from
    //Microsoft Learn - HashSet<T> Class
    //https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.hashset-1
    //Microsoft
    private readonly HashSet<string> activeErrorNodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private readonly List<DeviceCommand> commandLog = new List<DeviceCommand>();
    private long totalProcessed;
    private int criticalPeak;   // highest critical queue depth since the stats were last read

    public long TotalProcessed
    {
        get
        {
            lock (sync)
            {
                return totalProcessed;
            }
        }
    }

    // Adds a critical packet and remembers the queue depth, so a packet the processor
    // clears within 100 ms is still visible to the next stats read.
    public void EnqueueCritical(IncomingPacket packet)
    {
        lock (sync)
        {
            CriticalQueue.Enqueue(packet, packet.Priority);
            criticalPeak = Math.Max(criticalPeak, Math.Max(1, CriticalQueue.Count));
        }
    }

    // Returns the highest critical depth since the last call, then resets to the current depth.
    public int TakeCriticalPeak()
    {
        lock (sync)
        {
            int peak = Math.Max(criticalPeak, CriticalQueue.Count);
            criticalPeak = CriticalQueue.Count;
            return peak;
        }
    }

    public StreamState(InMemoryStore store)
    {
        this.store = store;

        lock (sync)
        {
            SyncDevicesFromSensors();
        }
    }

    // Pulls any sensors registered through the Part 1 endpoint into the device dictionary.
    // Must be called inside lock (sync).
    private void SyncDevicesFromSensors()
    {
        foreach (Sensor sensor in store.Sensors.ToList())
        {
            if (!devices.ContainsKey(sensor.MacAddress))
            {
                devices[sensor.MacAddress] = new Device
                {
                    MacAddress = sensor.MacAddress,
                    Name = sensor.Name,
                    Zone = sensor.Zone,
                    Room = sensor.Room,
                    Category = sensor.Category
                };
            }
        }
    }

    // Returns a copy of the device, or null if the MAC is unknown.
    public Device? FindDevice(string mac)
    {
        lock (sync)
        {
            SyncDevicesFromSensors();

            if (devices.TryGetValue(mac, out Device? device))
            {
                return device.Snapshot();
            }

            return null;
        }
    }

    // Copies of every live device keyed by MAC
    // so the PredictiveEngine can check current power and status without holding the lock while it analyses.
    public Dictionary<string, Device> SnapshotDevices()
    {
        lock (sync)
        {
            SyncDevicesFromSensors();

            var copy = new Dictionary<string, Device>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, Device> entry in devices)
            {
                copy[entry.Key] = entry.Value.Snapshot();
            }
            return copy;
        }
    }

    // Search by MAC, name, zone or room (case-insensitive), optionally filtered by status.
    public List<Device> GetDevices(string? search, DeviceStatus? status)
    {
        lock (sync)
        {
            SyncDevicesFromSensors();

            List<Device> results = new List<Device>();

            foreach (Device device in devices.Values)
            {
                if (status.HasValue && device.Status != status.Value)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(search) && !Matches(device, search.Trim()))
                {
                    continue;
                }

                results.Add(device.Snapshot());
            }

            return results.OrderBy(d => d.MacAddress).ToList();
        }
    }

    private static bool Matches(Device device, string term)
    {
        return device.MacAddress.Contains(term, StringComparison.OrdinalIgnoreCase)
            || device.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || device.Zone.Contains(term, StringComparison.OrdinalIgnoreCase)
            || device.Room.Contains(term, StringComparison.OrdinalIgnoreCase);
    }

    // Called by the background processor for each packet it pulls off a queue.
    // Returns null if the packet is for a device that does not exist.
    public ProcessedEvent? ApplyPacket(IncomingPacket packet)
    {
        lock (sync)
        {
            SyncDevicesFromSensors();

            if (!devices.TryGetValue(packet.DeviceId, out Device? device))
            {
                return null;
            }

            // A powered-off device cannot transmit, so anything arriving for it is dropped.
            if (!device.IsPoweredOn)
            {
                return null;
            }

            device.LastSeen = DateTime.UtcNow;
            device.LastMetric = packet.Metric;
            device.LastValue = packet.Value;
            device.LastUnit = packet.Unit;
            device.PacketsReceived++;

            string message;

            if (packet.IsCritical)
            {
                device.Status = DeviceStatus.Error;
                activeErrorNodes.Add(device.MacAddress);
                message = "CRITICAL: " + packet.Metric + " = " + packet.Value + packet.Unit;
            }
            else
            {
                // A disconnected device that talks again is back online.
                if (device.Status == DeviceStatus.Disconnected)
                {
                    device.Status = DeviceStatus.Online;
                    activeErrorNodes.Remove(device.MacAddress);
                }

                message = packet.Metric + " = " + packet.Value + packet.Unit;
            }

            ProcessedEvent entry = new ProcessedEvent
            {
                Timestamp = DateTime.UtcNow,
                DeviceId = device.MacAddress,
                DeviceName = device.Name,
                Metric = packet.Metric,
                Value = packet.Value,
                Unit = packet.Unit,
                Priority = packet.Priority,
                IsCritical = packet.IsCritical,
                Message = message
            };

            totalProcessed++;
            AddTimelineEntry(entry);
            return entry;
        }
    }

    // Marks any Online device that has gone quiet as Disconnected.
    public void CheckDisconnects(TimeSpan timeout)
    {
        lock (sync)
        {
            DateTime cutoff = DateTime.UtcNow - timeout;

            foreach (Device device in devices.Values)
            {
                if (device.Status == DeviceStatus.Online && device.IsPoweredOn && device.LastSeen.HasValue && device.LastSeen.Value < cutoff)
                {
                    device.Status = DeviceStatus.Disconnected;
                    activeErrorNodes.Add(device.MacAddress);
                }
            }
        }
    }

    // Must be called inside lock (sync). Timestamps are the SortedDictionary key, so
    // two events in the same tick are nudged apart to keep keys unique.
    private void AddTimelineEntry(ProcessedEvent entry)
    {
        DateTime key = entry.Timestamp;

        while (timeline.ContainsKey(key))
        {
            key = key.AddTicks(1);
        }

        entry.Timestamp = key;
        timeline.Add(key, entry);

        // Keep memory bounded: drop the oldest entries.
        while (timeline.Count > MaxTimelineEntries)
        {
            DateTime oldest = timeline.Keys.First();
            timeline.Remove(oldest);
        }
    }

    // Newest first.
    public List<ProcessedEvent> GetTimeline(int take)
    {
        lock (sync)
        {
            return timeline.Values.Reverse().Take(take).ToList();
        }
    }

    public List<string> GetActiveErrorNodes()
    {
        lock (sync)
        {
            return activeErrorNodes.OrderBy(m => m).ToList();
        }
    }

    private const int MaxCommandLog = 200;

    // Runs a command against a device, records it, and pushes it on the undo stack.
    public CommandResult ExecuteCommand(string mac, CommandType type)
    {
        lock (sync)
        {
            SyncDevicesFromSensors();

            if (!devices.TryGetValue(mac, out Device? device))
            {
                return new CommandResult { NotFound = true, Message = "Unknown device: " + mac };
            }

            // Remember the state before the change; Undo restores exactly this.
            DeviceCommand command = new DeviceCommand
            {
                DeviceId = device.MacAddress,
                Type = type,
                PreviousStatus = device.Status,
                PreviousPoweredOn = device.IsPoweredOn
            };

            // Same rule the PredictiveEngine uses to filter suggestions
            string? rejected = CommandRules.WhyRejected(device, type);
            if (rejected != null)
            {
                return Rejected(rejected);
            }

            switch (type)
            {
                case CommandType.Reboot:
                    device.Status = DeviceStatus.Online;
                    activeErrorNodes.Remove(device.MacAddress);
                    command.Description = "Rebooted " + device.Name;
                    break;

                case CommandType.TurnOn:
                    device.IsPoweredOn = true;

                    // Grace period so a device switched back on is not flagged Disconnected at once.
                    if (device.LastSeen.HasValue)
                    {
                        device.LastSeen = DateTime.UtcNow;
                    }

                    command.Description = "Turned on " + device.Name;
                    break;

                case CommandType.TurnOff:
                    device.IsPoweredOn = false;
                    command.Description = "Turned off " + device.Name;
                    break;
            }

            commandLog.Add(command);

            if (commandLog.Count > MaxCommandLog)
            {
                commandLog.RemoveAt(0);
            }

            UndoStack.Push(command);

            return new CommandResult { Success = true, Command = command, Message = command.Description };
        }
    }

    // Pops the most recent command and restores the device to its previous state.
    public CommandResult UndoLast()
    {
        lock (sync)
        {
            if (!UndoStack.TryPop(out DeviceCommand command))
            {
                return Rejected("Nothing to undo.");
            }

            if (devices.TryGetValue(command.DeviceId, out Device? device))
            {
                device.Status = command.PreviousStatus;
                device.IsPoweredOn = command.PreviousPoweredOn;

                if (command.PreviousStatus == DeviceStatus.Online)
                {
                    activeErrorNodes.Remove(device.MacAddress);
                }
                else
                {
                    activeErrorNodes.Add(device.MacAddress);
                }

                // Undoing a TurnOff powers the device back on, so give it the same grace period.
                if (command.Type == CommandType.TurnOff && device.IsPoweredOn && device.LastSeen.HasValue)
                {
                    device.LastSeen = DateTime.UtcNow;
                }
            }

            command.Undone = true;

            return new CommandResult
            {
                Success = true,
                Command = command,
                Message = "Undid: " + command.Description
            };
        }
    }

    // Newest first.
    public List<DeviceCommand> GetCommandLog(int take)
    {
        lock (sync)
        {
            return commandLog.AsEnumerable().Reverse().Take(take).ToList();
        }
    }

    private static CommandResult Rejected(string message)
    {
        return new CommandResult { Success = false, Message = message };
    }
}