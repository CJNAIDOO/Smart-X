namespace PROG7312_POE_PT1_ST10434031.Wpf;

// Implemented by screens that run background work (polling timers etc.).
// MainWindow calls these every time a screen is shown or hidden, because with
// cached views the Loaded/Unloaded events are not a reliable "now visible" signal.
public interface INavigableView
{
    void OnActivated();
    void OnDeactivated();
}