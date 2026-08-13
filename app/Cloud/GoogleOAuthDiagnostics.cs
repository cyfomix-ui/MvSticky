using System;
using System.Net;
using System.Text;
using System.Text.Json;

namespace MvSticky.Cloud;

internal sealed class GoogleOAuthException : InvalidOperationException
{
    public GoogleOAuthException(string errorCode, string? googleError, string message)
        : base(message)
    {
        ErrorCode = errorCode;
        GoogleError = googleError ?? string.Empty;
    }

    public string ErrorCode { get; }
    public string GoogleError { get; }
}

internal static class GoogleOAuthDiagnostics
{
    private static readonly string[] SensitiveNames =
    {
        "access_token", "refresh_token", "id_token", "code", "code_verifier",
        "code_challenge", "client_secret", "authorization"
    };

    internal static GoogleOAuthException CreateException(
        string operation,
        string applicationErrorCode,
        HttpStatusCode statusCode,
        string? reasonPhrase,
        string responseBody)
    {
        var parsed = ParseError(responseBody);
        var sb = new StringBuilder();
        sb.Append(operation).Append("に失敗しました。\n\n")
          .Append("HTTP ").Append((int)statusCode).Append(' ').Append(reasonPhrase ?? statusCode.ToString());
        if (!string.IsNullOrWhiteSpace(parsed.Error))
            sb.Append("\nGoogle error: ").Append(parsed.Error);
        if (!string.IsNullOrWhiteSpace(parsed.Description))
            sb.Append("\n詳細: ").Append(parsed.Description);
        if (string.IsNullOrWhiteSpace(parsed.Error) && !string.IsNullOrWhiteSpace(parsed.SafeBody))
            sb.Append("\n応答: ").Append(parsed.SafeBody);
        var advice = GetAdvice(parsed.Error, statusCode);
        if (!string.IsNullOrWhiteSpace(advice)) sb.Append("\n\n").Append(advice);
        sb.Append("\nエラーコード: ").Append(applicationErrorCode);
        return new GoogleOAuthException(applicationErrorCode, parsed.Error, sb.ToString());
    }

    internal static (string Error, string Description, string SafeBody) ParseError(string? responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody)) return (string.Empty, string.Empty, string.Empty);
        try
        {
            using var document = JsonDocument.Parse(responseBody);
            var root = document.RootElement;
            var error = root.TryGetProperty("error", out var errorNode) && errorNode.ValueKind == JsonValueKind.String
                ? errorNode.GetString() ?? string.Empty : string.Empty;
            var description = root.TryGetProperty("error_description", out var descriptionNode) && descriptionNode.ValueKind == JsonValueKind.String
                ? descriptionNode.GetString() ?? string.Empty : string.Empty;
            return (Limit(SanitizeText(error)), Limit(SanitizeText(description)), Limit(SanitizeJson(root)));
        }
        catch (JsonException)
        {
            return (string.Empty, string.Empty, Limit(SanitizeText(responseBody)));
        }
    }

    internal static bool ShouldDeleteStoredToken(GoogleOAuthException exception) =>
        string.Equals(exception.GoogleError, "invalid_grant", StringComparison.OrdinalIgnoreCase);

    private static string GetAdvice(string? googleError, HttpStatusCode statusCode)
    {
        if (string.Equals(googleError, "invalid_client", StringComparison.OrdinalIgnoreCase))
            return "Google OAuthクライアントの設定を確認してください。Desktop app用Client IDが公式Releaseに組み込まれている必要があります。";
        if (string.Equals(googleError, "invalid_grant", StringComparison.OrdinalIgnoreCase))
            return "認証情報を使用できませんでした。もう一度Googleへログインしてください。繰り返す場合はPKCEとredirect_uriを確認してください。";
        if (string.Equals(googleError, "redirect_uri_mismatch", StringComparison.OrdinalIgnoreCase))
            return "Google認証の戻り先が一致しません。Desktop app用OAuthクライアントを確認してください。";
        if (string.Equals(googleError, "access_denied", StringComparison.OrdinalIgnoreCase))
            return "Googleログインまたはアクセス許可がキャンセルされました。";
        if ((int)statusCode == 429)
            return "Google APIの利用上限に達しました。しばらく待ってから再試行してください。";
        if ((int)statusCode >= 500)
            return "Googleのサービスで一時的な問題が発生しています。時間を置いて再試行してください。";
        return string.Empty;
    }

    private static string SanitizeJson(JsonElement element)
    {
        using var stream = new System.IO.MemoryStream();
        using (var writer = new Utf8JsonWriter(stream)) WriteSanitized(writer, element, null);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteSanitized(Utf8JsonWriter writer, JsonElement element, string? propertyName)
    {
        if (IsSensitive(propertyName)) { writer.WriteStringValue("***"); return; }
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject())
                {
                    writer.WritePropertyName(property.Name);
                    WriteSanitized(writer, property.Value, property.Name);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray()) WriteSanitized(writer, item, propertyName);
                writer.WriteEndArray();
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }

    private static bool IsSensitive(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        foreach (var sensitive in SensitiveNames)
            if (string.Equals(name, sensitive, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static string SanitizeText(string value)
    {
        var result = value.Replace("\0", string.Empty, StringComparison.Ordinal);
        foreach (var name in SensitiveNames)
        {
            result = System.Text.RegularExpressions.Regex.Replace(
                result,
                $"(?i)({System.Text.RegularExpressions.Regex.Escape(name)}\\s*[:=]\\s*)([^\\s,;]+)",
                "$1***");
        }
        return result;
    }

    private static string Limit(string value) => value.Length <= 2000 ? value : value[..2000] + "…";
}
