using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using ReliefHub.Application.Common;

namespace ReliefHub.Api.Middleware;

public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _log;
    private readonly IHostEnvironment _env;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> log, IHostEnvironment env)
    {
        _next = next;
        _log = log;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext ctx)
    {
        try { await _next(ctx); }
        catch (AppException ex)
        {
            await Write(ctx, ex.StatusCode, ex.Message);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Unhandled exception");
            var detail = _env.IsDevelopment() ? $"{ex.GetType().Name}: {ex.Message}" : "An unexpected error occurred.";
            await Write(ctx, 500, detail);
        }
    }

    private static Task Write(HttpContext ctx, int status, string detail)
    {
        ctx.Response.StatusCode = status;
        return ctx.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status, Title = ReasonPhrase(status), Detail = detail
        });
    }

    private static string ReasonPhrase(int s) => s switch
    {
        400 => "Bad Request", 401 => "Unauthorized", 403 => "Forbidden", 404 => "Not Found",
        409 => "Conflict", 422 => "Unprocessable Entity", 423 => "Locked", _ => "Server Error"
    };
}
