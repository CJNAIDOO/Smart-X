using PROG7312_POE_PT1_ST10434031.Wpf.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace PROG7312_POE_PT1_ST10434031.Wpf
{
    // Pillar 2: live device table, packet lanes, commands, undo and the predictive engine panels.
    // Polls the API once a second while this view is the active screen.
    public partial class CommandStreamView : UserControl, INavigableView
    {
        // Raised when the user presses Back. MainWindow handles it.
        public event EventHandler? BackRequested;

        private readonly DispatcherTimer _timer;
        private List<DeviceDto> _allDevices = new List<DeviceDto>();
        private string? _selectedMac;
        private string? _alertMac;
        private bool _refreshing;
        private bool _updatingGrid;

        // Devices whose alert the user has dismissed (cleared once the device leaves Error)
        private readonly HashSet<string> _dismissedAlerts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // ----- Device simulator -----
        private readonly DispatcherTimer _simTimer;
        private int _simTick;   // counts simulator ticks so traffic can come in waves
        private readonly Random _rng = new Random();
        private readonly HashSet<string> _silenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _simRunning;
        private bool _simBusy;
        private int _simSent;
        private int _simRejected;

        // ----- Predictive engine -----
        private readonly DispatcherTimer _searchLogTimer;           // debounces typing before a search is logged
        private string _lastLoggedSearch = "";
        private readonly HashSet<string> _knownErrors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _firstRefreshDone;                             // alerts that already existed at launch are not logged as new
        private int _predictionTicks;
        private bool _predicting;
        private string _lastTimelineKey = "";   // skips redraws when nothing new arrived, so scrolling is not reset

        public CommandStreamView()
        {
            InitializeComponent();

            //code attribution
            //The DispatcherTimer polling loop was adapted from
            //Microsoft Learn - DispatcherTimer Class
            //https://learn.microsoft.com/en-us/dotnet/api/system.windows.threading.dispatchertimer
            //Microsoft
            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.Tick += Timer_Tick;

            _simTimer = new DispatcherTimer();
            _simTimer.Interval = TimeSpan.FromMilliseconds(1000);
            _simTimer.Tick += SimTimer_Tick;

            _searchLogTimer = new DispatcherTimer();
            _searchLogTimer.Interval = TimeSpan.FromMilliseconds(800);
            _searchLogTimer.Tick += SearchLogTimer_Tick;
        }

        // ===== INavigableView lifecycle =====

        public void OnActivated()
        {
            _timer.Start();
            _ = RefreshAsync();
        }

        public void OnDeactivated()
        {
            _timer.Stop();
        }

        private async void Timer_Tick(object? sender, EventArgs e)
        {
            await RefreshAsync();
        }

        // ===== Polling =====

        private async Task RefreshAsync()
        {
            if (_refreshing)
            {
                return;   // a previous tick is still in flight, skip this one
            }

            _refreshing = true;
            try
            {
                StreamStatsDto stats = await StreamClient.GetStatsAsync();
                List<DeviceDto> devices = await StreamClient.GetDevicesAsync(null, null);
                List<DeviceCommandDto> log = await StreamClient.GetCommandLogAsync();
                List<TimelineEventDto> timeline = await StreamClient.GetTimelineAsync(25);

                _allDevices = devices;
                ShowStats(stats);
                ApplyFilter();
                UpdateBanner();
                ShowUndoLog(log);
                ShowTimeline(timeline);
                ShowTrackedNodes();

                // Refresh the predictions on the first tick and then every 5 seconds
                _predictionTicks++;
                if (_predictionTicks % 5 == 1)
                {
                    _ = RefreshPredictionsAsync();
                }
            }
            catch (HttpRequestException)
            {
                // API is down: MainWindow's heartbeat shows the offline banner, so stay quiet here.
            }
            catch (TaskCanceledException)
            {
                // Timed out, same story.
            }
            finally
            {
                _refreshing = false;
            }
        }

        // ===== Rendering =====

        private void ShowStats(StreamStatsDto stats)
        {
            CriticalDepthText.Text = stats.CriticalQueueDepth.ToString();
            StandardDepthText.Text = stats.StandardQueueDepth.ToString();
            CriticalBar.Value = Math.Min(stats.CriticalQueueDepth, CriticalBar.Maximum);
            StandardBar.Value = Math.Min(stats.StandardQueueDepth, StandardBar.Maximum);

            ProcessedText.Text = stats.TotalProcessed.ToString();
            ErrorNodesText.Text = stats.ActiveErrorNodes.ToString();
            UndoDepthText.Text = stats.UndoDepth.ToString();
        }

        // Applies the search box and status filter to the cached device list.
        private void ApplyFilter()
        {
            string term = SearchBox.Text.Trim();
            string status = "All";
            var chosen = StatusFilter.SelectedItem as ComboBoxItem;
            if (chosen != null && chosen.Content != null)
            {
                status = chosen.Content.ToString() ?? "All";
            }

            var filtered = new List<DeviceDto>();
            foreach (DeviceDto d in _allDevices)
            {
                if (status != "All" && d.Status != status)
                {
                    continue;
                }

                if (term.Length > 0)
                {
                    bool match =
                        d.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        d.MacAddress.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        d.Zone.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        d.Room.Contains(term, StringComparison.OrdinalIgnoreCase);
                    if (!match)
                    {
                        continue;
                    }
                }

                filtered.Add(d);
            }

            // Rebuild the grid but keep the user's selection
            _updatingGrid = true;
            DeviceGrid.ItemsSource = filtered;
            DeviceDto? keep = filtered.FirstOrDefault(d => d.MacAddress == _selectedMac);
            DeviceGrid.SelectedItem = keep;
            _updatingGrid = false;

            DeviceCountText.Text = "Showing " + filtered.Count + " of " + _allDevices.Count + " devices";
            UpdateCommandPanel();
        }

        private void UpdateCommandPanel()
        {
            DeviceDto? device = _allDevices.FirstOrDefault(d => d.MacAddress == _selectedMac);

            if (device == null)
            {
                SelectedDeviceText.Text = "Select a device in the table";
                RebootButton.IsEnabled = false;
                TurnOnButton.IsEnabled = false;
                TurnOffButton.IsEnabled = false;
                return;
            }

            SelectedDeviceText.Text = device.Name + "  (" + device.MacAddress + ")  -  " + device.StatusLabel;
            RebootButton.IsEnabled = true;
            TurnOnButton.IsEnabled = !device.IsPoweredOn;
            TurnOffButton.IsEnabled = device.IsPoweredOn;
        }

        private void UpdateBanner()
        {
            var errorMacs = new HashSet<string>(
                _allDevices.Where(d => d.Status == "Error").Select(d => d.MacAddress),
                StringComparer.OrdinalIgnoreCase);

            // Forget dismissals for devices that have recovered, so a new alert shows again
            _dismissedAlerts.RemoveWhere(mac => !errorMacs.Contains(mac));

            // Log each NEW alert once for the predictive engine
            _knownErrors.RemoveWhere(mac => !errorMacs.Contains(mac));
            foreach (DeviceDto d in _allDevices)
            {
                if (d.Status != "Error")
                {
                    continue;
                }

                bool isNew = _knownErrors.Add(d.MacAddress);
                if (isNew && _firstRefreshDone)
                {
                    _ = StreamClient.LogActivityAsync("alert", "", d.MacAddress, d.Name, "");
                }
            }
            _firstRefreshDone = true;

            DeviceDto? alert = _allDevices.FirstOrDefault(
                d => d.Status == "Error" && !_dismissedAlerts.Contains(d.MacAddress));

            if (alert == null)
            {
                AlertBanner.Visibility = Visibility.Collapsed;
                _alertMac = null;
                return;
            }

            _alertMac = alert.MacAddress;
            AlertText.Text = alert.Name + " (" + alert.Zone + ", " + alert.Room + ") reported "
                             + alert.LastReading + ". The device is flagged as in error.";
            AlertBanner.Visibility = Visibility.Visible;
        }

        private void ShowUndoLog(List<DeviceCommandDto> log)
        {
            List<DeviceCommandDto> sorted = log.OrderByDescending(c => c.IssuedAt).ToList();

            // The newest command that has not been undone is what "Undo last" will revert
            DeviceCommandDto? next = sorted.FirstOrDefault(c => !c.Undone);
            if (next != null)
            {
                next.IsNextUndo = true;
            }

            UndoList.ItemsSource = sorted;
            UndoButton.IsEnabled = next != null;
        }

        // Shows the newest processed packets from the SortedDictionary timeline.
        private void ShowTimeline(List<TimelineEventDto> timeline)
        {
            // Only redraw when something new arrived, otherwise the list jumps back to the top every second
            string key = timeline.Count + "|" + (timeline.Count > 0 ? timeline[0].Timestamp.Ticks : 0);
            if (key == _lastTimelineKey)
            {
                return;
            }
            _lastTimelineKey = key;

            TimelineList.ItemsSource = timeline;
            TimelineEmptyText.Visibility = timeline.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // Lists every device currently in the error or disconnected set.
        private void ShowTrackedNodes()
        {
            List<DeviceDto> tracked = _allDevices
                .Where(d => d.Status == "Error" || d.Status == "Disconnected")
                .OrderBy(d => d.Name)
                .ToList();

            TrackedList.ItemsSource = tracked;
            TrackedEmptyText.Visibility = tracked.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            TrackedCountText.Text = tracked.Count + (tracked.Count == 1 ? " device tracked" : " devices tracked");
        }

        // ===== Events: filters and selection =====

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsLoaded) return;
            ApplyFilter();

            // Wait until the user pauses typing before logging the search
            _searchLogTimer.Stop();
            _searchLogTimer.Start();
        }

        private void StatusFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            ApplyFilter();
        }

        private void DeviceGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updatingGrid) return;

            var picked = DeviceGrid.SelectedItem as DeviceDto;
            _selectedMac = picked == null ? null : picked.MacAddress;
            UpdateCommandPanel();
        }

        // ===== Events: commands =====

        private async void Reboot_Click(object sender, RoutedEventArgs e)
        {
            await RunCommandAsync(_selectedMac, "Reboot");
        }

        private async void TurnOn_Click(object sender, RoutedEventArgs e)
        {
            await RunCommandAsync(_selectedMac, "TurnOn");
        }

        private async void TurnOff_Click(object sender, RoutedEventArgs e)
        {
            await RunCommandAsync(_selectedMac, "TurnOff");
        }

        private async void RebootAlert_Click(object sender, RoutedEventArgs e)
        {
            await RunCommandAsync(_alertMac, "Reboot");
        }

        private void DismissAlert_Click(object sender, RoutedEventArgs e)
        {
            if (_alertMac != null)
            {
                _dismissedAlerts.Add(_alertMac);
            }
            AlertBanner.Visibility = Visibility.Collapsed;
        }

        private async void Undo_Click(object sender, RoutedEventArgs e)
        {
            // Remember which command is about to be reverted so the undo can be logged against it
            var shown = UndoList.ItemsSource as List<DeviceCommandDto>;
            DeviceCommandDto? target = shown == null ? null : shown.FirstOrDefault(c => c.IsNextUndo);

            try
            {
                CommandResultDto result = await StreamClient.UndoLastAsync();
                ShowResult(result.Success, result.Message);

                if (result.Success && target != null)
                {
                    DeviceDto? device = _allDevices.FirstOrDefault(d => d.MacAddress == target.DeviceId);
                    string name = device == null ? "" : device.Name;
                    await StreamClient.LogActivityAsync("undo", "", target.DeviceId, name, target.Type);
                    _ = RefreshPredictionsAsync();
                }
            }
            catch (HttpRequestException)
            {
                ShowResult(false, "Cannot reach the API.");
            }
            catch (TaskCanceledException)
            {
                ShowResult(false, "The API did not answer in time.");
            }

            await RefreshAsync();
        }

        private async Task RunCommandAsync(string? mac, string type)
        {
            if (mac == null)
            {
                return;
            }

            try
            {
                CommandResultDto result = await StreamClient.SendCommandAsync(mac, type);
                ShowResult(result.Success, result.Message);

                // Only commands that really happened teach the engine anything
                if (result.Success)
                {
                    DeviceDto? device = _allDevices.FirstOrDefault(d => d.MacAddress == mac);
                    string name = device == null ? "" : device.Name;
                    await StreamClient.LogActivityAsync("command", "", mac, name, type);
                    _ = RefreshPredictionsAsync();
                }
            }
            catch (HttpRequestException)
            {
                ShowResult(false, "Cannot reach the API.");
            }
            catch (TaskCanceledException)
            {
                ShowResult(false, "The API did not answer in time.");
            }

            await RefreshAsync();
        }

        private void ShowResult(bool success, string message)
        {
            string key = success ? "OnlineFgBrush" : "ErrorFgBrush";
            CommandResultText.Foreground = (Brush)FindResource(key);
            CommandResultText.Text = message;
        }

        // ===== Predictive engine =====

        // Fires 800 ms after the user stops typing: logs the search, then refreshes suggestions.
        private async void SearchLogTimer_Tick(object? sender, EventArgs e)
        {
            _searchLogTimer.Stop();

            string term = SearchBox.Text.Trim().ToLowerInvariant();

            if (term.Length < 2)
            {
                _lastLoggedSearch = "";   // searching the same word again later should count again
            }
            else if (term != _lastLoggedSearch)
            {
                _lastLoggedSearch = term;
                await StreamClient.LogActivityAsync("search", term, "", "", "");
            }

            await RefreshPredictionsAsync();
        }

        private async Task RefreshPredictionsAsync()
        {
            if (_predicting)
            {
                return;
            }

            _predicting = true;
            try
            {
                // Tell the engine which devices are in error right now, and what is typed in the search box
                List<string> alerts = _allDevices
                    .Where(d => d.Status == "Error")
                    .Select(d => d.MacAddress)
                    .ToList();

                PredictionResultDto result = await StreamClient.GetPredictionsAsync(SearchBox.Text.Trim(), alerts);

                SuggestionList.ItemsSource = result.Suggestions;
                SuggestionEmptyText.Visibility = result.Suggestions.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                InsightList.ItemsSource = result.Insights;
                PredictionCountText.Text = "Learned from " + result.EventCount + " recorded actions";
            }
            catch (HttpRequestException)
            {
                // offline: keep showing the last predictions
            }
            catch (TaskCanceledException)
            {
                // timed out: keep showing the last predictions
            }
            finally
            {
                _predicting = false;
            }
        }

        // One click performs the suggestion: a search fills the box, a command runs on its device.
        private async void Suggestion_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var suggestion = button == null ? null : button.DataContext as SuggestionDto;
            if (suggestion == null)
            {
                return;
            }

            if (suggestion.Kind == "search")
            {
                // Acting on a suggestion is not a fresh search, so mark it as already logged
                _lastLoggedSearch = suggestion.Term.ToLowerInvariant();
                SearchBox.Text = suggestion.Term;
                return;
            }

            _selectedMac = suggestion.DeviceId;
            ApplyFilter();   // re-selects the device in the table
            await RunCommandAsync(suggestion.DeviceId, suggestion.CommandType);
        }

        // ===== Device simulator =====

        private void SimToggle_Click(object sender, RoutedEventArgs e)
        {
            if (_simRunning)
            {
                _simTimer.Stop();
                _simRunning = false;
                SimToggleButton.Content = "Start simulator";
                SimStatusText.Text = "Stopped. " + _simSent + " packets sent this session.";
            }
            else
            {
                _simSent = 0;
                _simRejected = 0;
                _simTick = 0;
                _simRunning = true;
                _simTimer.Start();
                SimToggleButton.Content = "Stop simulator";
                SimStatusText.Text = "Running: traffic comes in waves";
            }
        }

        // Traffic comes in waves: 3 busy ticks (8 readings per device, about 24 packets a second)
        // followed by 7 quiet ticks (1 reading per device, about 3 a second).
        // The processor handles 10 packets a second, so a backlog builds in the routine queue
        // during the busy ticks and then drains, instead of the queue always sitting at 0.
        private async void SimTimer_Tick(object? sender, EventArgs e)
        {
            if (_simBusy)
            {
                return;   // previous batch still sending
            }

            _simBusy = true;
            try
            {
                bool busyTick = (_simTick % 10) < 3;
                int readingsPerDevice = busyTick ? 8 : 1;
                _simTick++;

                List<Task<bool>> sends = new List<Task<bool>>();

                foreach (DeviceDto device in _allDevices.ToList())
                {
                    if (!device.IsPoweredOn) continue;                    // a powered-off device sends nothing
                    if (_silenced.Contains(device.MacAddress)) continue;  // silenced: lets it time out to Disconnected

                    for (int i = 0; i < readingsPerDevice; i++)
                    {
                        string metric;
                        string unit;
                        double value = NextNormalReading(device.Category, out metric, out unit);

                        sends.Add(StreamClient.SendPacketAsync(device.MacAddress, metric, value, unit, 1));
                    }
                }

                bool[] results = await Task.WhenAll(sends);
                int accepted = results.Count(r => r);

                _simSent += accepted;
                _simRejected += results.Length - accepted;   // 429: the standard queue hit its back-pressure limit

                string text = "Running: " + _simSent + " packets sent";
                if (busyTick)
                {
                    text += " (traffic spike)";
                }
                if (_simRejected > 0)
                {
                    text += ", " + _simRejected + " rejected (queue full)";
                }
                if (_silenced.Count > 0)
                {
                    text += ", " + _silenced.Count + " device(s) silenced";
                }
                SimStatusText.Text = text;
            }
            catch (HttpRequestException)
            {
                SimStatusText.Text = "API unreachable. The simulator will resume when it is back.";
            }
            catch (TaskCanceledException)
            {
                SimStatusText.Text = "API timed out. Retrying...";
            }
            finally
            {
                _simBusy = false;
            }
        }

        // Category 0 = moisture sensor, 1 = power meter, 2 = valve (matches the seeded devices).
        // Normal ranges stay clear of the API's escalation thresholds (moisture 25, power 850).
        private double NextNormalReading(int category, out string metric, out string unit)
        {
            if (category == 1)
            {
                metric = "PowerDraw";
                unit = "W";
                return Math.Round(300 + _rng.NextDouble() * 400, 1);     // 300 - 700 W
            }

            if (category == 2)
            {
                metric = "FlowRate";
                unit = "L/min";
                return Math.Round(5 + _rng.NextDouble() * 10, 1);        // 5 - 15 L/min
            }

            metric = "SoilMoisture";
            unit = "%";
            return Math.Round(40 + _rng.NextDouble() * 25, 1);           // 40 - 65 %
        }

        private async void SendCritical_Click(object sender, RoutedEventArgs e)
        {
            // Prefer the selected device, then the first moisture sensor, then anything
            DeviceDto? target = _allDevices.FirstOrDefault(d => d.MacAddress == _selectedMac);
            if (target == null)
            {
                target = _allDevices.FirstOrDefault(d => d.Category == 0);
            }
            if (target == null)
            {
                target = _allDevices.FirstOrDefault();
            }
            if (target == null)
            {
                ShowResult(false, "No devices loaded yet.");
                return;
            }

            string metric;
            string unit;
            double value;
            int priority = 1;

            if (target.Category == 1)
            {
                metric = "PowerDraw";
                unit = "W";
                value = 950;          // over 850: the API escalates it
            }
            else if (target.Category == 2)
            {
                metric = "FlowRate";
                unit = "L/min";
                value = 0;
                priority = 9;         // valves have no threshold rule, so ask for priority directly
            }
            else
            {
                metric = "SoilMoisture";
                unit = "%";
                value = 12;           // under 25: the API escalates it
            }

            try
            {
                bool accepted = await StreamClient.SendPacketAsync(target.MacAddress, metric, value, unit, priority);
                if (accepted)
                {
                    ShowResult(true, "Critical " + metric + " packet sent for " + target.Name + ".");
                }
                else
                {
                    ShowResult(false, "The API rejected the packet (queue full).");
                }
            }
            catch (HttpRequestException)
            {
                ShowResult(false, "Cannot reach the API.");
            }
            catch (TaskCanceledException)
            {
                ShowResult(false, "The API did not answer in time.");
            }

            await RefreshAsync();
        }


        private void Silence_Click(object sender, RoutedEventArgs e)
        {
            DeviceDto? device = _allDevices.FirstOrDefault(d => d.MacAddress == _selectedMac);
            if (device == null)
            {
                ShowResult(false, "Select a device in the table first.");
                return;
            }

            if (_silenced.Contains(device.MacAddress))
            {
                _silenced.Remove(device.MacAddress);
                ShowResult(true, device.Name + " will send readings again.");
            }
            else
            {
                _silenced.Add(device.MacAddress);
                ShowResult(true, device.Name + " is silenced. It will show as Disconnected after about 15 seconds.");
            }
        }

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            BackRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}