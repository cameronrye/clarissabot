namespace ClarissaBot.Api.Middleware;

/// <summary>
/// Counts questions per UTC day, for all visitors together and for each visitor.
/// Counts are in memory, so a restart resets them. The spending limit on the
/// provider's API key is the hard stop.
/// </summary>
public sealed class DailyChatLimit(int totalLimit, int perClientLimit, TimeProvider timeProvider)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, int> _perClient = [];
    private DateOnly _day;
    private int _total;

    /// <summary>
    /// Records one question. Returns false when a limit has been reached.
    /// </summary>
    public bool TryTake(string clientId)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        lock (_lock)
        {
            if (today != _day)
            {
                _day = today;
                _total = 0;
                _perClient.Clear();
            }

            var used = _perClient.GetValueOrDefault(clientId);
            if (_total >= totalLimit || used >= perClientLimit)
            {
                return false;
            }

            _total++;
            _perClient[clientId] = used + 1;
            return true;
        }
    }
}

/// <summary>
/// Refuses new questions once a daily limit has been reached.
/// </summary>
public class DailyLimitMiddleware(RequestDelegate next, IConfiguration configuration, ILogger<DailyLimitMiddleware> logger)
{
    private readonly DailyChatLimit _limit = new(
        configuration.GetValue("DailyLimit:Total", 300),
        configuration.GetValue("DailyLimit:PerClient", 60),
        TimeProvider.System);

    public async Task InvokeAsync(HttpContext context)
    {
        if (!HttpMethods.IsPost(context.Request.Method) || !context.Request.Path.StartsWithSegments("/api/chat"))
        {
            await next(context);
            return;
        }

        var clientId = ClientIdentifier.Get(context);
        if (_limit.TryTake(clientId))
        {
            await next(context);
            return;
        }

        logger.LogWarning("Daily limit reached for client {ClientId}", clientId);

        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.Response.WriteAsJsonAsync(
            new
            {
                type = "https://tools.ietf.org/html/rfc6585#section-4",
                title = "Too Many Requests",
                status = 429,
                detail = "This demo has reached its limit for today. Please come back tomorrow."
            },
            options: null,
            contentType: "application/problem+json");
    }
}

/// <summary>
/// Extension methods for the daily limit middleware.
/// </summary>
public static class DailyLimitMiddlewareExtensions
{
    public static IApplicationBuilder UseDailyLimit(this IApplicationBuilder app)
    {
        return app.UseMiddleware<DailyLimitMiddleware>();
    }
}
