using System.Text.Json;
using PROG7312_POE_PT1_ST10434031.Models;

namespace PROG7312_POE_PT1_ST10434031.Services
{
    // Thread-safe, persisted log of user actions (searches, commands, undos, alerts).
    // This is the raw material the predictive engine learns from.
    public class ActivityLog
    {
        private const int MaxEvents = 2000;

        private readonly object _lock = new object();
        private readonly List<ActivityEvent> _events = new List<ActivityEvent>();
        private readonly string _path;

        public ActivityLog()
        {
            _path = Path.Combine(AppContext.BaseDirectory, "activity-log.json");
            Load();
        }

        public void Record(ActivityEvent activity)
        {
            lock (_lock)
            {
                _events.Add(activity);

                // Keep the log bounded: drop the oldest event once the cap is reached
                if (_events.Count > MaxEvents)
                {
                    _events.RemoveAt(0);
                }

                Save();
            }
        }

        // Returns a copy, so the engine can read without holding the lock.
        public List<ActivityEvent> Snapshot()
        {
            lock (_lock)
            {
                return new List<ActivityEvent>(_events);
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                _events.Clear();
                Save();
            }
        }

        private void Load()
        {
            try
            {
                if (File.Exists(_path))
                {
                    string json = File.ReadAllText(_path);
                    //code attribution
                    //Saving and loading the activity log as JSON was adapted from
                    //Microsoft Learn - How to serialize JSON in C#
                    //https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/how-to
                    //Microsoft
                    List<ActivityEvent>? saved = JsonSerializer.Deserialize<List<ActivityEvent>>(json);
                    if (saved != null)
                    {
                        _events.AddRange(saved);
                    }
                }
            }
            catch (Exception)
            {
                // A corrupt or unreadable file just means we start with an empty history
            }
        }

        private void Save()
        {
            try
            {
                //code attribution
                //Saving and loading the activity log as JSON was adapted from
                //Microsoft Learn - How to serialize JSON in C#
                //https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/how-to
                //Microsoft
                File.WriteAllText(_path, JsonSerializer.Serialize(_events));
            }
            catch (Exception)
            {
                // Persistence is best-effort: the in-memory log still works
            }
        }
    }
}