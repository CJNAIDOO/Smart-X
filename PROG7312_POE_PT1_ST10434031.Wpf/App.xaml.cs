using System.Net.Http;
using System.Windows;
using System.Windows.Threading;

namespace PROG7312_POE_PT1_ST10434031.Wpf
{
    public partial class App : Application
    {
        public App()
        {
            DispatcherUnhandledException += OnDispatcherUnhandledException;
        }

        //Safety net: a dropped API connection inside any timer or button handler is turned into the
        //offline banner instead of crashing the app. Other kinds of exception are left alone.
        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            if (e.Exception is HttpRequestException or TaskCanceledException)
            {
                (Current.MainWindow as MainWindow)?.SetApiOnline(false);
                e.Handled = true;
            }
        }
    }
}