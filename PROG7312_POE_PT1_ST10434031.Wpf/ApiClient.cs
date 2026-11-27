// Thin wrapper around HttpClient so views don't repeat base-address /
// error-handling logic. One instance shared for the app's lifetime.
using System.IO;
using System.Net.Http;
using System.Net.Http.Json;

namespace PROG7312_POE_PT1_ST10434031.Wpf;

public class ApiClient
{
    private readonly HttpClient _http;

    public ApiClient(string baseUrl)
    {
        //code attribution
        //Creating one reusable HttpClient with a base address and timeout was adapted from
        //Microsoft Learn - HttpClient guidelines for .NET
        //https://learn.microsoft.com/en-us/dotnet/fundamentals/networking/http/httpclient-guidelines
        //Microsoft
        // A timeout means a hung API fails fast instead of freezing a screen for 100 seconds.
        _http = new HttpClient { BaseAddress = new Uri(baseUrl), Timeout = TimeSpan.FromSeconds(15) };
    }

    // GET / - lightweight health check used by MainWindow's heartbeat. Never throws: returns false when the API is unreachable.
    public async Task<bool> PingAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            HttpResponseMessage response = await _http.GetAsync("", cts.Token);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException)
        {
            return false;
        }
    }

    // GET /api/telemetry - current simulated readings for every registered sensor, generated fresh on each call.
    public async Task<List<TelemetryRow>> GetTelemetryAsync() =>
        await _http.GetFromJsonAsync<List<TelemetryRow>>("api/telemetry") ?? new();

    // GET /api/sensors - all currently registered sensors, including each one's Attachments list.
    public async Task<List<Sensor>> GetSensorsAsync() =>
        await _http.GetFromJsonAsync<List<Sensor>>("api/sensors") ?? new();

    // POST /api/sensors - registers a new sensor. The API validates the MAC format, checks for duplicates, and recursively validates the
    // Zone/Room against the facility hierarchy before accepting it.
    public async Task<HttpResponseMessage> RegisterSensorAsync(Sensor sensor) =>
        await _http.PostAsJsonAsync("api/sensors", sensor);

    // POST /api/sensors/{mac}/batch - not currently wired into the UI, kept for completeness/future use: triggers the API to generate one
    // new jagged-array batch of historical readings for a given sensor.
    public async Task<HttpResponseMessage> PostBatchAsync(string mac) =>
        await _http.PostAsync($"api/sensors/{mac}/batch", null);

    // GET /api/sensors/{mac}/history - not currently wired into the UI, kept for completeness/future use: retrieves the jagged-array
    // history batches recorded for a given sensor.
    public async Task<List<float[]>> GetHistoryAsync(string mac) =>
        await _http.GetFromJsonAsync<List<float[]>>($"api/sensors/{mac}/history") ?? new();

    // GET /api/power/aggregate - the OPERATOR OVERLOADING demo endpoint;returns the result of +, -, and > all applied to two PowerReading instances server-side.
    public async Task<PowerAggregateResult?> GetPowerAggregateAsync() =>
        await _http.GetFromJsonAsync<PowerAggregateResult>("api/power/aggregate");

    // POST /api/sensors/{mac}/evidence - uploads a file as multipart form data. Reads the file from disk at filePath and streams it directly into the request 
    public async Task<HttpResponseMessage> UploadEvidenceAsync(string mac, string filePath)
    {
        using var form = new MultipartFormDataContent();
        await using FileStream stream = File.OpenRead(filePath);
        using var fileContent = new StreamContent(stream);
        form.Add(fileContent, "file", Path.GetFileName(filePath));
        return await _http.PostAsync($"api/sensors/{mac}/evidence", form);
    }

    // GET /api/sensors/{mac}/evidence/{savedName}
    // Downloads a specific attachment's raw bytes, so the client can save and open it locally with the OS's default viewer.
    public async Task<byte[]?> DownloadEvidenceAsync(string mac, string savedName)
    {
        HttpResponseMessage response = await _http.GetAsync($"api/sensors/{mac}/evidence/{savedName}");
        return response.IsSuccessStatusCode ? await response.Content.ReadAsByteArrayAsync() : null;
    }

    // DELETE /api/sensors/{mac}/evidence/{savedName} - removes the file from disk and its AttachmentRecord from the sensor's list, server-side.
    public async Task<HttpResponseMessage> DeleteEvidenceAsync(string mac, string savedName) =>
        await _http.DeleteAsync($"api/sensors/{mac}/evidence/{savedName}");


    // POST /api/engagement/log - records one engagement event.
    // Called automatically whenever a telemetry reading first crosses into an
    // anomalous state, implementing the chosen Task 1 engagement strategy.
    public async Task<HttpResponseMessage> LogEngagementAsync(EngagementLogEntry entry) =>
        await _http.PostAsJsonAsync("api/engagement/log", entry);

    // GET /api/engagement/log - the most recent 20 engagement events, used to populate the Engagement Activity Feed.
    public async Task<List<EngagementLogEntry>> GetEngagementLogAsync() =>
        await _http.GetFromJsonAsync<List<EngagementLogEntry>>("api/engagement/log") ?? new();
}