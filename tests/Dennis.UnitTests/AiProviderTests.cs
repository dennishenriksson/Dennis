using System.Net;
using System.Text;
using System.Text.Json;
using Dennis.Core.Abstractions;
using Dennis.Core.Options;
using Dennis.Infrastructure.ElevenLabs;
using Dennis.Modules.FamilyAI;
using Dennis.Modules.FamilyAI.Entities;
using Dennis.Modules.FamilyAI.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Dennis.UnitTests;

public class AiProviderTests
{
    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Dennis.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<(HttpMethod Method, string Path, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.Method, request.RequestUri!.AbsolutePath, body));
            return respond(request);
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static IConfiguration MockChatConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["FamilyAI:UseMockChat"] = "true" })
        .Build();

    [Theory]
    [InlineData("Production", FamilyAiModule.ChatProviderKind.Unavailable)]
    [InlineData("Testing", FamilyAiModule.ChatProviderKind.Mock)]
    [InlineData("Development", FamilyAiModule.ChatProviderKind.Mock)]
    public void SelectChatProvider_NeverUsesMockInProduction(string environment,
        FamilyAiModule.ChatProviderKind expected)
    {
        var kind = FamilyAiModule.SelectChatProvider(new FakeEnvironment(environment), MockChatConfig(),
            new FamilyAiChatOptions());

        Assert.Equal(expected, kind);
    }

    [Fact]
    public void SelectChatProvider_ConfiguredKeyUsesRealProvider()
    {
        var kind = FamilyAiModule.SelectChatProvider(new FakeEnvironment("Production"), MockChatConfig(),
            new FamilyAiChatOptions { ApiKey = "test-key" });

        Assert.Equal(FamilyAiModule.ChatProviderKind.OpenAi, kind);
    }

    private static (OpenAiChatProvider Provider, RecordingHandler Handler) ChatProvider(
        Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new RecordingHandler(respond);
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://chat.example/v1/") };
        var provider = new OpenAiChatProvider(client,
            Options.Create(new FamilyAiChatOptions { ApiKey = "k" }), NullLogger<OpenAiChatProvider>.Instance);
        return (provider, handler);
    }

    private static ChatContext Context() => new(
        new AiPersonality { Name = "Astrid", Instructions = "Du är en extrem allvetare." },
        [(MessageRole.User, null, "Vad är huvudstaden i Peru?")],
        "Dennis",
        500);

    [Fact]
    public async Task OpenAiChatProvider_SendsPersonalityInstructionsAndParsesReply()
    {
        var (provider, handler) = ChatProvider(_ => Json(HttpStatusCode.OK,
            """{"choices":[{"message":{"role":"assistant","content":" Lima. "}}]}"""));

        var reply = await provider.GenerateReplyAsync(Context());

        Assert.Equal("Lima.", reply);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("/v1/chat/completions", request.Path);
        using var doc = JsonDocument.Parse(request.Body);
        var messages = doc.RootElement.GetProperty("messages");
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        Assert.Contains("Du är en extrem allvetare.", messages[0].GetProperty("content").GetString());
        Assert.Equal("Vad är huvudstaden i Peru?", messages[1].GetProperty("content").GetString());
    }

    [Fact]
    public async Task OpenAiChatProvider_UnauthorizedYieldsSanitizedError()
    {
        var (provider, _) = ChatProvider(_ => Json(HttpStatusCode.Unauthorized,
            """{"error":{"message":"Incorrect API key provided: sk-secret"}}"""));

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => provider.GenerateReplyAsync(Context()));

        Assert.DoesNotContain("sk-secret", ex.Message);
        Assert.Contains("API-nyckeln", ex.Message);
    }

    private static (ElevenLabsClient Client, RecordingHandler Handler) ElevenLabs(
        Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new RecordingHandler(respond);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://eleven.example") };
        var client = new ElevenLabsClient(http,
            Options.Create(new ElevenLabsOptions { Enabled = true, ApiKey = "k" }),
            NullLogger<ElevenLabsClient>.Instance);
        return (client, handler);
    }

    private static readonly ElevenLabsAgentDefinition Definition =
        new("Astrid", "Du är Astrid.", "Hej!", "sv", "voice-1", 900);

    [Fact]
    public async Task UpsertAgent_CreatesPrivateAgentWithLimits()
    {
        var (client, handler) = ElevenLabs(_ => Json(HttpStatusCode.OK, """{"agent_id":"agent-new"}"""));

        var agentId = await client.UpsertAgentAsync(Definition, agentId: null);

        Assert.Equal("agent-new", agentId);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/v1/convai/agents/create", request.Path);
        using var doc = JsonDocument.Parse(request.Body);
        var root = doc.RootElement;
        Assert.True(root.GetProperty("platform_settings").GetProperty("auth").GetProperty("enable_auth").GetBoolean());
        Assert.Equal(900, root.GetProperty("conversation_config").GetProperty("conversation")
            .GetProperty("max_duration_seconds").GetInt32());
        Assert.Equal("voice-1", root.GetProperty("conversation_config").GetProperty("tts")
            .GetProperty("voice_id").GetString());
        Assert.Equal("Du är Astrid.", root.GetProperty("conversation_config").GetProperty("agent")
            .GetProperty("prompt").GetProperty("prompt").GetString());
    }

    [Fact]
    public async Task UpsertAgent_UpdatesExistingAgentInPlace()
    {
        var (client, handler) = ElevenLabs(_ => Json(HttpStatusCode.OK, """{"agent_id":"agent-1"}"""));

        var agentId = await client.UpsertAgentAsync(Definition, "agent-1");

        Assert.Equal("agent-1", agentId);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Patch, request.Method);
        Assert.Equal("/v1/convai/agents/agent-1", request.Path);
    }

    [Fact]
    public async Task UpsertAgent_RecreatesAgentDeletedInElevenLabs()
    {
        var (client, handler) = ElevenLabs(request => request.Method == HttpMethod.Patch
            ? Json(HttpStatusCode.NotFound, "{}")
            : Json(HttpStatusCode.OK, """{"agent_id":"agent-2"}"""));

        var agentId = await client.UpsertAgentAsync(Definition, "agent-gone");

        Assert.Equal("agent-2", agentId);
        Assert.Equal([HttpMethod.Patch, HttpMethod.Post], handler.Requests.Select(r => r.Method));
    }
}
