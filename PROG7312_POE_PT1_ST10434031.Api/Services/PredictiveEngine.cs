using PROG7312_POE_PT1_ST10434031.Models;

namespace PROG7312_POE_PT1_ST10434031.Services
{
    // Learns patterns from the activity log. Nothing here is random or hard-coded:
    // every suggestion and insight is counted from real logged searches, commands, undos and alerts.
    // A pattern must repeat at least MinSupport times and hold at least MinConfidence of the time.
    public static class PredictiveEngine
    {
        private const int MinSupport = 2;
        private const double MinConfidence = 0.5;
        private const int MaxSuggestions = 5;

        // A command only counts as "following" a search or alert if it happens soon afterwards
        private static readonly TimeSpan SearchWindow = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan AlertWindow = TimeSpan.FromMinutes(10);

        public static PredictionResult Analyse(
            List<ActivityEvent> events,
            string? currentSearch,
            HashSet<string> activeAlerts,
            Dictionary<string, Device> liveDevices,
            DateTime now)
        {
            List<ActivityEvent> ordered = events.OrderBy(e => e.At).ToList();
            Dictionary<string, string> names = BuildNames(ordered);

            var suggestions = new Dictionary<string, Suggestion>();
            var insights = new List<Insight>();

            LearnSearchRules(ordered, names, currentSearch, suggestions);
            LearnAlertRules(ordered, names, activeAlerts, suggestions, insights);
            AddFrequentCommands(ordered, names, suggestions);
            AddFrequentSearches(ordered, suggestions);
            AddHabitInsights(ordered, names, now, insights);

            // Learned patterns can go stale: drop any command the device cannot accept right now
            // (e.g. TurnOff for a device that is already off) BEFORE choosing the top suggestions,
            // so a filtered one is replaced by the next best instead of leaving a gap.
            int hidden = RemoveInapplicable(suggestions, liveDevices);

            var result = new PredictionResult();
            result.EventCount = ordered.Count;
            result.HiddenCount = hidden;
            result.Suggestions = suggestions.Values
                .OrderByDescending(s => s.Score)
                .Take(MaxSuggestions)
                .ToList();
            result.Insights = insights;

            // Honest empty state instead of invented tips
            if (result.Suggestions.Count == 0 && result.Insights.Count == 0)
            {
                var learning = new Insight();
                learning.Title = "Still learning your habits";
                learning.Detail = ordered.Count + " action(s) recorded so far. Suggestions appear once a search "
                                  + "or command has been repeated twice.";
                result.Insights.Add(learning);
            }

            return result;
        }

        // ===== Pattern 1: "after I search X, I run command Y on device Z" =====

        private static void LearnSearchRules(
            List<ActivityEvent> ordered,
            Dictionary<string, string> names,
            string? currentSearch,
            Dictionary<string, Suggestion> suggestions)
        {
            var searchCount = new Dictionary<string, int>();
            var followUps = new Dictionary<string, Dictionary<string, int>>();

            for (int i = 0; i < ordered.Count; i++)
            {
                ActivityEvent first = ordered[i];
                if (first.Kind != "search")
                {
                    continue;
                }

                string term = Normalise(first.Term);
                if (term.Length < 2)
                {
                    continue;
                }

                Increment(searchCount, term);

                // Find the first command that follows this search, before the next search
                for (int j = i + 1; j < ordered.Count; j++)
                {
                    ActivityEvent next = ordered[j];

                    if (next.Kind == "search") break;
                    if (next.At - first.At > SearchWindow) break;

                    if (next.Kind == "command")
                    {
                        if (!followUps.ContainsKey(term))
                        {
                            followUps[term] = new Dictionary<string, int>();
                        }
                        Increment(followUps[term], next.DeviceId + "|" + next.CommandType);
                        break;
                    }
                }
            }

            string current = currentSearch == null ? "" : Normalise(currentSearch);

            foreach (KeyValuePair<string, Dictionary<string, int>> rule in followUps)
            {
                string term = rule.Key;
                int searches = searchCount[term];

                foreach (KeyValuePair<string, int> outcome in rule.Value)
                {
                    int support = outcome.Value;
                    double confidence = (double)support / searches;

                    if (support < MinSupport || confidence < MinConfidence)
                    {
                        continue;
                    }

                    string[] parts = outcome.Key.Split('|');
                    string mac = parts[0];
                    string type = parts[1];

                    // A rule that matches what the user has typed right now is the most useful one
                    bool relevantNow = current.Length > 0 && (term.Contains(current) || current.Contains(term));

                    var s = new Suggestion();
                    s.Kind = "command";
                    s.DeviceId = mac;
                    s.CommandType = type;
                    s.Title = Describe(type) + " " + NameOf(names, mac);
                    s.Reason = "After you search '" + term + "', you do this " + support + " of " + searches + " times.";
                    s.Support = support;
                    s.Confidence = Math.Round(confidence, 2);
                    s.Score = confidence * support + (relevantNow ? 100 : 0);

                    Keep(suggestions, "cmd|" + mac + "|" + type, s);
                }
            }
        }

        // ===== Pattern 2: "when device D raises an alert, I run command Y on it" =====

        private static void LearnAlertRules(
            List<ActivityEvent> ordered,
            Dictionary<string, string> names,
            HashSet<string> activeAlerts,
            Dictionary<string, Suggestion> suggestions,
            List<Insight> insights)
        {
            var alertCount = new Dictionary<string, int>();
            var alertFollow = new Dictionary<string, Dictionary<string, int>>();
            var responseSeconds = new List<double>();

            for (int i = 0; i < ordered.Count; i++)
            {
                ActivityEvent alert = ordered[i];
                if (alert.Kind != "alert")
                {
                    continue;
                }

                string mac = alert.DeviceId;
                Increment(alertCount, mac);

                for (int j = i + 1; j < ordered.Count; j++)
                {
                    ActivityEvent next = ordered[j];

                    if (next.Kind == "alert" && next.DeviceId == mac) break;   // the next alert on the same device
                    if (next.At - alert.At > AlertWindow) break;

                    if (next.Kind == "command" && next.DeviceId == mac)
                    {
                        if (!alertFollow.ContainsKey(mac))
                        {
                            alertFollow[mac] = new Dictionary<string, int>();
                        }
                        Increment(alertFollow[mac], next.CommandType);
                        responseSeconds.Add((next.At - alert.At).TotalSeconds);
                        break;
                    }
                }
            }

            foreach (KeyValuePair<string, Dictionary<string, int>> rule in alertFollow)
            {
                string mac = rule.Key;
                int alerts = alertCount[mac];

                foreach (KeyValuePair<string, int> outcome in rule.Value)
                {
                    int support = outcome.Value;
                    double confidence = (double)support / alerts;

                    if (support < MinSupport || confidence < MinConfidence)
                    {
                        continue;
                    }

                    string type = outcome.Key;
                    string reason = "After " + support + " of this device's " + alerts + " earlier alerts, you ran this.";

                    if (activeAlerts.Contains(mac))
                    {
                        // The device is in error right now: this is the top recommendation
                        var s = new Suggestion();
                        s.Kind = "command";
                        s.DeviceId = mac;
                        s.CommandType = type;
                        s.Title = Describe(type) + " " + NameOf(names, mac);
                        s.Reason = "It is in error now. " + reason;
                        s.Support = support;
                        s.Confidence = Math.Round(confidence, 2);
                        s.Score = 200 + confidence * support;

                        Keep(suggestions, "cmd|" + mac + "|" + type, s);
                    }
                    else
                    {
                        var note = new Insight();
                        note.Title = NameOf(names, mac) + ": your usual response";
                        note.Detail = "When it raises a critical alert you tend to " + Describe(type).ToLowerInvariant()
                                      + " it (" + support + " of " + alerts + " alerts).";
                        insights.Add(note);
                    }
                }
            }

            if (responseSeconds.Count >= MinSupport)
            {
                double average = responseSeconds.Average();
                string how = average < 1 ? "under a second" : "about " + Math.Round(average) + " seconds";

                var speed = new Insight();
                speed.Title = "Alert response time";
                speed.Detail = "You usually act on a critical alert in " + how + " (based on "
                               + responseSeconds.Count + " alerts).";
                insights.Add(speed);
            }
        }

        // ===== Pattern 3: things you do over and over =====

        private static void AddFrequentCommands(
            List<ActivityEvent> ordered,
            Dictionary<string, string> names,
            Dictionary<string, Suggestion> suggestions)
        {
            var counts = new Dictionary<string, int>();

            foreach (ActivityEvent e in ordered)
            {
                if (e.Kind == "command")
                {
                    Increment(counts, e.DeviceId + "|" + e.CommandType);
                }
            }

            foreach (KeyValuePair<string, int> entry in counts.OrderByDescending(c => c.Value).Take(2))
            {
                if (entry.Value < MinSupport)
                {
                    continue;
                }

                string[] parts = entry.Key.Split('|');

                var s = new Suggestion();
                s.Kind = "command";
                s.DeviceId = parts[0];
                s.CommandType = parts[1];
                s.Title = Describe(parts[1]) + " " + NameOf(names, parts[0]);
                s.Reason = "One of your most-used commands (" + entry.Value + " times).";
                s.Support = entry.Value;
                s.Confidence = 1.0;
                s.Score = entry.Value;

                Keep(suggestions, "cmd|" + parts[0] + "|" + parts[1], s);
            }
        }

        private static void AddFrequentSearches(List<ActivityEvent> ordered, Dictionary<string, Suggestion> suggestions)
        {
            var counts = new Dictionary<string, int>();

            foreach (ActivityEvent e in ordered)
            {
                if (e.Kind != "search")
                {
                    continue;
                }

                string term = Normalise(e.Term);
                if (term.Length >= 2)
                {
                    Increment(counts, term);
                }
            }

            foreach (KeyValuePair<string, int> entry in counts.OrderByDescending(c => c.Value).Take(2))
            {
                if (entry.Value < MinSupport)
                {
                    continue;
                }

                var s = new Suggestion();
                s.Kind = "search";
                s.Term = entry.Key;
                s.Title = "Search '" + entry.Key + "'";
                s.Reason = "You have searched this " + entry.Value + " times.";
                s.Support = entry.Value;
                s.Confidence = 1.0;
                s.Score = entry.Value * 0.9;

                Keep(suggestions, "search|" + entry.Key, s);
            }
        }

        // ===== Insights: observations rather than actions =====

        private static void AddHabitInsights(
            List<ActivityEvent> ordered,
            Dictionary<string, string> names,
            DateTime now,
            List<Insight> insights)
        {
            // 1. Undo rate per command type
            var commandsByType = new Dictionary<string, int>();
            var undosByType = new Dictionary<string, int>();

            foreach (ActivityEvent e in ordered)
            {
                if (e.Kind == "command") Increment(commandsByType, e.CommandType);
                if (e.Kind == "undo") Increment(undosByType, e.CommandType);
            }

            foreach (KeyValuePair<string, int> entry in commandsByType)
            {
                int undone = undosByType.ContainsKey(entry.Key) ? undosByType[entry.Key] : 0;
                double rate = (double)undone / entry.Value;

                if (entry.Value >= 3 && rate >= 0.3)
                {
                    var i = new Insight();
                    i.Title = "You often undo " + Describe(entry.Key).ToLowerInvariant();
                    i.Detail = "You undid " + undone + " of your " + entry.Value + " "
                               + Describe(entry.Key).ToLowerInvariant() + " commands ("
                               + Math.Round(rate * 100) + "%). It may be worth checking a device's readings before sending one.";
                    insights.Add(i);
                }
            }

            // 2. The same device rebooted repeatedly in the last hour
            var recentReboots = new Dictionary<string, int>();
            foreach (ActivityEvent e in ordered)
            {
                if (e.Kind == "command" && e.CommandType == "Reboot" && now - e.At <= TimeSpan.FromHours(1))
                {
                    Increment(recentReboots, e.DeviceId);
                }
            }

            foreach (KeyValuePair<string, int> entry in recentReboots)
            {
                if (entry.Value >= 3)
                {
                    var i = new Insight();
                    i.Title = NameOf(names, entry.Key) + " keeps being rebooted";
                    i.Detail = "Rebooted " + entry.Value + " times in the last hour. A repeating fault is more likely "
                               + "than a one-off, so inspect the device itself.";
                    insights.Add(i);
                }
            }

            // 3. Which device raises the most alerts
            var alertsByDevice = new Dictionary<string, int>();
            int totalAlerts = 0;
            foreach (ActivityEvent e in ordered)
            {
                if (e.Kind == "alert")
                {
                    Increment(alertsByDevice, e.DeviceId);
                    totalAlerts++;
                }
            }

            if (totalAlerts >= MinSupport)
            {
                KeyValuePair<string, int> worst = alertsByDevice.OrderByDescending(a => a.Value).First();
                if (worst.Value >= MinSupport)
                {
                    var i = new Insight();
                    i.Title = "Alert hotspot: " + NameOf(names, worst.Key);
                    i.Detail = "It raised " + worst.Value + " of " + totalAlerts + " critical alerts ("
                               + Math.Round(100.0 * worst.Value / totalAlerts) + "%).";
                    insights.Add(i);
                }
            }

            // 4. Share of searches taken by the top term (only meaningful with 2+ distinct terms)
            var searchCounts = new Dictionary<string, int>();
            int totalSearches = 0;
            foreach (ActivityEvent e in ordered)
            {
                if (e.Kind != "search") continue;

                string term = Normalise(e.Term);
                if (term.Length >= 2)
                {
                    Increment(searchCounts, term);
                    totalSearches++;
                }
            }

            if (totalSearches >= 3 && searchCounts.Count >= 2)
            {
                KeyValuePair<string, int> top = searchCounts.OrderByDescending(c => c.Value).First();
                var i = new Insight();
                i.Title = "Most searched: '" + top.Key + "'";
                i.Detail = "It makes up " + Math.Round(100.0 * top.Value / totalSearches) + "% of your "
                           + totalSearches + " searches.";
                insights.Add(i);
            }
        }

        // ===== Live-state filter =====

        // Removes command suggestions that the current device power/status makes pointless or invalid.
        // Returns how many were removed.
        private static int RemoveInapplicable(Dictionary<string, Suggestion> suggestions, Dictionary<string, Device> liveDevices)
        {
            var stale = new List<string>();

            foreach (KeyValuePair<string, Suggestion> entry in suggestions)
            {
                Suggestion s = entry.Value;
                if (s.Kind != "command")
                {
                    continue;
                }

                liveDevices.TryGetValue(s.DeviceId, out Device? device);
                if (CommandRules.WhyNotSuggested(device, s.CommandType) != null)
                {
                    stale.Add(entry.Key);
                }
            }

            foreach (string key in stale)
            {
                suggestions.Remove(key);
            }

            return stale.Count;
        }

        // ===== Helpers =====

        private static string Normalise(string text)
        {
            return text.Trim().ToLowerInvariant();
        }

        private static void Increment(Dictionary<string, int> counts, string key)
        {
            if (counts.ContainsKey(key))
            {
                counts[key]++;
            }
            else
            {
                counts[key] = 1;
            }
        }

        // Adds a suggestion, or replaces an existing one for the same action if this one ranks higher
        private static void Keep(Dictionary<string, Suggestion> suggestions, string key, Suggestion candidate)
        {
            if (!suggestions.ContainsKey(key) || suggestions[key].Score < candidate.Score)
            {
                suggestions[key] = candidate;
            }
        }

        private static string Describe(string commandType)
        {
            if (commandType == "TurnOn") return "Turn on";
            if (commandType == "TurnOff") return "Turn off";
            return commandType;   // Reboot
        }

        private static string NameOf(Dictionary<string, string> names, string mac)
        {
            return names.ContainsKey(mac) ? names[mac] : mac;
        }

        // Latest known display name for each device, taken from the events themselves.
        private static Dictionary<string, string> BuildNames(List<ActivityEvent> ordered)
        {
            var names = new Dictionary<string, string>();

            foreach (ActivityEvent e in ordered)
            {
                if (!string.IsNullOrEmpty(e.DeviceId) && !string.IsNullOrEmpty(e.DeviceName))
                {
                    names[e.DeviceId] = e.DeviceName;
                }
            }

            return names;
        }
    }
}