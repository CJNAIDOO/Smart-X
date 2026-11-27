using PROG7312_POE_PT1_ST10434031.Wpf.Models;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PROG7312_POE_PT1_ST10434031.Wpf
{
    // Talks to the Part 3 endpoints (topology, routes, node failures, AVL history).
    // Like StreamClient, network failures are NOT swallowed, so the offline banner still works.
    public static class TopologyClient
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

        // Topology

        public static async Task<TopologyDto> GetTopologyAsync()
        {
            HttpResponseMessage response = await Http.GetAsync("/api/topology");
            response.EnsureSuccessStatusCode();
            string body = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<TopologyDto>(body, Json) ?? new TopologyDto();
        }

        // Returns null when no mesh node has that MAC
        public static async Task<RouteDto?> GetRouteAsync(string mac)
        {
            HttpResponseMessage response = await Http.GetAsync("/api/topology/route/" + Uri.EscapeDataString(mac));
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();
            string body = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<RouteDto>(body, Json);
        }

        // Fails or repairs a node's radio. Returns the API's message (or its error).
        public static async Task<string> ToggleRadioAsync(string mac)
        {
            HttpResponseMessage response = await Http.PostAsync("/api/topology/nodes/" + Uri.EscapeDataString(mac) + "/toggle", null);
            string body = await response.Content.ReadAsStringAsync();
            return ReadMessage(body, response.IsSuccessStatusCode ? "Done." : "Request failed.");
        }

        public static async Task<int> RestoreAllAsync()
        {
            HttpResponseMessage response = await Http.PostAsync("/api/topology/restore", null);
            response.EnsureSuccessStatusCode();
            string body = await response.Content.ReadAsStringAsync();

            using JsonDocument doc = JsonDocument.Parse(body);
            return doc.RootElement.TryGetProperty("restored", out JsonElement restored) ? restored.GetInt32() : 0;
        }

        // AVL history

        // Range query for one sensor. 
        // Returns the result, or null with an error message (unknown device / bad range).
        public static async Task<(HistoryQueryDto? result, string error)> GetHistoryAsync(string mac, DateTime fromUtc, DateTime toUtc, int max)
        {
            string url = "/api/history/" + Uri.EscapeDataString(mac)
                         + "?from=" + Uri.EscapeDataString(fromUtc.ToString("o", CultureInfo.InvariantCulture))
                         + "&to=" + Uri.EscapeDataString(toUtc.ToString("o", CultureInfo.InvariantCulture))
                         + "&max=" + max;

            HttpResponseMessage response = await Http.GetAsync(url);
            string body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                return (null, ReadMessage(body, "History request failed (" + (int)response.StatusCode + ")."));
            }

            return (JsonSerializer.Deserialize<HistoryQueryDto>(body, Json), "");
        }

        // Pulls message or error out of a small JSON reply
        private static string ReadMessage(string body, string fallback)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("message", out JsonElement message))
                {
                    return message.GetString() ?? fallback;
                }
                if (doc.RootElement.TryGetProperty("error", out JsonElement error))
                {
                    return error.GetString() ?? fallback;
                }
            }
            catch (JsonException)
            {
                // fall through
            }

            return fallback;
        }
    }
}