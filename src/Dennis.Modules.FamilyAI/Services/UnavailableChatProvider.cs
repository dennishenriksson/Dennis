namespace Dennis.Modules.FamilyAI.Services;

/// <summary>
/// Production placeholder when no chat provider is configured. The conversation UI shows
/// an informative unavailable state instead of fabricating responses.
/// </summary>
public class UnavailableChatProvider : IChatProvider
{
    public string ProviderName => "Ej konfigurerad";

    public bool IsAvailable => false;

    public Task<string> GenerateReplyAsync(ChatContext context, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("No chat provider is configured.");
}
