using System.Windows;
using System.Windows.Controls;

namespace PROG7312_POE_PT1_ST10434031.Wpf;

public partial class LandingView : UserControl
{
    public LandingView()
    {
        InitializeComponent();
    }

    //Walks up the visual tree to find the containing MainWindow, then asks it to swap MainContent over to the IngestionView.
    private void OpenIngestion_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow main)
            main.NavigateToIngestion();
    }

    private void OpenCommandStream_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow main)
            main.NavigateToCommandStream();
    }

    private void OpenTopology_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow main)
            main.NavigateToTopology();
    }
}