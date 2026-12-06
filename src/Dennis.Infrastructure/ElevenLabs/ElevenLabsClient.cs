using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dennis.Core.Abstractions;
using Dennis.Core.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dennis.Infrastructure.ElevenLabs;

/// <summary>
/// Typed server-side ElevenLabs HTTP client. The API key is attached only here and never
/// reaches the browser, logs or error messages.
/// </summary>
public class ElevenLabsClient(
    HttpClient httpClient,
    IOptions<ElevenLabsOptions> options,
    ILogger<ElevenLabsClient> logger) : IElevenLabsClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public bool IsConfigured => options.Value.IsConfigured;

    public async Task<IReadOnlyList<ElevenLabsVoice>> GetVoicesAsync(CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        // Current voices API (v2) with explicit page size; see https://elevenlabs.io/docs/api-reference/voices/search
        using var response = await httpClient.GetAsync("/v2/voices?page_size=100", cancellationToken);
        await EnsureSuccessAsync(response, "voice catalog", cancellationToken);
        var payload = await response.Content.ReadFromJsonAsync<VoicesResponse>(JsonOptions, cancellationToken);
        return payload?.Voices?
                   .Select(v => new ElevenLabsVoice(v.VoiceId ?? "", v.Name ?? "", v.Category, v.Description, v.PreviewUrl))
                   .Where(v => v.VoiceId.Length > 0)
                   .ToList()
               ?? [];
    }

    public async Task<SpeechResult> TextToSpeechAsync(string voiceId, string text, string? languageCode = null,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        ArgumentException.ThrowIfNullOrWhiteSpace(voiceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        var body = new Dictionary<string, object?>
        {
            ["text"] = text,
            ["model_id"] = options.Value.DefaultModelId,
        };
        // language_code is only supported by certain models (e.g. Turbo/Flash v2.5).
        var model = options.Value.DefaultModelId;
        if (!string.IsNullOrWhiteSpace(languageCode)
            && (model.Contains("turbo", StringComparison.OrdinalIgnoreCase)
                || model.Contains("flash", StringComparison.OrdinalIgnoreCase)))
        {
            body["language_code"] = languageCode;
        }

        using var response = await httpClient.PostAsJsonAsync(
            $"/v1/text-to-speech/{Uri.EscapeDataString(voiceId)}", body, JsonOptions, cancellationToken);
        await EnsureSuccessAsync(response, "text-to-speech", cancellationToken);

        var audio = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var contentType = response.Content.Headers.ContentType?.MediaType ?? "audio/mpeg";
        return new SpeechResult(audio, contentType);
    }

    public async Task<ConversationSession> CreateConversationSessionAsync(string agentId,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);

        // Signed URL for private agents (WebSocket-based realtime conversations).
        using var response = await httpClient.GetAsync(
            $"/v1/convai/conversation/get-signed-url?agent_id={Uri.EscapeDataString(agentId)}", cancellationToken);
        await EnsureSuccessAsync(response, "conversation session", cancellationToken);
        var payload = await response.Content.ReadFromJsonAsync<SignedUrlResponse>(JsonOptions, cancellationToken);
        if (string.IsNullOrWhiteSpace(payload?.SignedUrl))
        {
            throw new HttpRequestException("ElevenLabs returned an empty signed URL.");
        }

        return new ConversationSession(Token: null, SignedUrl: payload.SignedUrl, AgentId: agentId);
    }

    public async Task<string> UpsertAgentAsync(ElevenLabsAgentDefinition definition, string? agentId,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        ArgumentException.ThrowIfNullOrWhiteSpace(definition.VoiceId);
        var body = BuildAgentBody(definition);

        if (!string.IsNullOrWhiteSpace(agentId))
        {
            // https://elevenlabs.io/docs/api-reference/agents/update
            using var update = await httpClient.PatchAsJsonAsync(
                $"/v1/convai/agents/{Uri.EscapeDataString(agentId)}", body, JsonOptions, cancellationToken);
            if (update.StatusCode != HttpStatusCode.NotFound)
            {
                await EnsureSuccessAsync(update, "agent update", cancellationToken);
                return agentId;
            }

            logger.LogInformation("Managed ElevenLabs agent no longer exists; creating a new one");
        }

        // https://elevenlabs.io/docs/api-reference/agents/create
        using var create = await httpClient.PostAsJsonAsync("/v1/convai/agents/create", body, JsonOptions,
            cancellationToken);
        await EnsureSuccessAsync(create, "agent creation", cancellationToken);
        var payload = await create.Content.ReadFromJsonAsync<CreateAgentResponse>(JsonOptions, cancellationToken);
        if (string.IsNullOrWhiteSpace(payload?.AgentId))
        {
            throw new HttpRequestException("ElevenLabs returned an empty agent id.");
        }

        return payload.AgentId;
    }

    private Dictionary<string, object?> BuildAgentBody(ElevenLabsAgentDefinition definition)
    {
        var opts = options.Value;
        return new Dictionary<string, object?>
        {
            ["name"] = definition.Name,
            ["tags"] = new[] { "dennis-managed" },
            ["conversation_config"] = new Dictionary<string, object?>
            {
                ["agent"] = new Dictionary<string, object?>
                {
                    ["first_message"] = definition.FirstMessage,
                    ["language"] = definition.Language,
                    ["prompt"] = new Dictionary<string, object?>
                    {
                        ["prompt"] = definition.Prompt,
                        ["llm"] = opts.AgentLlm,
                        ["timezone"] = "Europe/Stockholm",
                    },
                },
                ["tts"] = new Dictionary<string, object?>
                {
                    ["voice_id"] = definition.VoiceId,
                    ["model_id"] = opts.AgentTtsModelId,
                },
                ["conversation"] = new Dictionary<string, object?>
                {
                    ["max_duration_seconds"] = definition.MaxDurationSeconds,
                },
            },
            ["platform_settings"] = new Dictionary<string, object?>
            {
                // Private agent: conversations can only start through server-issued signed URLs.
                ["auth"] = new Dictionary<string, object?> { ["enable_auth"] = true },
                ["call_limits"] = new Dictionary<string, object?>
                {
                    ["agent_concurrency_limit"] = opts.AgentConcurrencyLimit,
                    ["daily_limit"] = opts.AgentDailyLimit,
                    ["bursting_enabled"] = false,
                },
                ["privacy"] = new Dictionary<string, object?> { ["record_voice"] = false },
            },
        };
    }

    public async Task<(bool Ok, string Message)> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            return (false, "Not configured (missing API key or disabled).");
        }

        try
        {
            using var response = await httpClient.GetAsync("/v1/user", cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return (true, "Connected.");
            }

            return (false, response.StatusCode == HttpStatusCode.Unauthorized
                ? "Invalid API key."
                : $"Provider error ({(int)response.StatusCode}).");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "ElevenLabs health check failed");
            return (false, "Connection failed.");
        }
    }

    private void EnsureConfigured()
    {
        if (!IsConfigured)
        {
            throw new ElevenLabsUnavailableException();
        }
    }

    private async Task EnsureSuccessAsync(HttpResponseMessage response, string operation, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        // Never include response bodies in exceptions: they may echo request content.
        logger.LogWarning("ElevenLabs {Operation} request failed with status {Status}", operation,
            (int)response.StatusCode);

        var message = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "ElevenLabs rejected the API key.",
            HttpStatusCode.TooManyRequests => "ElevenLabs rate limit reached. Try again shortly.",
            HttpStatusCode.PaymentRequired => "ElevenLabs credits are exhausted.",
            _ => $"ElevenLabs request failed ({(int)response.StatusCode}).",
        };
        await Task.CompletedTask;
        throw new HttpRequestException(message, null, response.StatusCode);
    }

    private sealed class VoicesResponse
    {
        [JsonPropertyName("voices")]
        public List<VoiceDto>? Voices { get; set; }
    }

    private sealed class VoiceDto
    {
        [JsonPropertyName("voice_id")]
        public string? VoiceId { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("category")]
        public string? Category { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("preview_url")]
        public string? PreviewUrl { get; set; }
    }

    private sealed class SignedUrlResponse
    {
        [JsonPropertyName("signed_url")]
        public string? SignedUrl { get; set; }
    }

    private sealed class CreateAgentResponse
    {
        [JsonPropertyName("agent_id")]
        public string? AgentId { get; set; }
    }
}
