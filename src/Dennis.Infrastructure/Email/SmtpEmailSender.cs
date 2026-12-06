using Dennis.Core.Abstractions;
using Dennis.Core.Options;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Dennis.Infrastructure.Email;

/// <summary>Production SMTP email sender (MailKit). Never logs message bodies.</summary>
public class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IDennisEmailSender
{
    public async Task SendAsync(string toAddress, string subject, string htmlBody,
        CancellationToken cancellationToken = default)
    {
        var o = options.Value;
        if (!o.Enabled || string.IsNullOrWhiteSpace(o.Host))
        {
            logger.LogWarning("Email delivery is not configured; message to {To} was not sent", toAddress);
            throw new InvalidOperationException("Email delivery is not configured.");
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(o.FromName, o.FromAddress));
        message.To.Add(MailboxAddress.Parse(toAddress));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

        using var client = new SmtpClient();
        var security = o.UseTls ? SecureSocketOptions.StartTlsWhenAvailable : SecureSocketOptions.Auto;
        await client.ConnectAsync(o.Host, o.Port, security, cancellationToken);
        if (!string.IsNullOrEmpty(o.Username))
        {
            await client.AuthenticateAsync(o.Username, o.Password, cancellationToken);
        }

        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
        logger.LogInformation("Email sent to {To} with subject {Subject}", toAddress, subject);
    }
}
