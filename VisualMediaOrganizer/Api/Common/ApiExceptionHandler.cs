using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using VisualMediaOrganizer.Domain.Common;
using VisualMediaOrganizer.Domain.Store;
using VisualMediaOrganizer.Domain.Tags;

namespace VisualMediaOrganizer.Api.Common;

/// <summary>Maps exceptions of the domain and application layers to ProblemDetails responses.</summary>
public sealed class ApiExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetails;
    private readonly ILogger<ApiExceptionHandler> _logger;

    public ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger)
    {
        _problemDetails = problemDetails;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = ToProblemDetails(exception);
        if (problem.Status == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Unhandled error for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await _problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    public static ProblemDetails ToProblemDetails(Exception exception)
    {
        switch (exception)
        {
            case TagNameTakenException taken:
                return Problem(StatusCodes.Status409Conflict, "Name already exists", taken.Message, ("existingTagId", taken.ExistingTagId));
            case DomainValidationException validation:
                return validation.OffendingIds.Count > 0
                    ? Problem(StatusCodes.Status400BadRequest, "Invalid request", validation.Message, ("offendingIds", validation.OffendingIds))
                    : Problem(StatusCodes.Status400BadRequest, "Invalid request", validation.Message);
            case GuardConflictException conflict:
                return Problem(StatusCodes.Status409Conflict, "Blocked", conflict.Message);
            case StoreMoveFailedException moveFailed:
                return Problem(StatusCodes.Status409Conflict, "File operation failed", moveFailed.Message);
            case NotFoundException notFound:
                return notFound.MissingIds.Count > 0
                    ? Problem(StatusCodes.Status404NotFound, "Not found", notFound.Message, ("missingIds", notFound.MissingIds))
                    : Problem(StatusCodes.Status404NotFound, "Not found", notFound.Message);
            case BadHttpRequestException badRequest:
                return Problem(badRequest.StatusCode, "Bad request", badRequest.Message);
            default:
                return Problem(StatusCodes.Status500InternalServerError, "Internal error", "An unexpected error occurred. See the log for details.");
        }
    }

    private static ProblemDetails Problem(int status, string title, string detail, params (string Key, object Value)[] extensions)
    {
        var problem = new ProblemDetails { Status = status, Title = title, Detail = detail };
        foreach (var (key, value) in extensions)
        {
            problem.Extensions[key] = value;
        }

        return problem;
    }
}
