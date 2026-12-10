using NLog;
using NLog.Config;
using NLog.Targets;

namespace VisualMediaOrganizer.Startup;

/// <summary>
/// Configures NLog in code: console and a rolling file in %APPDATA%\VisualMediaOrganizer\logs\ (daily archive, 14 files).
/// </summary>
public static class NLogConfigurator
{
    private const string Layout = "${longdate}|${level:uppercase=true}|${logger}|${message:withexception=true}";

    public static void Configure()
    {
        var configuration = new LoggingConfiguration();

        var console = new ConsoleTarget("console") { Layout = Layout };
        var file = new FileTarget("file")
        {
            FileName = Path.Combine(AppDataPaths.LogDirectory,"VisualMediaOrganizer.log"),
            Layout = Layout,
            ArchiveEvery = FileArchivePeriod.Day,
            MaxArchiveFiles = 14,
            KeepFileOpen = true,
        };

        // Keep the hosting lifetime messages (listening URL), silence the rest of the framework below Warn.
        configuration.AddRule(NLog.LogLevel.Info, NLog.LogLevel.Fatal, console, "Microsoft.Hosting.Lifetime", final: false);
        configuration.AddRule(NLog.LogLevel.Info, NLog.LogLevel.Fatal, file, "Microsoft.Hosting.Lifetime", final: true);
        configuration.AddRule(NLog.LogLevel.Trace, NLog.LogLevel.Info, new NullTarget("blackhole"), "Microsoft.*", final: true);
        configuration.AddRule(NLog.LogLevel.Trace, NLog.LogLevel.Info, new NullTarget("blackhole-system"), "System.*", final: true);
        configuration.AddRule(NLog.LogLevel.Info, NLog.LogLevel.Fatal, console);
        configuration.AddRule(NLog.LogLevel.Info, NLog.LogLevel.Fatal, file);

        LogManager.Configuration = configuration;
    }
}
