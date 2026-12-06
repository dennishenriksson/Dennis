using Dennis.Core.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dennis.Infrastructure.Email;

/// <summary>
/// DEVELOPMENT ONLY: writes emails as HTML files to App_Data/dev-emails instead of sending.
/// Refuses to operate outside the Development environment so it can never be enabled
/// accidentally in production.
/// </summary>
public class FileEmailSender : IDennisEmailSender
{
    private readonly string _directory;
    private readonly ILogger<FileEmailSender> _logger;

    public FileEmailSender(IHostEnvironment environment, ILogger<FileEmailSender> logger)
    {
        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "FileEmailSender is a development-only email sink and must not run outside Development.");
        }

        _directory = Path.Combine(environment.ContentRootPath, "App_Data", "dev-emails");
        _logger = logger;
    }

    public async Task SendAsync(string toAddress, string subject, string htmlBody,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_directory);
        var safeSubject = string.Concat(subject.Split(Path.GetInvalidFileNameChars()));
        var fileName = $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{safeSubject}.html";
        var path = Path.Combine(_directory, fileName);
        var content = $"<!-- To: {toAddress} -->\n<!-- Subject: {subject} -->\n{htmlBody}";
        await File.WriteAllTextAsync(path, content, cancellationToken);
        _logger.LogInformation("DEV EMAIL written to {Path} (to: {To})", path, toAddress);
    }
}
