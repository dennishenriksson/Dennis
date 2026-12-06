using System.Text.Encodings.Web;

namespace Dennis.Infrastructure.Email;

/// <summary>Branded transactional email templates (Swedish, matching the portal design).</summary>
public static class EmailTemplates
{
    public static string Invitation(string displayName, string link, int validHours) => Wrap(
        "Välkommen till dennis.",
        $"""
        <p>Hej {Html(displayName)},</p>
        <p>Du har blivit inbjuden till <strong>dennis.</strong> – en privat portal med personliga applikationer.</p>
        <p>Klicka på knappen nedan för att välja ditt lösenord och aktivera ditt konto.
        Länken är giltig i {validHours} timmar och kan bara användas en gång.</p>
        {Button(link, "Aktivera konto")}
        <p class="muted">Om du inte väntade dig den här inbjudan kan du ignorera det här meddelandet.</p>
        """);

    public static string PasswordReset(string displayName, string link) => Wrap(
        "Återställ ditt lösenord",
        $"""
        <p>Hej {Html(displayName)},</p>
        <p>Vi har tagit emot en begäran om att återställa lösenordet för ditt konto på <strong>dennis.</strong></p>
        {Button(link, "Välj nytt lösenord")}
        <p class="muted">Om du inte begärde detta kan du ignorera meddelandet – ditt lösenord förblir oförändrat.</p>
        """);

    private static string Button(string link, string label) =>
        $"""<p style="margin:28px 0;"><a href="{HtmlAttr(link)}" style="background:#1a1a1a;color:#ffffff;padding:12px 28px;border-radius:8px;text-decoration:none;font-weight:600;display:inline-block;">{Html(label)}</a></p>""";

    private static string Wrap(string title, string body) =>
        $"""
        <!DOCTYPE html>
        <html lang="sv">
        <head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"></head>
        <body style="margin:0;padding:0;background:#f4f4f2;font-family:'Segoe UI',system-ui,-apple-system,sans-serif;color:#1a1a1a;">
          <div style="max-width:560px;margin:0 auto;padding:40px 24px;">
            <p style="font-size:22px;font-weight:700;letter-spacing:-0.5px;margin:0 0 24px;">dennis<span style="color:#c96f4a;">.</span></p>
            <div style="background:#ffffff;border-radius:16px;padding:32px;box-shadow:0 1px 4px rgba(0,0,0,0.06);">
              <h1 style="font-size:19px;margin:0 0 16px;">{Html(title)}</h1>
              {body}
            </div>
            <p style="color:#8a8a86;font-size:12px;margin-top:24px;text-align:center;">dennis. – privat applikationsportal</p>
          </div>
        </body>
        </html>
        """;

    private static string Html(string value) => HtmlEncoder.Default.Encode(value);

    private static string HtmlAttr(string value) => HtmlEncoder.Default.Encode(value);
}
