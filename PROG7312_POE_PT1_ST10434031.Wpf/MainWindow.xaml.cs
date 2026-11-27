using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace PROG7312_POE_PT1_ST10434031.Wpf
{
    public partial class MainWindow : Window
    {
        //Shared across the whole app's lifetime
        public static readonly ApiClient Api = new("http://localhost:5219/");

        //Each screen is created once, on first visit, and then reused. This keeps typed text,
        //selections and loaded data alive when the user moves between screens.
        private LandingView? _landing;
        private IngestionView? _ingestion;
        private CommandStreamView? _commandStream;
        private TopologyView? _topology;

        //The screen currently on show (only set for screens that run background work).
        private INavigableView? _current;

        //Heartbeat that watches the API so the user is told when it goes down or comes back.
        private readonly DispatcherTimer _healthTimer = new() { Interval = TimeSpan.FromSeconds(3) };
        private bool _apiOnline = true;

        public MainWindow()
        {
            InitializeComponent();
            NavigateToLanding();

            _healthTimer.Tick += async (_, _) => await CheckApiHealthAsync();
            _healthTimer.Start();
            Loaded += async (_, _) => await CheckApiHealthAsync();
        }

        // ===== Navigation =====

        public void NavigateToLanding()
        {
            _landing ??= new LandingView();
            SetActiveNav("home");
            ShowView(_landing);
        }

        public void NavigateToIngestion()
        {
            _ingestion ??= new IngestionView();
            SetActiveNav("ingestion");
            ShowView(_ingestion);
        }

        public void NavigateToCommandStream()
        {
            if (_commandStream == null)
            {
                _commandStream = new CommandStreamView();

                // The view's own Back button raises this event; it returns to the landing screen
                _commandStream.BackRequested += (_, _) => NavigateToLanding();
            }

            SetActiveNav("stream");
            ShowView(_commandStream);
        }

        public void NavigateToTopology()
        {
            if (_topology == null)
            {
                _topology = new TopologyView();
                _topology.BackRequested += (_, _) => NavigateToLanding();
            }

            SetActiveNav("topology");
            ShowView(_topology);
        }

        //Single place where screens are swapped: the outgoing screen is told to stop its background
        //work, the new one is put on show, then told to start.
        private void ShowView(UserControl view)
        {
            _current?.OnDeactivated();

            MainContent.Content = view;

            _current = view as INavigableView;
            _current?.OnActivated();
        }

        //Highlights exactly one tab in the navigation bar. The tab style lights up when Tag is "active".
        private void SetActiveNav(string key)
        {
            NavHome.Tag = key == "home" ? "active" : null;
            NavIngestion.Tag = key == "ingestion" ? "active" : null;
            NavStream.Tag = key == "stream" ? "active" : null;
            NavTopology.Tag = key == "topology" ? "active" : null;
        }

        private void NavHome_Click(object sender, RoutedEventArgs e)
        {
            NavigateToLanding();
        }

        private void NavIngestion_Click(object sender, RoutedEventArgs e)
        {
            NavigateToIngestion();
        }

        private void NavStream_Click(object sender, RoutedEventArgs e)
        {
            NavigateToCommandStream();
        }

        private void NavTopology_Click(object sender, RoutedEventArgs e)
        {
            NavigateToTopology();
        }

        // ===== API health =====

        private async Task CheckApiHealthAsync()
        {
            bool online = await Api.PingAsync();
            SetApiOnline(online);
        }

        //Shows or hides the offline banner. When the API comes back, the current screen is
        //re-activated so it reloads anything that failed while the API was down.
        public void SetApiOnline(bool online)
        {
            bool cameBack = online && !_apiOnline;

            _apiOnline = online;
            OfflineBanner.Visibility = online ? Visibility.Collapsed : Visibility.Visible;

            if (cameBack)
            {
                _current?.OnActivated();
            }
        }
    }
}