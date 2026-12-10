using System.Text.Json;
using System.Text.Json.Serialization;
using VisualMediaOrganizer.Api.Collections;
using VisualMediaOrganizer.Api.Common;
using VisualMediaOrganizer.Api.Imports;
using VisualMediaOrganizer.Api.Jobs;
using VisualMediaOrganizer.Api.Maintenance;
using VisualMediaOrganizer.Api.Media;
using VisualMediaOrganizer.Api.Settings;
using VisualMediaOrganizer.Api.Stats;
using VisualMediaOrganizer.Api.Tags;

namespace VisualMediaOrganizer.Api;

/// <summary>Registers the API services and maps all endpoint groups under /api.</summary>
public static class ApiEndpoints
{
    public static IServiceCollection AddVisualMediaOrganizerApi(this IServiceCollection services)
    {
        services.AddProblemDetails();
        services.AddExceptionHandler<ApiExceptionHandler>();
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
        services.AddSingleton<JobEventStreams>();
        return services;
    }

    public static WebApplication MapVisualMediaOrganizerApi(this WebApplication app)
    {
        var api = app.MapGroup("/api").AddEndpointFilter<JsonContentTypeFilter>();

        MediaEndpoints.Map(api);
        MediaActionEndpoints.Map(api);
        TagEndpoints.Map(api);
        CollectionEndpoints.Map(api);
        StatsEndpoints.Map(api);
        ImportEndpoints.Map(api);
        PendingItemEndpoints.Map(api);
        ImportJobEndpoints.Map(api);
        JobEndpoints.Map(api);
        SettingsEndpoints.Map(api);
        MaintenanceEndpoints.Map(api);
        return app;
    }
}
