namespace VisualMediaOrganizer.Api.Common;

/// <summary>
/// Local-only hardening: every POST/PUT/DELETE must send <c>Content-Type: application/json</c> (requests without
/// payload send <c>{}</c>). Other requests answer 415. Cross-site form posts can't set this content type without CORS.
/// </summary>
public sealed class JsonContentTypeFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var request = context.HttpContext.Request;
        if (RequiresJson(request.Method) && !request.HasJsonContentType())
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status415UnsupportedMediaType,
                title: "Unsupported media type",
                detail: "POST, PUT and DELETE requests must use 'Content-Type: application/json'. Send '{}' when there is no payload.");
        }

        return await next(context);
    }

    private static bool RequiresJson(string method)
    {
        return HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsDelete(method);
    }
}
