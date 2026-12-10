namespace VisualMediaOrganizer.Startup;

/// <summary>The configuration does not allow the app to start; the message tells the user what to fix.</summary>
public sealed class StartupConfigurationException : Exception
{
    public StartupConfigurationException(string message)
        : base(message)
    {
    }
}
