using System.Collections.ObjectModel;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace PROG7312_POE_PT1_ST10434031.Wpf;

public partial class IngestionView : UserControl, INavigableView
{
    //Matches standard colon-separated MAC address format, used for CLIENT-SIDE VALIDATION before a registration request is sent to the API.
    private static readonly Regex MacAddressPattern = new(@"^([0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}$");

    private readonly ApiClient _api = MainWindow.Api;

    //code attribution
    //The ObservableCollection bound to the list was adapted from
    //Microsoft Learn - How to: Create and Bind to an ObservableCollection
    //https://learn.microsoft.com/en-us/dotnet/desktop/wpf/data/how-to-create-and-bind-to-an-observablecollection
    //Microsoft

    //Bound directly to the UI - ObservableCollection so the grid/lists update automatically whenever items are added/removed/cleared.
    private readonly ObservableCollection<TelemetryRow> _telemetry = new();
    private readonly ObservableCollection<Sensor> _sensors = new();
    private readonly ObservableCollection<EngagementLogEntry> _engagementFeed = new();

    //Tracks which DeviceId+Metric pairs were already anomalous as of the last poll, so a new engagement event is only logged the moment
    //a reading FIRST crosses into anomaly state - not on every single 3-second refresh while it stays anomalous.
    private readonly HashSet<string> _previouslyAnomalous = new();

    //Drives the live polling loop - fires every 3 seconds for as long as this view is loaded.
    private readonly DispatcherTimer _pollTimer = new() { Interval = TimeSpan.FromSeconds(3) };

    public IngestionView()
    {
        InitializeComponent();

        //Wire up each UI list/grid to its backing ObservableCollection.
        TelemetryGrid.ItemsSource = _telemetry;
        SensorSelectCombo.ItemsSource = _sensors;
        EngagementList.ItemsSource = _engagementFeed;

        //The timer only refreshes telemetry; MainWindow starts and stops it through OnActivated / OnDeactivated below.
        _pollTimer.Tick += async (_, _) => await RefreshTelemetryAsync();
    }

    //True once the first full load has succeeded; if the API was down at first, the load is retried on the next activation.
    private bool _hasLoadedOnce;

    //Called by MainWindow every time this screen is shown (including after the API reconnects).
    public async void OnActivated()
    {
        _pollTimer.Start();

        try
        {
            if (!_hasLoadedOnce)
            {
                await InitialLoadAsync();
                _hasLoadedOnce = true;
            }
            else
            {
                await RefreshTelemetryAsync();
            }
        }
        catch (HttpRequestException)
        {
            //API offline: MainWindow's banner already tells the user, and the next activation retries.
        }
        catch (TaskCanceledException)
        {
        }
    }

    //Called by MainWindow when the user leaves this screen, so polling stops while it is hidden.
    public void OnDeactivated()
    {
        _pollTimer.Stop();
    }

    // Runs once when the view first loads: populates the sensor list,the telemetry grid, the engagement feed, and the operator overloading demo panel.
    private async Task InitialLoadAsync()
    {
        await RefreshSensorsAsync();
        await RefreshTelemetryAsync();
        await RefreshEngagementFeedAsync();
        await RefreshPowerSummaryAsync();
    }

    //Re-fetches the full sensor list from the API.
    //Preserves whichever sensor was previously selected in SensorSelectCombo (by MAC address) across the refresh, instead of resetting the selection
    //back to the top every time
    private async Task RefreshSensorsAsync()
    {
        string? previouslySelectedMac = (SensorSelectCombo.SelectedItem as Sensor)?.MacAddress;

        List<Sensor> sensors = await _api.GetSensorsAsync();
        _sensors.Clear();
        foreach (Sensor s in sensors)
            _sensors.Add(s);

        //Re-select the same sensor by MAC if it still exists, otherwise fall back to the first one in the list (or none, if empty).
        Sensor? toReselect = previouslySelectedMac is not null
            ? _sensors.FirstOrDefault(s => s.MacAddress == previouslySelectedMac)
            : null;

        SensorSelectCombo.SelectedItem = toReselect ?? (_sensors.Count > 0 ? _sensors[0] : null);
        UpdateAttachmentsList();
    }

    //Refreshes AttachmentsList to show whatever's on the currently selected sensor
    private void UpdateAttachmentsList()
    {
        AttachmentsList.ItemsSource = (SensorSelectCombo.SelectedItem as Sensor)?.Attachments;
    }

    //Fired when the user picks a different sensor in the evidencepanel's dropdown
    private void SensorSelectCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateAttachmentsList();
    }

    //The core of the DYNAMIC ENGAGEMENT feature. Called every 3 seconds by _pollTimer. Fetches fresh telemetry
    //detects any reading that has just BECOME anomalous (implementing the chosen Task 1 strategy: proactive threshold-based alerting)
    //logs a real event for it, then re-sorts the grid so anomalies float to the top.
    private async Task RefreshTelemetryAsync()
    {
        List<TelemetryRow> rows = await _api.GetTelemetryAsync();

        foreach (TelemetryRow row in rows)
        {
            string key = $"{row.DeviceId}:{row.Metric}";
            if (row.IsAnomaly && !_previouslyAnomalous.Contains(key))
            {
                //This specific reading just crossed into anomaly state for the first time
                //log a real engagement event, not just a colour change on screen.
                await _api.LogEngagementAsync(new EngagementLogEntry
                {
                    DeviceId = row.DeviceId,
                    EventType = "AnomalyDetected",
                    Detail = $"{row.Metric} on {row.DeviceId} flagged as anomalous ({row.DisplayValue}{row.Unit})"
                });
                _previouslyAnomalous.Add(key);
            }
            else if (!row.IsAnomaly && _previouslyAnomalous.Contains(key))
            {
                //Reading has recovered back to normal
                //stop tracking it as anomalous, so a future re-trigger logs a new event.
                _previouslyAnomalous.Remove(key);
            }
        }

        //ANOMALY-FIRST SORT: the visual heart of the chosen engagement strategy - anomalous readings are always pinned above normal ones
        var ordered = rows.OrderByDescending(r => r.IsAnomaly).ToList();

        _telemetry.Clear();
        foreach (TelemetryRow row in ordered)
            _telemetry.Add(row);

        //Only bother refresh the engagement feed if something anomalous is actually present this poll
        //to avoid an unnecessary API call on every single tick when nothing's wrong.
        if (_telemetry.Any(r => r.IsAnomaly))
            await RefreshEngagementFeedAsync();
    }

    //Pulls the most recent engagement events from the API and displays them in the Engagement Activity Feed list.
    private async Task RefreshEngagementFeedAsync()
    {
        List<EngagementLogEntry> log = await _api.GetEngagementLogAsync();
        _engagementFeed.Clear();
        foreach (EngagementLogEntry entry in log)
            _engagementFeed.Add(entry);
    }

    //Fired when the user picks a Zone in the registration form.
    //Populates RoomCombo with only the sub-zones that genuinely nest under the selected zone, mirroring the tree structure seeded in
    //InMemoryStore on the API side
    private void ZoneCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RoomCombo.Items.Clear();
        string? zone = (ZoneCombo.SelectedItem as ComboBoxItem)?.Content?.ToString();

        if (zone == "Zone 1")
        {
            RoomCombo.Items.Add(new ComboBoxItem { Content = "Sub-Zone B" });
            RoomCombo.Items.Add(new ComboBoxItem { Content = "Sub-Zone C" });
        }
        else if (zone == "Zone 2")
        {
            RoomCombo.Items.Add(new ComboBoxItem { Content = "Sub-Zone D" });
        }
    }

    //Handles the "Register Sensor" button.
    //Performs CLIENT-SIDE VALIDATION (required fields, MAC format) before contacting the API
    //the API re-validates everything independently too
    private async void RegisterSensor_Click(object sender, RoutedEventArgs e)
    {
        string mac = MacBox.Text.Trim();
        string name = NameBox.Text.Trim();
        string zone = (ZoneCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "";
        string room = (RoomCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "";
        string node = NodeBox.Text.Trim();
        SensorCategory category = (SensorCategory)CategoryCombo.SelectedIndex;

        if (string.IsNullOrWhiteSpace(mac) || string.IsNullOrWhiteSpace(zone) || string.IsNullOrWhiteSpace(room))
        {
            SetStatus(RegisterStatusText, "MAC address, Zone and Room are required.", isError: true);
            return;
        }

        if (!MacAddressPattern.IsMatch(mac))
        {
            SetStatus(RegisterStatusText, "MAC address must be in the format XX:XX:XX:XX:XX:XX (hex pairs), e.g. 24:6F:28:AA:01:01.", isError: true);
            return;
        }

        var sensor = new Sensor
        {
            MacAddress = mac,
            Name = name,
            Zone = zone,
            Room = room,
            Node = node,
            Category = category
        };

        HttpResponseMessage response = await _api.RegisterSensorAsync(sensor);
        string body = await response.Content.ReadAsStringAsync();

        if (response.IsSuccessStatusCode)
        {
            SetStatus(RegisterStatusText, "Sensor registered successfully.", isError: false);
            await RefreshSensorsAsync();
        }
        else
        {
            //Surfaces the API's own error message directly rather than a generic failure string to let the user see exactly why it failed.
            SetStatus(RegisterStatusText, $"Registration failed: {body}", isError: true);
        }
    }

    //Colours a status message green on success or red on error
    private static void SetStatus(TextBlock target, string message, bool isError)
    {
        target.Text = message;
        target.Foreground = new SolidColorBrush(isError ? Color.FromRgb(0xE8, 0x5D, 0x4A) : Color.FromRgb(0x4C, 0xC9, 0x7C));
    }

    //Handles "Choose File & Upload" in the evidence panel. Opens a native OpenFileDialog restricted to the file types the API
    //accepts, then uploads whatever was chosen against the currentlyselected sensor.
    private async void UploadEvidence_Click(object sender, RoutedEventArgs e)
    {
        if (SensorSelectCombo.SelectedItem is not Sensor selected)
        {
            SetStatus(UploadStatusText, "Select a sensor first.", isError: true);
            return;
        }

        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Allowed files (*.jpg;*.jpeg;*.png;*.pdf;*.log;*.txt)|*.jpg;*.jpeg;*.png;*.pdf;*.log;*.txt"
        };

        if (dialog.ShowDialog() != true)
            return; //user cancelled the dialog

        UploadStatusText.Text = "Uploading...";
        UploadStatusText.Foreground = SystemColors.ControlTextBrush;
        HttpResponseMessage response = await _api.UploadEvidenceAsync(selected.MacAddress, dialog.FileName);

        if (response.IsSuccessStatusCode)
        {
            SetStatus(UploadStatusText, $"Uploaded: {System.IO.Path.GetFileName(dialog.FileName)}", isError: false);           
            //Refresh so the newly uploaded AttachmentRecord appears in AttachmentsList immediately.
            await RefreshSensorsAsync();
        }
        else
        {
            SetStatus(UploadStatusText, $"Upload failed: {await response.Content.ReadAsStringAsync()}", isError: true);
        }
    }

    //Handles the "View" button on an individual attachment row.
    private async void ViewAttachment_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not AttachmentRecord record)
            return;
        if (SensorSelectCombo.SelectedItem is not Sensor selected)
            return;

        byte[]? data = await _api.DownloadEvidenceAsync(selected.MacAddress, record.SavedName);
        if (data is null)
        {
            SetStatus(UploadStatusText, "Could not download attachment.", isError: true);
            return;
        }

        string tempPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), record.OriginalName);
        await System.IO.File.WriteAllBytesAsync(tempPath, data);

        var psi = new System.Diagnostics.ProcessStartInfo(tempPath) { UseShellExecute = true };
        System.Diagnostics.Process.Start(psi);
    }
    
    //Handles the "Delete" button on an individual attachment row.
    //Tells the API to remove both the file on disk and its tracking record
    //Refreshes the list so it disappears from the UI immediately.
    private async void DeleteAttachment_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not AttachmentRecord record)
            return;
        if (SensorSelectCombo.SelectedItem is not Sensor selected)
            return;

        HttpResponseMessage response = await _api.DeleteEvidenceAsync(selected.MacAddress, record.SavedName);

        if (response.IsSuccessStatusCode)
        {
            SetStatus(UploadStatusText, $"Deleted: {record.OriginalName}", isError: false);
            await RefreshSensorsAsync();
        }
        else
        {
            SetStatus(UploadStatusText, "Delete failed.", isError: true);
        }
    }

    //Handles "< Back to menu"
    //Hands navigation back to MainWindow, which swaps MainContent back to the LandingView.
    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow main)
            main.NavigateToLanding();
    }

    //Calls GET /api/power/aggregate and displays the result
    private async Task RefreshPowerSummaryAsync()
    {
        PowerAggregateResult? result = await _api.GetPowerAggregateAsync();
        if (result is null)
        {
            PowerSummaryText.Text = "Could not reach /api/power/aggregate.";
            return;
        }

        PowerSummaryText.Text =
            $"Meter1 = {result.Meter1}W, Meter2 = {result.Meter2}W  |  " +
            $"Meter3 = Meter1 + Meter2 = {result.Meter3}W  |  " +
            $"Delta (Meter1 - Meter2) = {result.Delta}W  |  " +
            $"Meter1 > Meter2: {result.Meter1DrawsMore}";
    }

    //Handles the "Recalculate Meters" button
    //Simply re-runs the operator overloading demo with a fresh pair of random readings.
    private async void RecalculatePower_Click(object sender, RoutedEventArgs e)
    {
        await RefreshPowerSummaryAsync();
    }
}