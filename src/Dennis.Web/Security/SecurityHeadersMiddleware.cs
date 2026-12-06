namespace Dennis.Web.Security;

/// <summary>Adds standard security headers and a Content Security Policy.</summary>
public class SecurityHeadersMiddleware(RequestDelegate next, IConfiguration configuration)
{
    private readonly string _csp = BuildCsp(configuration);

    public async Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), geolocation=(), payment=(), usb=(), microphone=(self)";
        headers["Content-Security-Policy"] = _csp;

        await next(context);
    }

    private static string BuildCsp(IConfiguration configuration)
    {
        // Live conversations need the official ElevenLabs browser client (CDN module) and
        // websocket/API access. These sources are only allowed when the feature is enabled.
        var liveEnabled = configuration.GetValue<bool>("ElevenLabs:LiveConversationsEnabled");
        var scriptSrc = "script-src 'self'";
        var connectSrc = "connect-src 'self'";
        var mediaSrc = "media-src 'self' blob:";
        if (liveEnabled)
        {
            scriptSrc += " https://cdn.jsdelivr.net";
            connectSrc += " https://api.elevenlabs.io wss://api.elevenlabs.io https://api.us.elevenlabs.io wss://api.us.elevenlabs.io";
        }

        return string.Join("; ",
            "default-src 'self'",
            scriptSrc,
            "style-src 'self' 'unsafe-inline'",
            "img-src 'self' data:",
            "font-src 'self'",
            connectSrc,
            mediaSrc,
            "object-src 'none'",
            "frame-ancestors 'none'",
            "base-uri 'self'",
            "form-action 'self'");
    }
}
