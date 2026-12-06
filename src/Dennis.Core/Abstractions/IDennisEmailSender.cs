namespace Dennis.Core.Abstractions;

/// <summary>Sends transactional email. Implementations must never log message bodies.</summary>
public interface IDennisEmailSender
{
    Task SendAsync(string toAddress, string subject, string htmlBody, CancellationToken cancellationToken = default);
}
