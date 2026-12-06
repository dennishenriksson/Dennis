using Dennis.Modules.FamilyAI.Entities;
using Dennis.Modules.FamilyAI.Services;

namespace Dennis.UnitTests;

public class MockChatProviderTests
{
    private static ChatContext Context(int maxLength = 500) => new(
        new AiPersonality
        {
            Name = "Astrid",
            Interests = "historia, matlagning",
            TypicalPhrases = "Vet du vad?\nSom jag alltid säger…",
        },
        [(MessageRole.User, null, "Berätta om vikingatiden")],
        "Dennis",
        maxLength);

    [Fact]
    public async Task GenerateReply_IsClearlyLabeledAsSimulated()
    {
        var provider = new MockChatProvider();

        var reply = await provider.GenerateReplyAsync(Context());

        Assert.Contains("simulerat", reply, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GenerateReply_RespectsMaxResponseLength()
    {
        var provider = new MockChatProvider();

        var reply = await provider.GenerateReplyAsync(Context(maxLength: 40));

        Assert.True(reply.Length <= 40);
    }

    [Fact]
    public void Provider_IsAvailableAndLabeled()
    {
        var provider = new MockChatProvider();

        Assert.True(provider.IsAvailable);
        Assert.Contains("Mock", provider.ProviderName);
    }

    [Fact]
    public void UnavailableProvider_ReportsUnavailable()
    {
        var provider = new UnavailableChatProvider();

        Assert.False(provider.IsAvailable);
    }
}
