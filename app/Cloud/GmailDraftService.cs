using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MvSticky.Cloud;

internal sealed class GmailApiException : InvalidOperationException
{
    public GmailApiException(HttpStatusCode statusCode, string message, string responseBody)
        : base(message)
    {
        StatusCode = statusCode;
        ResponseBody = responseBody;
    }

    public HttpStatusCode StatusCode { get; }
    public string ResponseBody { get; }
}

internal sealed class GmailDraftService
{
    private static readonly HttpClient SharedHttpClient = new() { Timeout = TimeSpan.FromSeconds(60) };
    private readonly HttpClient _http;
    private readonly GoogleOAuthService _oauth;

    public GmailDraftService() : this(SharedHttpClient, new GoogleOAuthService()) { }

    internal GmailDraftService(HttpClient httpClient, GoogleOAuthService oauthService)
    {
        _http = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _oauth = oauthService ?? throw new ArgumentNullException(nameof(oauthService));
    }

    public bool HasGmailComposeAuthorization => _oauth.HasScope(GoogleOAuthConfiguration.GmailComposeScope);

    public Task<GoogleTokenRecord> AuthorizeGmailAsync(CancellationToken cancellationToken) =>
        _oauth.AuthenticateForGmailAsync(cancellationToken);

    public async Task<string> CreateDraftAsync(
        string subject,
        string body,
        byte[]? inlinePng,
        CancellationToken cancellationToken)
    {
        var token = await _oauth.GetValidTokenAsync(false, cancellationToken).ConfigureAwait(false);
        if (!GoogleOAuthService.RecordHasScope(token, GoogleOAuthConfiguration.GmailComposeScope))
            throw new InvalidOperationException("Gmail下書き権限がありません。Gmail権限を再取得してください。");

        var rawMessage = BuildRawMessage(subject, body, inlinePng);
        var payload = JsonSerializer.Serialize(new { message = new { raw = Base64Url(Encoding.UTF8.GetBytes(rawMessage)) } });
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://gmail.googleapis.com/gmail/v1/users/me/drafts")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);

        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new GmailApiException(
                response.StatusCode,
                $"Gmail下書きの作成に失敗しました。HTTP {(int)response.StatusCode} {response.ReasonPhrase}",
                json);
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("id", out var id) ? id.GetString() ?? string.Empty : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    internal static string BuildRawMessage(string subject, string body, byte[]? inlinePng)
    {
        subject ??= string.Empty;
        body ??= string.Empty;
        var subjectHeader = EncodeHeader(subject);

        if (inlinePng is null || inlinePng.Length == 0)
        {
            var plain = Convert.ToBase64String(Encoding.UTF8.GetBytes(body));
            return string.Join("\r\n", new[]
            {
                "MIME-Version: 1.0",
                $"Subject: {subjectHeader}",
                "Content-Type: text/plain; charset=UTF-8",
                "Content-Transfer-Encoding: base64",
                string.Empty,
                WrapBase64(plain)
            });
        }

        var boundary = "mvsticky_related_" + Guid.NewGuid().ToString("N");
        var htmlBody = "<html><body style=\"font-family:sans-serif;white-space:pre-wrap\">" + HtmlEncode(body) +
                       "<br><br><img src=\"cid:mvsticky-note\" alt=\"MvSticky note\"></body></html>";
        var htmlBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(htmlBody));
        var imageBase64 = Convert.ToBase64String(inlinePng);

        var sb = new StringBuilder();
        sb.Append("MIME-Version: 1.0\r\n");
        sb.Append("Subject: ").Append(subjectHeader).Append("\r\n");
        sb.Append("Content-Type: multipart/related; boundary=\"").Append(boundary).Append("\"\r\n\r\n");

        sb.Append("--").Append(boundary).Append("\r\n");
        sb.Append("Content-Type: text/html; charset=UTF-8\r\n");
        sb.Append("Content-Transfer-Encoding: base64\r\n\r\n");
        sb.Append(WrapBase64(htmlBase64)).Append("\r\n");

        sb.Append("--").Append(boundary).Append("\r\n");
        sb.Append("Content-Type: image/png; name=\"MvSticky.png\"\r\n");
        sb.Append("Content-Transfer-Encoding: base64\r\n");
        sb.Append("Content-ID: <mvsticky-note>\r\n");
        sb.Append("Content-Disposition: inline; filename=\"MvSticky.png\"\r\n\r\n");
        sb.Append(WrapBase64(imageBase64)).Append("\r\n");
        sb.Append("--").Append(boundary).Append("--\r\n");
        return sb.ToString();
    }

    private static string EncodeHeader(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var asciiOnly = true;
        foreach (var ch in value)
        {
            if (ch > 0x7f) { asciiOnly = false; break; }
        }
        return asciiOnly ? value.Replace("\r", " ").Replace("\n", " ")
            : "=?UTF-8?B?" + Convert.ToBase64String(Encoding.UTF8.GetBytes(value.Replace("\r", " ").Replace("\n", " "))) + "?=";
    }

    private static string HtmlEncode(string value) => (value ?? string.Empty)
        .Replace("&", "&amp;")
        .Replace("<", "&lt;")
        .Replace(">", "&gt;")
        .Replace("\"", "&quot;")
        .Replace("'", "&#39;")
        .Replace("\r\n", "\n")
        .Replace("\r", "\n")
        .Replace("\n", "<br>");

    private static string WrapBase64(string value)
    {
        var sb = new StringBuilder(value.Length + value.Length / 76 * 2);
        for (var i = 0; i < value.Length; i += 76)
        {
            if (i > 0) sb.Append("\r\n");
            sb.Append(value, i, Math.Min(76, value.Length - i));
        }
        return sb.ToString();
    }

    private static string Base64Url(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
