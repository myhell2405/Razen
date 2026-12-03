using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SIM.GeprekRazen.Application.Exceptions;

namespace SIM.GeprekRazen.Api.Middleware;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title) = exception switch
        {
            BranchAccessDeniedException => (StatusCodes.Status403Forbidden, "Forbidden"),
            ResourceConflictException => (StatusCodes.Status409Conflict, "Conflict"),
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Not Found"),
            ArgumentException => (StatusCodes.Status400BadRequest, "Bad Request"),
            _ => (0, string.Empty)
        };

        if (statusCode == 0)
        {
            logger.LogError(exception, "Unhandled API exception.");
            return false;
        }

        logger.LogWarning(exception, "API request failed with {StatusCode}.", statusCode);
        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = exception switch
            {
                ResourceConflictException conflict => conflict.Message,
                BranchAccessDeniedException denied => denied.Message,
                KeyNotFoundException notFound => notFound.Message,
                ArgumentException argument => argument.Message,
                _ => title
            },
            Instance = httpContext.Request.Path
        }, cancellationToken);
        return true;
    }
}
