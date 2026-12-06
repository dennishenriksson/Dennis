using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dennis.Modules.FamilyAI.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dennis.Modules.FamilyAI.Services;

/// <summary>
/// Real text replies through an OpenAI-compatible Chat Completions API. Conversation
/// content is never logged; errors expose only status codes.
/// </summary>
public class OpenAiChatProvider(
    HttpClient httpClient,
    IOptions<FamilyAiChatOptions> options,
    ILogger<OpenAiChatProvider> logger) : IChatProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string ProviderName => $"OpenAI-kompatibel ({options.Value.Model})";

    public bool IsAvailable => options.Value.IsConfigured;

    public async Task<string> GenerateReplyAsync(ChatContext context, CancellationToken cancellationToken = default)
    {
        var opts = options.Value;
        var messages = new List<object>
        {
            new { role = "system", content = PersonalityPromptBuilder.Build(context.Personality, forVoice: false,
                context.MaxResponseLength) + $"\nAnvändaren heter {context.UserDisplayName}." },
        };

        foreach (var (role, personalityName, content) in context.History.TakeLast(Math.Max(1, opts.MaxHistoryMessages)))
        {
            if (role == MessageRole.User)
            {
                messages.Add(new { role = "user", content });
            }
            else if (personalityName == context.Personality.Name)
            {
                messages.Add(new { role = "assistant", content });
            }
            else
            {
                // Other personalities in group modes are attributed explicitly.
                messages.Add(new { role = "user", content = $"[{personalityName ?? "AI"} (AI) sa]: {content}" });
            }
        }

        var body = new Dictionary<string, object?>
        {
            ["model"] = opts.Model,
            ["messages"] = messages,
            // Reasoning models spend completion tokens on thinking; keep generous headroom.
            ["max_completion_tokens"] = Math.Max(2048, context.MaxResponseLength * 2),
        };

        using var response = await httpClient.PostAsJsonAsync("chat/completions", body, JsonOptions,
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Chat provider request failed with status {Status}", (int)response.StatusCode);
            throw new HttpRequestException(response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "AI-tjänsten avvisade API-nyckeln.",
                HttpStatusCode.TooManyRequests => "AI-tjänsten är överbelastad eller kvoten är slut. Försök igen om en stund.",
                _ => $"AI-tjänsten svarade med fel ({(int)response.StatusCode}).",
            }, null, response.StatusCode);
        }

        var payload = await response.Content.ReadFromJsonAsync<CompletionResponse>(JsonOptions, cancellationToken);
        var reply = payload?.Choices?.FirstOrDefault()?.Message?.Content?.Trim();
        if (string.IsNullOrEmpty(reply))
        {
            throw new HttpRequestException("AI-tjänsten returnerade inget svar.");
        }

        return reply.Length > context.MaxResponseLength ? reply[..context.MaxResponseLength] : reply;
    }

    private sealed class CompletionResponse
    {
        [JsonPropertyName("choices")]
        public List<Choice>? Choices { get; set; }
    }

    private sealed class Choice
    {
        [JsonPropertyName("message")]
        public ChoiceMessage? Message { get; set; }
    }

    private sealed class ChoiceMessage
    {
        [JsonPropertyName("content")]
        public string? Content { get; set; }
    }
}
