using System.Text.Json;
using FluentValidation;
using GradeX.Application.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace GradeX.API.Middleware;

/// <summary>Turns exceptions into RFC 9457 problem responses. Unexpected errors are logged and never described to the client.</summary>
public sealed class ApiExceptionHandler(IProblemDetailsService problems, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested) return true;

        ProblemDetails problem;
        if (exception is ValidationException validation)
        {
            var errors = validation.Errors.GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());
            problem = new ValidationProblemDetails(errors) { Status = 400, Title = "Please correct the highlighted fields." };
        }
        else if (exception is AppException)
        {
            var status = exception switch
            {
                AuthenticationFailedException => 401,
                ForbiddenException => 403,
                NotFoundException => 404,
                ConflictException => 409,
                ServiceBusyException => 503,
                _ => 422
            };
            problem = new ProblemDetails { Status = status, Title = exception.Message };
        }
        else if (exception is BadHttpRequestException bad)
        {
            problem = new ProblemDetails { Status = bad.StatusCode, Title = "The request could not be read." };
        }
        else
        {
            logger.LogError(exception, "Unhandled error on {Method} {Path}", context.Request.Method, context.Request.Path);
            problem = new ProblemDetails { Status = 500, Title = "Something went wrong on the server. Please try again." };
        }

        context.Response.StatusCode = problem.Status!.Value;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem });
    }
}
