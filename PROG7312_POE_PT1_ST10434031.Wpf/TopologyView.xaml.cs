using PROG7312_POE_PT1_ST10434031.Wpf.Models;
using System.Globalization;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace PROG7312_POE_PT1_ST10434031.Wpf
{
    // Pillar 3 screen.
    // Polls /api/topology every 2 seconds, draws the mesh on a Canvas, traces the selected node's route, lets the user fail nodes to watch the mesh heal,
    // and runs AVL range queries over the selected sensor's history.
    public partial class TopologyView : UserControl, INavigableView
    {
        private const double PixelsPerMetre = 7;   // the facility is 100 m x 60 m -> 700 x 420 canvas

        private readonly DispatcherTimer _timer;
        private bool _refreshing;

        private TopologyDto? _topology;
        private RouteDto? _route;
        private string? _selectedMac;
        private Dictionary<string, MeshNodeDto> _nodesByMac = new Dictionary<string, MeshNodeDto>(StringComparer.OrdinalIgnoreCase);

        // History currently on screen 
        private string? _historyMac;
        private List<HistoricalReadingDto> _readings = new List<HistoricalReadingDto>();

        // The view's Back button raises this
        // MainWindow returns to the landing screen
        public event EventHandler? BackRequested;

        public TopologyView()
        {
            InitializeComponent();

            //code attribution
            //The DispatcherTimer polling loop was adapted from
            //Microsoft Learn - DispatcherTimer Class
            //https://learn.microsoft.com/en-us/dotnet/api/system.windows.threading.dispatchertimer
            //Microsoft
            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromSeconds(2);
            _timer.Tick += Timer_Tick;

            FromDate.SelectedDate = DateTime.Today;
            ToDate.SelectedDate = DateTime.Today;
        }

        // INavigableView lifecycle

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

        // Polling

        private async Task RefreshAsync()
        {
            if (_refreshing)
            {
                return;
            }

            _refreshing = true;
            try
            {
                _topology = await TopologyClient.GetTopologyAsync();

                _nodesByMac = new Dictionary<string, MeshNodeDto>(StringComparer.OrdinalIgnoreCase);
                foreach (MeshNodeDto node in _topology.Nodes)
                {
                    _nodesByMac[node.Mac] = node;
                }

                if (_selectedMac != null)
                {
                    _route = await TopologyClient.GetRouteAsync(_selectedMac);
                }

                ShowStats();
                DrawMap();
                ShowRoute();
            }
            catch (HttpRequestException)
            {
                // API is down
                // MainWindow's heartbeat shows the offline banner.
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

        // Stat tiles

        private void ShowStats()
        {
            if (_topology == null)
            {
                return;
            }

            int total = _topology.Nodes.Count;
            ReachableText.Text = _topology.ReachableCount + " / " + total;
            ReachableSub.Text = "Found by BFS from the gateway";

            DownText.Text = _topology.DownNodes.Count + " / " + _topology.CutOffNodes.Count;
            if (_topology.DownNodes.Count == 0 && _topology.CutOffNodes.Count == 0)
            {
                DownSub.Text = "All nodes healthy";
            }
            else
            {
                DownSub.Text = string.Join(", ", _topology.DownNodes.Concat(_topology.CutOffNodes).Select(NameOf));
            }

            int activeLinks = _topology.Links.Count(l => l.Active);
            int mstLinks = _topology.Links.Count(l => l.InMst);
            CostText.Text = _topology.MstCost + " / " + _topology.AllActiveLinksCost;
            CostSub.Text = _topology.AllActiveLinksCost > 0
                ? mstLinks + " of " + activeLinks + " links, " + Math.Round(100.0 * _topology.MstCost / _topology.AllActiveLinksCost) + "% of the energy"
                : "No active links";

            AlgoText.Text = Math.Round(_topology.BfsMicroseconds + _topology.MstMicroseconds + _topology.DijkstraMicroseconds, 1) + " µs";
        }

        // Map drawing 

        private void DrawMap()
        {
            MapCanvas.Children.Clear();
            if (_topology == null)
            {
                return;
            }

            DrawZone("Zone 1", 0, 0, 50, 60);
            DrawZone("Zone 2", 50, 0, 50, 60);

            // Links on the selected route, as "a|b" keys, so each link is checked in O(1)
            var routeLinks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_route != null)
            {
                for (int i = 0; i + 1 < _route.MstPath.Count; i++)
                {
                    routeLinks.Add(LinkKey(_route.MstPath[i], _route.MstPath[i + 1]));
                }
            }

            bool showMst = ShowMstCheck.IsChecked == true;
            bool showAll = ShowAllLinksCheck.IsChecked == true;

            // Links first, so the nodes are drawn on top of them
            foreach (MeshLinkDto link in _topology.Links)
            {
                if (!_nodesByMac.TryGetValue(link.From, out MeshNodeDto? a) || !_nodesByMac.TryGetValue(link.To, out MeshNodeDto? b))
                {
                    continue;
                }

                bool onRoute = routeLinks.Contains(LinkKey(link.From, link.To));
                bool mstHighlighted = showMst && link.InMst;

                if (!showAll && !onRoute && !mstHighlighted)
                {
                    continue;
                }

                var line = new Line
                {
                    X1 = a.X * PixelsPerMetre,
                    Y1 = a.Y * PixelsPerMetre,
                    X2 = b.X * PixelsPerMetre,
                    Y2 = b.Y * PixelsPerMetre,
                    ToolTip = NameOf(link.From) + " - " + NameOf(link.To) + "\nCost " + link.Cost + ", RSSI " + link.Rssi + " dBm"
                                + (link.InMst ? "\nPart of the MST" : "")
                };

                if (onRoute)
                {
                    line.Stroke = Amber();
                    line.StrokeThickness = 4.5;
                }
                else if (!link.Active)
                {
                    line.Stroke = Res("ErrorFgBrush");
                    line.StrokeThickness = 1;
                    line.StrokeDashArray = new DoubleCollection { 3, 3 };
                    line.Opacity = 0.45;
                }
                else if (mstHighlighted)
                {
                    line.Stroke = Res("AccentBrush");
                    line.StrokeThickness = 2.5;
                }
                else
                {
                    line.Stroke = Res("BorderBrush2");
                    line.StrokeThickness = 1.2;
                }

                MapCanvas.Children.Add(line);
            }

            // Cheapest single route (Dijkstra) drawn as a dashed overlay, so it shows even where it shares links with the MST route
            if (_route != null && ShowCheapestCheck.IsChecked == true)
            {
                for (int i = 0; i + 1 < _route.CheapestPath.Count; i++)
                {
                    if (!_nodesByMac.TryGetValue(_route.CheapestPath[i], out MeshNodeDto? from)
                        || !_nodesByMac.TryGetValue(_route.CheapestPath[i + 1], out MeshNodeDto? to))
                    {
                        continue;
                    }

                    MapCanvas.Children.Add(new Line
                    {
                        X1 = from.X * PixelsPerMetre,
                        Y1 = from.Y * PixelsPerMetre,
                        X2 = to.X * PixelsPerMetre,
                        Y2 = to.Y * PixelsPerMetre,
                        Stroke = Teal(),
                        StrokeThickness = 3,
                        StrokeDashArray = new DoubleCollection { 2, 1.5 },
                        IsHitTestVisible = false
                    });
                }
            }

            foreach (MeshNodeDto node in _topology.Nodes)
            {
                DrawNode(node);
            }
        }

        private void DrawZone(string label, double x, double y, double width, double height)
        {
            var area = new Rectangle
            {
                Width = width * PixelsPerMetre - 8,
                Height = height * PixelsPerMetre - 8,
                Stroke = Res("BorderBrush2"),
                StrokeDashArray = new DoubleCollection { 4, 4 },
                RadiusX = 8,
                RadiusY = 8
            };
            Canvas.SetLeft(area, x * PixelsPerMetre + 4);
            Canvas.SetTop(area, y * PixelsPerMetre + 4);
            MapCanvas.Children.Add(area);

            var text = new TextBlock { Text = label, FontSize = 12, Foreground = Res("MutedBrush") };
            Canvas.SetLeft(text, x * PixelsPerMetre + 12);
            Canvas.SetTop(text, y * PixelsPerMetre + 8);
            MapCanvas.Children.Add(text);
        }

        private void DrawNode(MeshNodeDto node)
        {
            bool isGateway = node.Kind == "Gateway";
            bool isSensor = node.Kind == "Sensor";
            bool cutOff = node.IsUp && node.Hops < 0;
            bool selected = node.Mac.Equals(_selectedMac, StringComparison.OrdinalIgnoreCase);
            double size = isGateway ? 22 : isSensor ? 17 : 14;

            Shape shape = isGateway
                ? new Rectangle { Width = size, Height = size, RadiusX = 4, RadiusY = 4 }
                : new Ellipse { Width = size, Height = size };

            if (!node.IsUp)
            {
                shape.Fill = Res("ErrorBgBrush");
                shape.Stroke = Res("ErrorFgBrush");
            }
            else if (cutOff)
            {
                shape.Fill = new SolidColorBrush(Color.FromRgb(0x3A, 0x32, 0x1A));
                shape.Stroke = Amber();
                shape.StrokeDashArray = new DoubleCollection { 2, 1 };
            }
            else if (isGateway)
            {
                shape.Fill = Res("AccentBrush");
                shape.Stroke = Res("TextBrush");
            }
            else if (isSensor)
            {
                shape.Fill = Res("OnlineFgBrush");
                shape.Stroke = Res("OnlineBgBrush");
            }
            else
            {
                shape.Fill = Res("OfflineBgBrush");
                shape.Stroke = Res("MutedBrush");
            }

            shape.StrokeThickness = selected ? 3.5 : 1.5;
            if (selected)
            {
                shape.Stroke = Res("TextBrush");
            }

            string hops = node.Hops >= 0 ? node.Hops + " hop(s) from gateway" : "No path to gateway";
            shape.ToolTip = node.Name + " (" + node.Kind + ")\n" + node.Mac + "\n"
                            + (node.IsUp ? hops : "DOWN: " + node.DownReason);
            shape.Tag = node.Mac;
            shape.Cursor = Cursors.Hand;
            shape.MouseLeftButtonDown += Node_MouseLeftButtonDown;

            Canvas.SetLeft(shape, node.X * PixelsPerMetre - size / 2);
            Canvas.SetTop(shape, node.Y * PixelsPerMetre - size / 2);
            MapCanvas.Children.Add(shape);

            var label = new TextBlock
            {
                Text = ShortName(node) + (node.IsUp ? "" : " ✕"),
                FontSize = 11,
                Foreground = node.IsUp ? Res("MutedBrush") : Res("ErrorFgBrush"),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(label, node.X * PixelsPerMetre + size / 2 + 2);
            Canvas.SetTop(label, node.Y * PixelsPerMetre - 7);
            MapCanvas.Children.Add(label);
        }

        private static string ShortName(MeshNodeDto node)
        {
            if (node.Kind == "Relay")
            {
                return node.Name.Replace("Relay ", "");   // "R8"
            }
            if (node.Kind == "Gateway")
            {
                return "Gateway";
            }
            return node.Name;
        }

        private void MapOption_Click(object sender, RoutedEventArgs e)
        {
            DrawMap();
        }

        // Selecting a node and tracing its route

        private async void Node_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement element && element.Tag is string mac)
            {
                await SelectNodeAsync(mac);
            }
        }

        private async void Trace_Click(object sender, RoutedEventArgs e)
        {
            await TraceFromBoxAsync();
        }

        private async void MacBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await TraceFromBoxAsync();
            }
        }

        private async Task TraceFromBoxAsync()
        {
            // Accept 24-6f-28-aa-01-01 as well as 24:6F:28:AA:01:01
            string mac = MacBox.Text.Trim().Replace('-', ':').ToUpperInvariant();
            if (mac.Length == 0)
            {
                RouteTitle.Text = "Enter a MAC address first.";
                return;
            }

            await SelectNodeAsync(mac);
        }

        private async Task SelectNodeAsync(string mac)
        {
            try
            {
                RouteDto? route = await TopologyClient.GetRouteAsync(mac);

                if (route == null)
                {
                    RouteTitle.Text = "Not found";
                    RouteMessage.Text = "No mesh node has the MAC address " + mac + ".";
                    return;
                }

                _selectedMac = route.Mac;
                _route = route;
                MacBox.Text = route.Mac;
                ActionText.Text = "";

                DrawMap();
                ShowRoute();
                await LoadHistoryForSelectionAsync();
            }
            catch (HttpRequestException)
            {
                // offline banner handles it
            }
            catch (TaskCanceledException)
            {
            }
        }

        private void ShowRoute()
        {
            if (_route == null || _selectedMac == null)
            {
                return;
            }

            _nodesByMac.TryGetValue(_route.Mac, out MeshNodeDto? node);
            string kind = node != null ? node.Kind : "";

            RouteTitle.Text = _route.Name + (kind.Length > 0 ? " (" + kind + ")" : "");
            RouteMessage.Text = _route.Message;

            var rows = new List<RouteHopRow>();
            for (int i = 0; i < _route.MstPath.Count; i++)
            {
                rows.Add(new RouteHopRow
                {
                    Step = i == 0 ? "●" : i.ToString(),
                    Name = NameOf(_route.MstPath[i]),
                    Mac = _route.MstPath[i]
                });
            }
            RouteList.ItemsSource = rows;

            // Three algorithms, three different questions
            if (_route.Reachable && _route.MstPath.Count > 1)
            {
                HopsCompareText.Text =
                    "MST backbone (Prim's): " + (_route.MstPath.Count - 1) + " hops, cost " + _route.MstPathCost + "\n"
                    + "Cheapest route (Dijkstra): " + (_route.CheapestPath.Count - 1) + " hops, cost " + _route.CheapestPathCost + "\n"
                    + "Fewest hops (BFS): " + (_route.FewestHopsPath.Count - 1) + " hops, cost " + _route.FewestHopsCost + "\n\n"
                    + "Prim's keeps the whole mesh connected for the least total energy (" + (_topology != null ? _topology.MstCost.ToString() : "-")
                    + "), Dijkstra gives this one packet its cheapest path, and BFS only counts hops, so it can cost more energy.";
            }
            else
            {
                HopsCompareText.Text = "";
            }

            // Failure buttons
            bool isGateway = kind == "Gateway";
            ToggleRadioButton.IsEnabled = !isGateway;
            ToggleRadioButton.Content = node != null && node.DownReason == "Radio failure" ? "Restore radio" : "Fail radio";

            bool isSensor = kind == "Sensor";
            PowerButton.IsEnabled = isSensor;
            PowerButton.Content = node != null && node.DownReason == "Powered off" ? "Turn sensor on" : "Turn sensor off";
        }

        // Failure simulation

        private async void ToggleRadio_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedMac == null)
            {
                return;
            }

            ActionText.Text = await TopologyClient.ToggleRadioAsync(_selectedMac);
            await RefreshAsync();
        }

        // Uses the Part 2 command API, so the change also shows on the command stream and can be undone there
        private async void Power_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedMac == null || !_nodesByMac.TryGetValue(_selectedMac, out MeshNodeDto? node))
            {
                return;
            }

            string type = node.DownReason == "Powered off" ? "TurnOn" : "TurnOff";
            CommandResultDto result = await StreamClient.SendCommandAsync(node.Mac, type);
            ActionText.Text = result.Message;

            if (result.Success)
            {
                await StreamClient.LogActivityAsync("command", "", node.Mac, node.Name, type);
            }

            await RefreshAsync();
        }

        private async void RestoreAll_Click(object sender, RoutedEventArgs e)
        {
            int restored = await TopologyClient.RestoreAllAsync();
            ActionText.Text = restored == 0 ? "No radios were failed." : restored + " radio(s) restored.";
            await RefreshAsync();
        }

        // Historical telemetry

        private async Task LoadHistoryForSelectionAsync()
        {
            if (_route == null || !_nodesByMac.TryGetValue(_route.Mac, out MeshNodeDto? node) || node.Kind != "Sensor")
            {
                _historyMac = null;
                QueryButton.IsEnabled = false;
                HistoryTitle.Text = "Historical telemetry";
                HistoryStats.Text = "Relays and the gateway only forward packets, so they have no telemetry. Select a sensor.";
                HistoryList.ItemsSource = null;
                _readings = new List<HistoricalReadingDto>();
                DrawChart();
                return;
            }

            _historyMac = node.Mac;
            QueryButton.IsEnabled = true;
            HistoryTitle.Text = "Historical telemetry: " + node.Name;

            // Default window: the last 2 hours
            SetRange(DateTime.Now.AddHours(-2), DateTime.Now);
            await RunQueryAsync();
        }

        private async void Quick_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && double.TryParse(button.Tag?.ToString(), out double hours))
            {
                SetRange(DateTime.Now.AddHours(-hours), DateTime.Now);
                await RunQueryAsync();
            }
        }

        private async void Query_Click(object sender, RoutedEventArgs e)
        {
            await RunQueryAsync();
        }

        private void SetRange(DateTime fromLocal, DateTime toLocal)
        {
            FromDate.SelectedDate = fromLocal.Date;
            FromTime.Text = fromLocal.ToString("HH:mm");
            ToDate.SelectedDate = toLocal.Date;
            ToTime.Text = toLocal.ToString("HH:mm");
        }

        private bool TryReadRange(out DateTime fromLocal, out DateTime toLocal, out string error)
        {
            fromLocal = default;
            toLocal = default;
            error = "";
            string[] formats = { "h\\:mm", "hh\\:mm" };

            if (FromDate.SelectedDate == null || ToDate.SelectedDate == null)
            {
                error = "Pick a From and To date.";
                return false;
            }

            if (!TimeSpan.TryParseExact(FromTime.Text.Trim(), formats, CultureInfo.InvariantCulture, out TimeSpan fromTime)
                || !TimeSpan.TryParseExact(ToTime.Text.Trim(), formats, CultureInfo.InvariantCulture, out TimeSpan toTime))
            {
                error = "Times must be HH:mm in 24-hour format, e.g. 14:00.";
                return false;
            }

            fromLocal = FromDate.SelectedDate.Value.Date + fromTime;
            toLocal = ToDate.SelectedDate.Value.Date + toTime;

            if (fromLocal > toLocal)
            {
                error = "From must be before To.";
                return false;
            }

            return true;
        }

        private async Task RunQueryAsync()
        {
            if (_historyMac == null)
            {
                return;
            }

            if (!TryReadRange(out DateTime fromLocal, out DateTime toLocal, out string error))
            {
                HistoryStats.Text = error;
                return;
            }

            try
            {
                (HistoryQueryDto? result, string apiError) = await TopologyClient.GetHistoryAsync(
                    _historyMac, fromLocal.ToUniversalTime(), toLocal.ToUniversalTime(), 500);

                if (result == null)
                {
                    HistoryStats.Text = apiError;
                    return;
                }

                _readings = result.Readings;

                // Newest first in the list
                // The chart uses the original oldest-first order
                var newestFirst = new List<HistoricalReadingDto>(_readings);
                newestFirst.Reverse();
                HistoryList.ItemsSource = newestFirst;

                int critical = result.Readings.Count(r => r.IsCritical);
                string text = result.MatchCount.ToString("N0") + " readings from " + fromLocal.ToString("dd MMM HH:mm")
                              + " to " + toLocal.ToString("dd MMM HH:mm") + ".  "
                              + "Visited " + result.NodesVisited.ToString("N0") + " of " + result.TreeSize.ToString("N0")
                              + " tree nodes (height " + result.TreeHeight + ") in " + result.ElapsedMicroseconds.ToString("0.0") + " µs.";

                if (result.ReturnedCount < result.MatchCount)
                {
                    text += "  Showing an evenly spaced sample of " + result.ReturnedCount + ".";
                }
                if (critical > 0)
                {
                    text += "  " + critical + " critical reading(s) in the sample.";
                }

                HistoryStats.Text = text;
                DrawChart();
            }
            catch (HttpRequestException)
            {
                // offline banner handles it
            }
            catch (TaskCanceledException)
            {
            }
        }

        private void ChartHost_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            DrawChart();
        }

        // Line chart of the readings: time across, value up, critical readings marked in red
        private void DrawChart()
        {
            ChartCanvas.Children.Clear();

            double width = ChartHost.ActualWidth - 2;
            double height = ChartHost.ActualHeight - 2;
            if (width <= 0 || height <= 0)
            {
                return;
            }

            if (_readings.Count < 2)
            {
                var empty = new TextBlock { Text = _historyMac == null ? "" : "Not enough readings in this range to chart.", Foreground = Res("MutedBrush") };
                Canvas.SetLeft(empty, 12);
                Canvas.SetTop(empty, 12);
                ChartCanvas.Children.Add(empty);
                return;
            }

            double min = _readings.Min(r => r.Value);
            double max = _readings.Max(r => r.Value);
            if (max - min < 0.001)
            {
                max = min + 1;   // flat line: avoid dividing by zero
            }

            long start = _readings[0].Timestamp.Ticks;
            long end = _readings[_readings.Count - 1].Timestamp.Ticks;
            double span = Math.Max(1, end - start);

            const double left = 48;
            const double pad = 12;
            double plotWidth = width - left - pad;
            double plotHeight = height - pad * 2;

            var line = new Polyline { Stroke = Res("AccentBrush"), StrokeThickness = 1.5 };

            foreach (HistoricalReadingDto r in _readings)
            {
                double x = left + (r.Timestamp.Ticks - start) / span * plotWidth;
                double y = pad + (1 - (r.Value - min) / (max - min)) * plotHeight;
                line.Points.Add(new Point(x, y));

                if (r.IsCritical)
                {
                    var dot = new Ellipse { Width = 6, Height = 6, Fill = Res("ErrorFgBrush") };
                    Canvas.SetLeft(dot, x - 3);
                    Canvas.SetTop(dot, y - 3);
                    ChartCanvas.Children.Add(dot);
                }
            }

            ChartCanvas.Children.Insert(0, line);

            string unit = _readings[0].Unit;
            AddChartLabel(Math.Round(max, 1) + " " + unit, 6, pad - 6);
            AddChartLabel(Math.Round(min, 1) + " " + unit, 6, pad + plotHeight - 8);
        }

        private void AddChartLabel(string text, double x, double y)
        {
            var label = new TextBlock { Text = text, FontSize = 10, Foreground = Res("MutedBrush") };
            Canvas.SetLeft(label, x);
            Canvas.SetTop(label, y);
            ChartCanvas.Children.Add(label);
        }

        // Helpers

        private string NameOf(string mac)
        {
            return _nodesByMac.TryGetValue(mac, out MeshNodeDto? node) ? node.Name : mac;
        }

        private static string LinkKey(string a, string b)
        {
            return string.Compare(a, b, StringComparison.OrdinalIgnoreCase) < 0
                ? (a + "|" + b).ToUpperInvariant()
                : (b + "|" + a).ToUpperInvariant();
        }

        private Brush Res(string key)
        {
            return (Brush)FindResource(key);
        }

        private static Brush Amber()
        {
            return new SolidColorBrush(Color.FromRgb(0xF2, 0xC1, 0x4E));
        }

        private static Brush Teal()
        {
            return new SolidColorBrush(Color.FromRgb(0x4E, 0xD6, 0xC2));
        }

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            BackRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}