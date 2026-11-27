using PROG7312_POE_PT1_ST10434031.Wpf.Models;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace PROG7312_POE_PT1_ST10434031.Wpf
{
    // Talks to the Part 2 endpoints (devices, commands, undo, ingest).
    // Network failures are NOT swallowed: they surface as HttpRequestException /
    // TaskCanceledException so the global handler in App.xaml.cs can flip the
    // offline banner exactly like it does for Part 1.

    public static class StreamClient
    {
        private static readonly HttpClient Http = new HttpClient
        {
            BaseAddress = new Uri("http://localhost:5219"),
            Timeout = TimeSpan.FromSeconds(15)
        };

        private static readonly JsonSerializerOptions Json = BuildOptions();

        private static JsonSerializerOptions BuildOptions()
        {
            var options = new JsonSerializerOptions();
            options.PropertyNameCaseInsensitive = true;
            options.Converters.Add(new JsonStringEnumConverter());
            return options;
        }

        // ---------- Devices ----------

        public static async Task<List<DeviceDto>> GetDevicesAsync(string? search, string? status)
        {
            string url = "/api/devices";
            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(search))
            {
                parts.Add("search=" + Uri.EscapeDataString(search.Trim()));
            }
            if (!string.IsNullOrWhiteSpace(status) && status != "All")
            {
                parts.Add("status=" + Uri.EscapeDataString(status));
            }
            if (parts.Count > 0)
            {
                url += "?" + string.Join("&", parts);
            }

            HttpResponseMessage response = await Http.GetAsync(url);
            response.EnsureSuccessStatusCode();
            string body = await response.Content.ReadAsStringAsync();
            List<DeviceDto>? list = JsonSerializer.Deserialize<List<DeviceDto>>(body, Json);
            return list ?? new List<DeviceDto>();
        }

        // ---------- Stats ----------

        public static async Task<StreamStatsDto> GetStatsAsync()
        {
            HttpResponseMessage response = await Http.GetAsync("/api/stream/stats");
            response.EnsureSuccessStatusCode();
            string body = await response.Content.ReadAsStringAsync();
            StreamStatsDto? stats = JsonSerializer.Deserialize<StreamStatsDto>(body, Json);
            return stats ?? new StreamStatsDto();
        }

        // ---------- Timeline ----------

        public static async Task<List<TimelineEventDto>> GetTimelineAsync(int take)
        {
            HttpResponseMessage response = await Http.GetAsync("/api/timeline?take=" + take);
            response.EnsureSuccessStatusCode();
            string body = await response.Content.ReadAsStringAsync();
            List<TimelineEventDto>? list = JsonSerializer.Deserialize<List<TimelineEventDto>>(body, Json);
            return list ?? new List<TimelineEventDto>();
        }

        // ---------- Commands ----------

        public static async Task<CommandResultDto> SendCommandAsync(string mac, string type)
        {
            string payload = JsonSerializer.Serialize(new { type = type });
            var content = new StringContent(payload, Encoding.UTF8, "application/json");
            HttpResponseMessage response = await Http.PostAsync(
                "/api/devices/" + Uri.EscapeDataString(mac) + "/command", content);
            return await ReadResultAsync(response);
        }

        public static async Task<CommandResultDto> UndoLastAsync()
        {
            HttpResponseMessage response = await Http.PostAsync("/api/commands/undo", null);
            return await ReadResultAsync(response);
        }

        public static async Task<List<DeviceCommandDto>> GetCommandLogAsync()
        {
            HttpResponseMessage response = await Http.GetAsync("/api/commands");
            response.EnsureSuccessStatusCode();
            string body = await response.Content.ReadAsStringAsync();
            List<DeviceCommandDto>? list = JsonSerializer.Deserialize<List<DeviceCommandDto>>(body, Json);
            return list ?? new List<DeviceCommandDto>();
        }

        // The API answers 404 / 409 with a body too, so read the body whatever the status code is.
        private static async Task<CommandResultDto> ReadResultAsync(HttpResponseMessage response)
        {
            string body = await response.Content.ReadAsStringAsync();

            try
            {
                CommandResultDto? result = JsonSerializer.Deserialize<CommandResultDto>(body, Json);
                if (result != null && !string.IsNullOrEmpty(result.Message))
                {
                    return result;
                }
            }
            catch (JsonException)
            {
                // fall through to the generic result below
            }

            var fallback = new CommandResultDto();
            fallback.Success = response.IsSuccessStatusCode;
            fallback.Message = response.IsSuccessStatusCode ? "Done." : "Request failed (" + (int)response.StatusCode + ").";
            return fallback;
        }

        // ---------- Simulator ----------

        // Posts one packet to /api/ingest. Returns false on 429 (back-pressure) or any non-success.
        public static async Task<bool> SendPacketAsync(string deviceId, string metric, double value, string unit, int priority)
        {
            string payload = JsonSerializer.Serialize(new
            {
                deviceId = deviceId,
                metric = metric,
                value = value,
                unit = unit,
                priority = priority
            });
            var content = new StringContent(payload, Encoding.UTF8, "application/json");
            HttpResponseMessage response = await Http.PostAsync("/api/ingest", content);
            return response.IsSuccessStatusCode;
        }

        // ---------- Activity log and predictions ----------

        // Records a user action (search, command, undo, alert) for the predictive engine.
        // Failures are swallowed on purpose: losing a log line must never disturb the UI,
        // and the heartbeat already reports an offline API.
        public static async Task LogActivityAsync(string kind, string term, string deviceId, string deviceName, string commandType)
        {
            try
            {
                string payload = JsonSerializer.Serialize(new
                {
                    kind = kind,
                    term = term,
                    deviceId = deviceId,
                    deviceName = deviceName,
                    commandType = commandType
                });
                var content = new StringContent(payload, Encoding.UTF8, "application/json");
                await Http.PostAsync("/api/activity", content);
            }
            catch (HttpRequestException)
            {
                // ignore
            }
            catch (TaskCanceledException)
            {
                // ignore
            }
        }

        public static async Task<PredictionResultDto> GetPredictionsAsync(string? search, List<string> alertMacs)
        {
            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(search))
            {
                parts.Add("search=" + Uri.EscapeDataString(search.Trim()));
            }
            if (alertMacs.Count > 0)
            {
                parts.Add("alerts=" + Uri.EscapeDataString(string.Join(",", alertMacs)));
            }

            string url = "/api/predictions";
            if (parts.Count > 0)
            {
                url += "?" + string.Join("&", parts);
            }

            HttpResponseMessage response = await Http.GetAsync(url);
            response.EnsureSuccessStatusCode();
            string body = await response.Content.ReadAsStringAsync();
            PredictionResultDto? result = JsonSerializer.Deserialize<PredictionResultDto>(body, Json);
            return result ?? new PredictionResultDto();
        }
    }

}
