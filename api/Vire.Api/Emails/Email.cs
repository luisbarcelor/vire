using System.Net;

namespace Vire.Api.Emails;

public sealed record EmailLink(string Label, Uri Address);

/// <summary>An email in Vire's design. All values are plain text.</summary>
public sealed record Email(string Subject, string Title, params IReadOnlyList<string> Paragraphs)
{
    /// <summary>Shown as a button after the paragraphs.</summary>
    public EmailLink? Link { get; init; }

    public string ToText()
    {
        string[] link = Link is null ? [] : [$"{Link.Label}:\n{Link.Address.AbsoluteUri}"];

        return string.Join("\n\n", [Title, .. Paragraphs, .. link, "Vire"]) + "\n";
    }

    // Email apps ignore most modern CSS, so the layout is a table and the styles are inline.
    public string ToHtml()
    {
        var paragraphs = string.Concat(Paragraphs.Select(paragraph =>
            $"""<p style="margin:16px 0 0">{WebUtility.HtmlEncode(paragraph)}</p>"""));
        var button = Link is null ? "" :
            $"""<p style="margin:24px 0 0"><a href="{WebUtility.HtmlEncode(Link.Address.AbsoluteUri)}" style="display:inline-block;padding:12px 20px;border-radius:8px;background:#157f1f;color:#fcfaf9;font-weight:600;text-decoration:none">{WebUtility.HtmlEncode(Link.Label)}</a></p>""";

        return $"""
            <!doctype html>
            <html lang="en">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <title>{WebUtility.HtmlEncode(Subject)}</title>
            </head>
            <body style="margin:0;background:#fcfaf9">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#fcfaf9">
                <tr>
                  <td align="center" style="padding:24px 16px">
                    <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:480px;text-align:left;color:#333333;font-family:system-ui,-apple-system,'Segoe UI',Roboto,Arial,sans-serif;font-size:16px;line-height:1.5">
                      <tr>
                        <td style="padding:0 0 16px;color:#157f1f;font-family:Georgia,serif;font-size:28px;font-weight:600">Vire</td>
                      </tr>
                      <tr>
                        <td style="padding:24px;border:1px solid #fedc97;border-radius:16px;background:#ffffff;overflow-wrap:anywhere">
                          <h1 style="margin:0;font-family:Georgia,serif;font-size:24px;font-weight:600;line-height:1.25">{WebUtility.HtmlEncode(Title)}</h1>
                          {paragraphs}
                          {button}
                        </td>
                      </tr>
                    </table>
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """;
    }
}
