using System.Diagnostics;

namespace KodaStore.Api.Middlewares;

public sealed class RequestTiming(RequestDelegate next, ILogger<RequestTiming> logger)
{
    private readonly RequestDelegate _next = next;
    private readonly ILogger<RequestTiming> _logger = logger;

    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            _logger.LogDebug("HTTP request cancelled after {ElapsedMs}ms", stopwatch.ElapsedMilliseconds);
            throw;
        }
        catch
        {
            _logger.LogError("HTTP request terminated unexpectedly after {ElapsedMs}ms", stopwatch.ElapsedMilliseconds);
            throw;
        }
        finally
        {
            stopwatch.Stop();
        }

        var statusCode = context.Response.StatusCode;

        var level = statusCode switch
        {
            >= 500 => LogLevel.Error,
            429 => LogLevel.Warning,
            _ => LogLevel.Information
        };

        _logger.LogInformation("HTTP {Method} {Path} -> {StatusCode} dalam {ElapsedMs}ms", context.Request.Method, context.Request.Path, context.Response.StatusCode, stopwatch.ElapsedMilliseconds);
    }
}