using Dennis.Core.Abstractions;

namespace Dennis.IntegrationTests;

/// <summary>Captures emails in memory instead of sending them.</summary>
public class CapturingEmailSender : IDennisEmailSender
{
    public List<(string To, string Subject, string Body)> Sent { get; } = [];

    public Task SendAsync(string toAddress, string subject, string htmlBody,
        CancellationToken cancellationToken = default)
    {
        lock (Sent)
        {
            Sent.Add((toAddress, subject, htmlBody));
        }

        return Task.CompletedTask;
    }
}
