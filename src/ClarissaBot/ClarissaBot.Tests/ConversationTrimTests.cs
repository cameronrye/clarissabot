namespace ClarissaBot.Tests;

using ClarissaBot.Core.Agent;
using OpenAI.Chat;

/// <summary>
/// Tests that trimming long conversations keeps them valid for the API.
/// </summary>
public class ConversationTrimTests
{
    [Fact]
    public void TrimOldestTurns_LeavesShortConversationsAlone()
    {
        var messages = CreateConversation(turns: 2);

        Assert.Equal(0, ClarissaAgent.TrimOldestTurns(messages, maxMessages: 40));
        Assert.Equal(9, messages.Count);
    }

    [Fact]
    public void TrimOldestTurns_RemovesWholeTurnsOnly()
    {
        var messages = CreateConversation(turns: 12);

        var removed = ClarissaAgent.TrimOldestTurns(messages, maxMessages: 40);

        Assert.True(removed > 0);
        Assert.True(messages.Count <= 40);
        Assert.IsType<SystemChatMessage>(messages[0]);
        Assert.IsType<UserChatMessage>(messages[1]);
        for (var i = 0; i < messages.Count; i++)
        {
            if (messages[i] is ToolChatMessage tool)
            {
                var call = Assert.IsType<AssistantChatMessage>(messages[i - 1]);
                Assert.Equal(tool.ToolCallId, call.ToolCalls[0].Id);
            }
        }
    }

    [Fact]
    public void TrimOldestTurns_KeepsTheLastTurn_WhenItAloneIsTooLong()
    {
        var messages = CreateConversation(turns: 3);

        ClarissaAgent.TrimOldestTurns(messages, maxMessages: 2);

        Assert.Equal(5, messages.Count);
        Assert.IsType<UserChatMessage>(messages[1]);
    }

    // One system message, then four messages per turn: question, tool call, tool result, answer
    private static List<ChatMessage> CreateConversation(int turns)
    {
        List<ChatMessage> messages = [new SystemChatMessage("instructions")];
        for (var i = 0; i < turns; i++)
        {
            messages.Add(new UserChatMessage($"question {i}"));
            messages.Add(new AssistantChatMessage(
                [ChatToolCall.CreateFunctionToolCall($"call-{i}", "check_recalls", BinaryData.FromString("{}"))]));
            messages.Add(new ToolChatMessage($"call-{i}", "{}"));
            messages.Add(new AssistantChatMessage($"answer {i}"));
        }

        return messages;
    }
}
