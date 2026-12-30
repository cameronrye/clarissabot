namespace ClarissaBot.Core.Extensions;

using System.ClientModel;
using Microsoft.Extensions.Configuration;
using OpenAI;
using OpenAI.Chat;

/// <summary>
/// Creates the chat client from the "OpenAI" configuration section.
/// Works with any provider that offers an OpenAI-compatible API.
/// </summary>
public static class ChatClientFactory
{
    public const string DefaultBaseUrl = "https://openrouter.ai/api/v1";
    public const string DefaultModel = "openai/gpt-4.1-mini";

    /// <summary>
    /// Whether an API key is configured.
    /// </summary>
    public static bool IsConfigured(IConfiguration configuration)
        => !string.IsNullOrWhiteSpace(configuration["OpenAI:ApiKey"]);

    /// <summary>
    /// Creates the chat client, or throws when no API key is configured.
    /// </summary>
    public static ChatClient Create(IConfiguration configuration)
    {
        if (!IsConfigured(configuration))
        {
            throw new InvalidOperationException(
                "The AI provider is not configured. Set 'OpenAI:ApiKey' in appsettings.Local.json " +
                "or the 'OpenAI__ApiKey' environment variable.");
        }

        return new ChatClient(
            model: ValueOrDefault(configuration["OpenAI:Model"], DefaultModel),
            credential: new ApiKeyCredential(configuration["OpenAI:ApiKey"]!.Trim()),
            options: new OpenAIClientOptions
            {
                Endpoint = new Uri(ValueOrDefault(configuration["OpenAI:BaseUrl"], DefaultBaseUrl)),
                NetworkTimeout = TimeSpan.FromSeconds(60)
            });
    }

    private static string ValueOrDefault(string? value, string fallback)
        => string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
}
