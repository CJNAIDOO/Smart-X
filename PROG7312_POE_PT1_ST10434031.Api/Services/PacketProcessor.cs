using PROG7312_POE_PT1_ST10434031.Data;
using PROG7312_POE_PT1_ST10434031.Models;

namespace PROG7312_POE_PT1_ST10434031.Services;

// Background worker that drains the two queues.
// Critical packets always go first.
// It handles one packet per tick (10 per second), so a backlog can build and the priority queue's effect is visible.
public class PacketProcessor : BackgroundService
{
    private const int ProcessDelayMs = 100;
    private static readonly TimeSpan DisconnectTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan DisconnectCheckInterval = TimeSpan.FromSeconds(2);

    private readonly StreamState state;
    private readonly TelemetryHistory history;
    private readonly ILogger<PacketProcessor> logger;

    public PacketProcessor(StreamState state, TelemetryHistory history, ILogger<PacketProcessor> logger)
    {
        this.state = state;
        this.history = history;
        this.logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        DateTime lastDisconnectCheck = DateTime.UtcNow;

        while (!stoppingToken.IsCancellationRequested)
        {
            // An exception in here must never escape, or the whole host would stop.
            try
            {
                IncomingPacket? packet = TakeNext();

                if (packet is not null)
                {
                    ProcessedEvent? processed = state.ApplyPacket(packet);

                    // Every accepted packet is also stored permanently in that device's AVL history tree
                    if (processed is not null)
                    {
                        history.Add(new HistoricalReading
                        {
                            Timestamp = processed.Timestamp,
                            DeviceId = processed.DeviceId,
                            Metric = processed.Metric,
                            Value = processed.Value,
                            Unit = processed.Unit,
                            IsCritical = processed.IsCritical
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Packet processor hit an error and carried on");
            }

            try
            {
                await Task.Delay(ProcessDelayMs, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    // Critical queue first; standard queue only when no critical packet is waiting.
    private IncomingPacket? TakeNext()
    {
        if (state.CriticalQueue.TryDequeue(out IncomingPacket critical))
        {
            return critical;
        }

        if (state.StandardQueue.TryDequeue(out IncomingPacket standard))
        {
            return standard;
        }

        return null;
    }
}