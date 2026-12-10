using NLog;
using NLog.Web;
using VisualMediaOrganizer.Api;
using VisualMediaOrganizer.Infrastructure.FileSystem;
using VisualMediaOrganizer.Infrastructure.Thumbnails;
using VisualMediaOrganizer.Startup;

namespace VisualMediaOrganizer
{
    public class Program
    {
        public static int Main(string[] args)
        {
            NLogConfigurator.Configure();
            var logger = LogManager.GetCurrentClassLogger();

            try
            {
                var builder = WebApplication.CreateBuilder(args);
                builder.Logging.ClearProviders();
                builder.Host.UseNLog();

                var fileSystem = new PhysicalFileSystem();
                var config = new AppConfigFile(fileSystem, AppDataPaths.ConfigFile).Load();
                var mediaStorePath = MediaStoreConfigValidator.Validate(fileSystem, config.MediaStorePath);
                var ffmpegOptions = new FfmpegOptions(config.FfmpegPath);
                builder.Services.AddVisualMediaOrganizer(mediaStorePath, ffmpegOptions);
                builder.Services.AddVisualMediaOrganizerApi();

                var app = builder.Build();

                // Folders, DB patches and recovery run before requests are served.
                app.Services.GetRequiredService<StartupPipeline>().Run();

                app.UseExceptionHandler();
                app.UseDefaultFiles();
                app.UseStaticFiles();
                app.MapVisualMediaOrganizerApi();

                app.Run();
                return 0;
            }
            catch (StartupConfigurationException exception)
            {
                logger.Error(exception.Message);
                return 1;
            }
            catch (Exception exception)
            {
                logger.Fatal(exception, "The application stopped because of an unexpected error.");
                return 1;
            }
            finally
            {
                LogManager.Shutdown();
            }
        }
    }
}
