namespace ClarissaBot.Api.Models;

using System.ComponentModel.DataAnnotations;

/// <summary>
/// Request model for the chat endpoint.
/// </summary>
public record ChatRequest
{
    /// <summary>
    /// The user's message text.
    /// </summary>
    [Required]
    [StringLength(2000, MinimumLength = 1, ErrorMessage = "Message must be between 1 and 2000 characters.")]
    public required string Message { get; init; }

    /// <summary>
    /// Optional conversation ID for multi-turn conversations.
    /// If not provided, a new conversation will be created.
    /// </summary>
    [RegularExpression("^[A-Za-z0-9-]{1,100}$", ErrorMessage = "ConversationId must be up to 100 letters, digits or hyphens.")]
    public string? ConversationId { get; init; }
}

