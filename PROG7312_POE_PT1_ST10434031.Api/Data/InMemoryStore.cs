using PROG7312_POE_PT1_ST10434031.Models;
using PROG7312_POE_PT1_ST10434031.Structures;
namespace PROG7312_POE_PT1_ST10434031.Data;

//Holds all shared in-memory state for the API
public class InMemoryStore
{
    public List<Sensor> Sensors { get; } = new();
    public List<EngagementLogEntry> EngagementLog { get; } = new();

    //JAGGED ARRAY: each sensor's raw reading batches are kept in a float[][] (see SensorBatchHistory),
    //where every batch can have a different length.
    public Dictionary<string, SensorBatchHistory> HistoryBatches { get; } = new();

    //Root of the facility hierarchy: Facility A -> Zone 1/2 -> Sub-Zones.
    public LocationNode Root { get; } = new() { Code = "Facility A" };

    public InMemoryStore()
    {
        var zone1 = new LocationNode { Code = "Zone 1" };
        var zone2 = new LocationNode { Code = "Zone 2" };
        Root.AddChild(zone1);
        Root.AddChild(zone2);

        zone1.AddChild(new LocationNode { Code = "Sub-Zone B" });
        zone1.AddChild(new LocationNode { Code = "Sub-Zone C" });
        zone2.AddChild(new LocationNode { Code = "Sub-Zone D" });

        //Seed three sensors covering all three categories, so the app shows meaningful demo data immediately on first launch.
        Sensors.Add(new Sensor
        {
            MacAddress = "24:6F:28:AA:01:01",
            Name = "Hydro Tray Moisture 1",
            Room = "Sub-Zone B",
            Zone = "Zone 1",
            Node = "Node-01",
            Category = SensorCategory.Environmental,
            ResolvedLocation = FindNode(Root, "Sub-Zone B")
        });
        Sensors.Add(new Sensor
        {
            MacAddress = "24:6F:28:AA:02:02",
            Name = "Pump Power Meter 1",
            Room = "Sub-Zone C",
            Zone = "Zone 1",
            Node = "Node-02",
            Category = SensorCategory.Power,
            ResolvedLocation = FindNode(Root, "Sub-Zone C")
        });
        Sensors.Add(new Sensor
        {
            MacAddress = "24:6F:28:AA:03:03",
            Name = "Irrigation Valve 1",
            Room = "Sub-Zone D",
            Zone = "Zone 2",
            Node = "Node-03",
            Category = SensorCategory.Actuator,
            ResolvedLocation = FindNode(Root, "Sub-Zone D")
        });

        foreach (Sensor sensor in Sensors)
            HistoryBatches[sensor.MacAddress] = new SensorBatchHistory();
    }


    //Finds and returns the actual node object matching a code, anywhere in the tree.
    public LocationNode? FindNode(LocationNode node, string code)
    {
        if (node.Code.Equals(code, StringComparison.OrdinalIgnoreCase))
        {
            return node;
        }

        foreach (LocationNode child in node.Children)
        {
            LocationNode? found = FindNode(child, code);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    //Validates that a sensor's claimed Room/Zone genuinely match the real tree structure, by resolving the node and checking its real Parent.
    public LocationNode? ResolveAndValidate(string roomCode, string zoneCode)
    {
        LocationNode? match = FindNode(Root, roomCode);
        if (match is null || match.Parent is null)
        {
            return null;
        }

        bool zoneMatches = match.Parent.Code.Equals(zoneCode, StringComparison.OrdinalIgnoreCase);
        return zoneMatches ? match : null;
    }

    //Simulates a fresh set of readings arriving from remote hardware.
    public object[] GenerateTelemetry()
    {
        //Generates one reading PER REGISTERED SENSOR, based on its Category - so any sensor added via the registration form immediately starts appearing here, not just three fixed demo IDs.
        var packets = new List<object>();

        foreach (Sensor sensor in Sensors)
        {
            switch (sensor.Category)
            {
                case SensorCategory.Environmental:
                    float moisture = MathF.Round(20f + Random.Shared.NextSingle() * 60f, 1);
                    packets.Add(new TelemetryPacket<float>
                    {
                        DeviceId = sensor.MacAddress,
                        Metric = "SoilMoisture",
                        Value = moisture,
                        Unit = "%",
                        IsAnomaly = moisture < 25f
                    });
                    break;

                case SensorCategory.Power:
                    int wattage = Random.Shared.Next(300, 900);
                    packets.Add(new TelemetryPacket<int>
                    {
                        DeviceId = sensor.MacAddress,
                        Metric = "PowerDraw",
                        Value = wattage,
                        Unit = "W",
                        IsAnomaly = wattage > 850
                    });
                    break;

                case SensorCategory.Actuator:
                    bool valveOpen = Random.Shared.Next(0, 2) == 1;
                    packets.Add(new TelemetryPacket<bool>
                    {
                        DeviceId = sensor.MacAddress,
                        Metric = "ValveOpen",
                        Value = valveOpen,
                        Unit = "state",
                        IsAnomaly = false
                    });
                    break;
            }
        }

        return packets.ToArray();
    }
}