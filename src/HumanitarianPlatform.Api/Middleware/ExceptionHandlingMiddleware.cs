using System.Text.Json;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Domain.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianPlatform.Api.Middleware;

/// <summary>
/// One place that turns exceptions into consistent RFC 7807 problem responses
/// (400 validation, 401 authentication, 403 forbidden, 404 not found, 409 business rule or conflicting edit,
/// 500 unexpected) and never leaks internals.
/// </summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            var (status, title) = ex switch
            {
                ValidationFailedException => (StatusCodes.Status400BadRequest, "Validation failed"),
                AuthenticationFailedException => (StatusCodes.Status401Unauthorized, "Authentication failed"),
                UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "Forbidden"),
                KeyNotFoundException => (StatusCodes.Status404NotFound, "Not found"),
                DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Conflicting change"),
                DomainException => (StatusCodes.Status409Conflict, "Business rule violated"),
                _ => (StatusCodes.Status500InternalServerError, "Unexpected error")
            };

            if (status >= 500) _logger.LogError(ex, "Unhandled exception on {Path}", context.Request.Path);
            else _logger.LogWarning("{Title} on {Path}: {Message}", title, context.Request.Path, ex.Message);

            var detail = ex switch
            {
                _ when status >= 500 => "An unexpected error occurred.",
                DbUpdateConcurrencyException => "Someone else changed this record at the same time. Refresh and try again.",
                _ => ex.Message
            };

            var problem = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = detail,
                Instance = context.Request.Path
            };
            problem.Extensions["traceId"] = context.TraceIdentifier;
            if (ex is ValidationFailedException validation) problem.Extensions["errors"] = validation.Errors;

            context.Response.StatusCode = status;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(problem));
        }
    }
}
