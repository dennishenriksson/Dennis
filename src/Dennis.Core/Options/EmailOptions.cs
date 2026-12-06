namespace Dennis.Core.Options;

/// <summary>SMTP email configuration ("Email" section). Credentials are server-side only.</summary>
public class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>When false, no real email is sent (development uses the file sink).</summary>
    public bool Enabled { get; set; }

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = "dennis.";

    public bool UseTls { get; set; } = true;
}
