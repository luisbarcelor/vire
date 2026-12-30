using System.Net;

namespace Vire.Api.Emails;

/// <summary>An email in Vire's design. All values are plain text.</summary>
public sealed record Email(string Subject, string Title, params IReadOnlyList<string> Paragraphs)
{
    public string ToText() => string.Join("\n\n", [Title, .. Paragraphs, "Vire"]) + "\n";

    // Email apps ignore most modern CSS, so the layout is a table and the styles are inline.
    public string ToHtml()
    {
        var paragraphs = string.Concat(Paragraphs.Select(paragraph =>
            $"""<p style="margin:16px 0 0">{WebUtility.HtmlEncode(paragraph)}</p>"""));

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
