using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Dennis.IntegrationTests;

[Collection("Dennis")]
public class ConversationIsolationTests(DennisWebApplicationFactory factory)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private async Task<Guid> CreateConversationAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/apps/family-ai/api/conversations",
            new { mode = "Individual", personalityId = factory.PersonalityId });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        return payload.GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Conversations_AreIsolatedBetweenUsers()
    {
        var member = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.MemberEmail, DennisWebApplicationFactory.MemberPassword);
        await member.AddCsrfHeaderAsync();
        var conversationId = await CreateConversationAsync(member);

        // The owner has Family AI access but must not see the member's conversation.
        var owner = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.OwnerEmail, DennisWebApplicationFactory.OwnerPassword);
        await owner.AddCsrfHeaderAsync();

        var messages = await owner.GetAsync($"/apps/family-ai/api/conversations/{conversationId}/messages");
        Assert.Equal(HttpStatusCode.NotFound, messages.StatusCode);

        var post = await owner.PostAsJsonAsync($"/apps/family-ai/api/conversations/{conversationId}/messages",
            new { text = "intrång" });
        Assert.Equal(HttpStatusCode.BadRequest, post.StatusCode);

        var delete = await owner.DeleteAsync($"/apps/family-ai/api/conversations/{conversationId}");
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);

        // The rightful owner of the conversation still has access.
        var ownMessages = await member.GetAsync($"/apps/family-ai/api/conversations/{conversationId}/messages");
        Assert.Equal(HttpStatusCode.OK, ownMessages.StatusCode);
    }

    [Fact]
    public async Task Chat_ProducesPersonalityAttributedReply()
    {
        var member = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.MemberEmail, DennisWebApplicationFactory.MemberPassword);
        await member.AddCsrfHeaderAsync();
        var conversationId = await CreateConversationAsync(member);

        var response = await member.PostAsJsonAsync($"/apps/family-ai/api/conversations/{conversationId}/messages",
            new { text = "Hej! Hur mår du?" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var messages = await response.Content.ReadFromJsonAsync<List<JsonElement>>(Json);
        Assert.NotNull(messages);
        var assistant = messages!.Single(m => m.GetProperty("role").GetString() == "assistant");
        Assert.Equal("Testra", assistant.GetProperty("personalityName").GetString());
        Assert.False(string.IsNullOrWhiteSpace(assistant.GetProperty("content").GetString()));
    }

    [Fact]
    public async Task MessageApi_RejectsOversizedMessages()
    {
        var member = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.MemberEmail, DennisWebApplicationFactory.MemberPassword);
        await member.AddCsrfHeaderAsync();
        var conversationId = await CreateConversationAsync(member);

        var response = await member.PostAsJsonAsync($"/apps/family-ai/api/conversations/{conversationId}/messages",
            new { text = new string('x', 5000) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task MessageApi_RequiresAntiforgeryToken()
    {
        var member = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.MemberEmail, DennisWebApplicationFactory.MemberPassword);
        // No CSRF header attached.
        var response = await member.PostAsJsonAsync("/apps/family-ai/api/conversations",
            new { mode = "Individual", personalityId = factory.PersonalityId });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
