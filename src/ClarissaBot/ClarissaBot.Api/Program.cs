using System.ClientModel;
using ClarissaBot.Api.Middleware;
using ClarissaBot.Api.Models;
using ClarissaBot.Core.Agent;
using ClarissaBot.Core.Extensions;
using ClarissaBot.Core.Models;

var builder = WebApplication.CreateBuilder(args);

// Add optional local configuration (gitignored) for developer-specific settings
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

// Questions are short, so refuse large request bodies early
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 32 * 1024);

// Enforce the validation attributes on request models
builder.Services.AddValidation();

// Add ProblemDetails service for standardized RFC 7807 error responses
builder.Services.AddProblemDetails();

// Configure CORS for local development
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        if (builder.Environment.IsDevelopment())
        {
            policy.SetIsOriginAllowed(origin =>
            {
                if (Uri.TryCreate(origin, UriKind.Absolute, out var uri))
                {
                    return uri.Host is "localhost" or "127.0.0.1";
                }
                return false;
            })
            .AllowAnyMethod()
            .AllowAnyHeader()
            .AllowCredentials();
        }
        else
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyMethod()
                  .AllowAnyHeader()
                  .AllowCredentials();
        }
    });
});

// Register ClarissaBot services
builder.Services.AddClarissaBotCore();

builder.Services.AddClarissaAgent(ChatClientFactory.Create(builder.Configuration));

var app = builder.Build();

// Add exception handling middleware for production
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
}

app.UseStatusCodePages();
app.UseCors("AllowFrontend");

// Rate limiting (before authentication to prevent DoS)
app.UseRateLimiting();

// API Key authentication (skipped if no API_KEY configured in development)
app.UseApiKeyAuthentication();

// Daily cap on questions, because every question costs money
app.UseDailyLimit();

// Health check endpoint
app.MapGet("/api/health", () => Results.Ok(new
{
    status = "healthy",
    timestamp = DateTime.UtcNow,
    service = "ClarissaBot API"
}))
.WithName("GetHealth");

// Streaming Chat endpoint: Streams agent response via SSE with rich events
app.MapPost("/api/chat/stream", async (
    ChatRequest request,
    IClarissaAgent agent,
    HttpContext httpContext,
    IHostEnvironment environment,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    try
    {
        httpContext.Response.Headers.Append("Content-Type", "text/event-stream");
        httpContext.Response.Headers.Append("Cache-Control", "no-cache");
        httpContext.Response.Headers.Append("Connection", "keep-alive");
        httpContext.Response.Headers.Append("X-Accel-Buffering", "no"); // Prevent nginx/proxy buffering

        var conversationId = request.ConversationId ?? Guid.NewGuid().ToString();

        await WriteConversationIdEvent(httpContext.Response, conversationId, cancellationToken);

        var startTime = DateTime.UtcNow;

        await foreach (var streamEvent in agent.ChatStreamRichAsync(
            request.Message,
            conversationId,
            cancellationToken))
        {
            await WriteStreamingEvent(httpContext.Response, streamEvent, cancellationToken);
        }

        var duration = (DateTime.UtcNow - startTime).TotalMilliseconds;
        await WriteUsageEvent(httpContext.Response, duration, cancellationToken);
        await WriteDoneEvent(httpContext.Response, cancellationToken);
    }
    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
    {
        // The visitor closed the page or pressed Stop
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Streaming chat request failed");

        var errorResponse = ErrorResponseFactory.CreateFromException(
            ex,
            GetStatusCode(ex),
            environment.IsDevelopment());

        await WriteErrorEvent(
            httpContext.Response,
            errorResponse.Detail ?? errorResponse.Title,
            cancellationToken);
    }
})
.WithName("StreamChatMessage");

// Non-streaming Chat endpoint for simpler clients
app.MapPost("/api/chat", async (
    ChatRequest request,
    IClarissaAgent agent,
    IHostEnvironment environment,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    try
    {
        var conversationId = request.ConversationId ?? Guid.NewGuid().ToString();
        var response = await agent.ChatAsync(request.Message, conversationId, cancellationToken);

        return Results.Ok(new ChatResponse
        {
            Message = response,
            ConversationId = conversationId
        });
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Chat request failed");

        var errorResponse = ErrorResponseFactory.CreateFromException(
            ex,
            GetStatusCode(ex),
            environment.IsDevelopment());

        return Results.Problem(
            title: errorResponse.Title,
            detail: errorResponse.Detail,
            statusCode: errorResponse.Status);
    }
})
.WithName("ChatMessage");

// Clear conversation endpoint
app.MapDelete("/api/chat/{conversationId}", (
    string conversationId,
    IClarissaAgent agent) =>
{
    agent.ClearConversation(conversationId);
    return Results.NoContent();
})
.WithName("ClearConversation");

app.Run();

// The provider answers 402 when the API key has used up its spending limit
static int GetStatusCode(Exception ex)
    => ex is ClientResultException { Status: 402 } ? StatusCodes.Status402PaymentRequired : StatusCodes.Status500InternalServerError;

// SSE Helper Methods
static async Task WriteConversationIdEvent(HttpResponse response, string conversationId, CancellationToken ct)
{
    await response.WriteAsync(
        $"data: {{\"type\":\"conversationId\",\"conversationId\":\"{conversationId}\"}}\n\n",
        ct);
    await response.Body.FlushAsync(ct);
}

static async Task WriteStreamingEvent(HttpResponse response, StreamingEvent streamEvent, CancellationToken ct)
{
    var json = streamEvent switch
    {
        ContentChunkEvent chunk => System.Text.Json.JsonSerializer.Serialize(new { type = "chunk", content = chunk.Content }),
        ToolCallEvent toolCall => System.Text.Json.JsonSerializer.Serialize(new
        {
            type = "toolCall",
            toolName = toolCall.ToolName,
            description = toolCall.Description,
            vehicleInfo = toolCall.VehicleInfo
        }),
        ToolResultEvent toolResult => System.Text.Json.JsonSerializer.Serialize(new
        {
            type = "toolResult",
            toolName = toolResult.ToolName,
            success = toolResult.Success
        }),
        VehicleContextEvent vehicleContext => System.Text.Json.JsonSerializer.Serialize(new
        {
            type = "vehicleContext",
            year = vehicleContext.Year,
            make = vehicleContext.Make,
            model = vehicleContext.Model,
            display = vehicleContext.Display
        }),
        _ => System.Text.Json.JsonSerializer.Serialize(new { type = "unknown" })
    };
    await response.WriteAsync($"data: {json}\n\n", ct);
    await response.Body.FlushAsync(ct);
}

static async Task WriteUsageEvent(HttpResponse response, double duration, CancellationToken ct)
{
    var json = System.Text.Json.JsonSerializer.Serialize(new { type = "usage", duration });
    await response.WriteAsync($"data: {json}\n\n", ct);
    await response.Body.FlushAsync(ct);
}

static async Task WriteDoneEvent(HttpResponse response, CancellationToken ct)
{
    await response.WriteAsync("data: {\"type\":\"done\"}\n\n", ct);
    await response.Body.FlushAsync(ct);
}

static async Task WriteErrorEvent(HttpResponse response, string message, CancellationToken ct)
{
    var json = System.Text.Json.JsonSerializer.Serialize(new { type = "error", message });
    await response.WriteAsync($"data: {json}\n\n", ct);
    await response.Body.FlushAsync(ct);
}

