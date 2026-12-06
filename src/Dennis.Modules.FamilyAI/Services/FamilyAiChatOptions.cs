namespace Dennis.Modules.FamilyAI.Services;

/// <summary>
/// Text chat provider configuration ("FamilyAI:Chat" section). Any OpenAI-compatible
/// Chat Completions endpoint works. The API key is strictly server-side.
/// </summary>
public class FamilyAiChatOptions
{
    public const string SectionName = "FamilyAI:Chat";

    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Base URL including the version segment, e.g. https://api.openai.com/v1.</summary>
    public string BaseUrl { get; set; } = "https://api.openai.com/v1";

    public string Model { get; set; } = "gpt-5.4-mini";

    public int TimeoutSeconds { get; set; } = 60;

    /// <summary>Maximum number of earlier messages sent as context.</summary>
    public int MaxHistoryMessages { get; set; } = 30;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(Model);
}
