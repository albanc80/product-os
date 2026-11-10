using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ProductOs.Application.Registers;

namespace ProductOs.Api.Infrastructure;

/// <summary>
/// Central exception → RFC-7807 ProblemDetails mapping (§8). Keeps controllers thin: they throw
/// domain exceptions and this maps RegisterNotFound → 404 and RegisterValidation → 400 with the
/// field error dictionary. Everything else is a 500 without leaking internals.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            RegisterNotFoundException => (StatusCodes.Status404NotFound, "Register not found"),
            RegisterValidationException => (StatusCodes.Status400BadRequest, "Validation failed"),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred")
        };

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception");

        context.Response.StatusCode = status;

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = status == StatusCodes.Status500InternalServerError ? null : exception.Message
        };

        if (exception is RegisterValidationException v)
            problem.Extensions["errors"] = v.Errors;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = problem
        });
    }
}
