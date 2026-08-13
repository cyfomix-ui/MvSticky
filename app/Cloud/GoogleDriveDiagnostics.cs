using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MvSticky.Cloud;

internal sealed class GoogleDriveApiException : HttpRequestException
{
    internal GoogleDriveApiException(
        string operation,
        string applicationErrorCode,
        HttpStatusCode statusCode,
        string googleReason,
        string googleMessage,
        string message)
        : base(message, null, statusCode)
    {
        Operation = operation;
        ApplicationErrorCode = applicationErrorCode;
        GoogleReason = googleReason;
        GoogleMessage = googleMessage;
    }

    internal string Operation { get; }
    internal string ApplicationErrorCode { get; }
    internal string GoogleReason { get; }
    internal string GoogleMessage { get; }
}

internal sealed class GoogleDriveErrorInfo
{
    internal int GoogleCode { get; init; }
    internal string Message { get; init; } = string.Empty;
    internal IReadOnlyList<string> Reasons { get; init; } = Array.Empty<string>();
    internal IReadOnlyList<string> ErrorMessages { get; init; } = Array.Empty<string>();
    internal string SafeBody { get; init; } = string.Empty;
    internal string PrimaryReason => Reasons.Count > 0 ? Reasons[0] : string.Empty;
}

internal static class GoogleDriveDiagnostics
{
    private const int MaxBodyLength = 2000;
    private static readonly string[] SensitiveNames =
    {
        "access_token", "refresh_token", "id_token", "authorization", "client_secret",
        "code", "code_verifier", "code_challenge", "password"
    };

    internal static GoogleDriveApiException CreateException(
        string operation,
        HttpStatusCode statusCode,
        string? reasonPhrase,
        string? responseBody)
    {
        var parsed = ParseError(responseBody);
        var reason = parsed.PrimaryReason;
        var applicationErrorCode = GetApplicationErrorCode(statusCode, reason);
        var advice = GetAdvice(statusCode, reason);

        var sb = new StringBuilder();
        sb.Append("Google Driveへの転送に失敗しました。\n\n")
          .Append("処理：").Append(operation).Append('\n')
          .Append("HTTP ").Append((int)statusCode).Append(' ').Append(reasonPhrase ?? statusCode.ToString());
        if (!string.IsNullOrWhiteSpace(reason))
            sb.Append("\nGoogle reason: ").Append(reason);
        if (!string.IsNullOrWhiteSpace(parsed.Message))
            sb.Append("\n詳細：").Append(parsed.Message);
        else if (parsed.ErrorMessages.Count > 0)
            sb.Append("\n詳細：").Append(parsed.ErrorMessages[0]);
        else if (!string.IsNullOrWhiteSpace(parsed.SafeBody))
            sb.Append("\n応答：").Append(parsed.SafeBody);
        if (!string.IsNullOrWhiteSpace(advice))
            sb.Append("\n\n").Append(advice);
        sb.Append("\nエラーコード：").Append(applicationErrorCode);

        return new GoogleDriveApiException(
            operation,
            applicationErrorCode,
            statusCode,
            reason,
            parsed.Message,
            sb.ToString());
    }

    internal static GoogleDriveErrorInfo ParseError(string? responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody)) return new GoogleDriveErrorInfo();
        try
        {
            using var document = JsonDocument.Parse(responseBody);
            var root = document.RootElement;
            var errorNode = root.TryGetProperty("error", out var nested) ? nested : root;
            var code = errorNode.TryGetProperty("code", out var codeNode) && codeNode.TryGetInt32(out var parsedCode)
                ? parsedCode : 0;
            var message = errorNode.TryGetProperty("message", out var messageNode) && messageNode.ValueKind == JsonValueKind.String
                ? SanitizeText(messageNode.GetString() ?? string.Empty) : string.Empty;
            var reasons = new List<string>();
            var messages = new List<string>();
            if (errorNode.TryGetProperty("errors", out var errorsNode) && errorsNode.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in errorsNode.EnumerateArray())
                {
                    if (item.TryGetProperty("reason", out var reasonNode) && reasonNode.ValueKind == JsonValueKind.String)
                    {
                        var reason = SanitizeText(reasonNode.GetString() ?? string.Empty);
                        if (!string.IsNullOrWhiteSpace(reason)) reasons.Add(reason);
                    }
                    if (item.TryGetProperty("message", out var itemMessageNode) && itemMessageNode.ValueKind == JsonValueKind.String)
                    {
                        var itemMessage = SanitizeText(itemMessageNode.GetString() ?? string.Empty);
                        if (!string.IsNullOrWhiteSpace(itemMessage)) messages.Add(itemMessage);
                    }
                }
            }
            return new GoogleDriveErrorInfo
            {
                GoogleCode = code,
                Message = Limit(message),
                Reasons = reasons,
                ErrorMessages = messages,
                SafeBody = Limit(SanitizeJson(root))
            };
        }
        catch (JsonException)
        {
            return new GoogleDriveErrorInfo { SafeBody = Limit(SanitizeText(responseBody)) };
        }
    }

    internal static bool IsRateLimit(HttpStatusCode statusCode, string? responseBody)
    {
        if (statusCode == HttpStatusCode.TooManyRequests) return true;
        if (statusCode != HttpStatusCode.Forbidden) return false;
        var reason = ParseError(responseBody).PrimaryReason;
        return string.Equals(reason, "rateLimitExceeded", StringComparison.OrdinalIgnoreCase)
            || string.Equals(reason, "userRateLimitExceeded", StringComparison.OrdinalIgnoreCase);
    }

    internal static string GetApplicationErrorCode(HttpStatusCode statusCode, string? reason)
    {
        if (string.Equals(reason, "accessNotConfigured", StringComparison.OrdinalIgnoreCase)
            || string.Equals(reason, "serviceDisabled", StringComparison.OrdinalIgnoreCase))
            return "CLOUD_GOOGLE_DRIVE_API_DISABLED";
        if (string.Equals(reason, "insufficientPermissions", StringComparison.OrdinalIgnoreCase)
            || string.Equals(reason, "insufficientAuthenticationScopes", StringComparison.OrdinalIgnoreCase))
            return "CLOUD_GOOGLE_DRIVE_SCOPE_INSUFFICIENT";
        if (string.Equals(reason, "insufficientFilePermissions", StringComparison.OrdinalIgnoreCase))
            return "CLOUD_GOOGLE_DRIVE_FILE_PERMISSION_DENIED";
        if (string.Equals(reason, "notSupportedForAppDataFolderFiles", StringComparison.OrdinalIgnoreCase))
            return "CLOUD_GOOGLE_APPDATA_OPERATION_UNSUPPORTED";
        if (string.Equals(reason, "rateLimitExceeded", StringComparison.OrdinalIgnoreCase)
            || string.Equals(reason, "userRateLimitExceeded", StringComparison.OrdinalIgnoreCase)
            || statusCode == HttpStatusCode.TooManyRequests)
            return "CLOUD_GOOGLE_DRIVE_RATE_LIMITED";
        if (string.Equals(reason, "storageQuotaExceeded", StringComparison.OrdinalIgnoreCase))
            return "CLOUD_GOOGLE_DRIVE_STORAGE_FULL";
        if (statusCode == HttpStatusCode.Unauthorized)
            return "CLOUD_GOOGLE_DRIVE_UNAUTHORIZED";
        if (statusCode == HttpStatusCode.Forbidden)
            return "CLOUD_GOOGLE_DRIVE_FORBIDDEN";
        return "CLOUD_GOOGLE_DRIVE_REQUEST_FAILED";
    }

    private static string GetAdvice(HttpStatusCode statusCode, string? reason)
    {
        if (string.Equals(reason, "accessNotConfigured", StringComparison.OrdinalIgnoreCase)
            || string.Equals(reason, "serviceDisabled", StringComparison.OrdinalIgnoreCase))
            return "Google Drive APIが有効になっていません。OAuth Client IDを作成したものと同じGoogle CloudプロジェクトでGoogle Drive APIを有効にしてください。反映まで数分かかる場合があります。\n案内URL：https://console.cloud.google.com/apis/library/drive.googleapis.com";
        if (string.Equals(reason, "insufficientPermissions", StringComparison.OrdinalIgnoreCase)
            || string.Equals(reason, "insufficientAuthenticationScopes", StringComparison.OrdinalIgnoreCase))
            return "Google Driveのアプリ専用領域への権限が不足しています。一度ログアウトしてから、再度Googleへログインしてください。";
        if (string.Equals(reason, "insufficientFilePermissions", StringComparison.OrdinalIgnoreCase))
            return "対象となるGoogle Driveファイルへの権限がありません。";
        if (string.Equals(reason, "notSupportedForAppDataFolderFiles", StringComparison.OrdinalIgnoreCase))
            return "Google Driveのアプリ専用領域では、この操作を使用できません。転送データ構造を確認してください。";
        if (string.Equals(reason, "rateLimitExceeded", StringComparison.OrdinalIgnoreCase)
            || string.Equals(reason, "userRateLimitExceeded", StringComparison.OrdinalIgnoreCase)
            || statusCode == HttpStatusCode.TooManyRequests)
            return "Google Drive APIの利用上限に達しました。時間を置いて再試行してください。";
        if (string.Equals(reason, "storageQuotaExceeded", StringComparison.OrdinalIgnoreCase))
            return "Google Driveの保存容量が不足しています。";
        if ((int)statusCode >= 500)
            return "Google Driveで一時的な問題が発生しています。時間を置いて再試行してください。";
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
        if (IsSensitive(propertyName))
        {
            writer.WriteStringValue("***");
            return;
        }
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
            case JsonValueKind.String:
                writer.WriteStringValue(SanitizeText(element.GetString() ?? string.Empty));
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
            result = Regex.Replace(
                result,
                $"(?i)({Regex.Escape(name)}\\s*[:=]\\s*)([^\\s,;&]+)",
                "$1***");
        }
        return result;
    }

    private static string Limit(string value) => value.Length <= MaxBodyLength ? value : value[..MaxBodyLength] + "…";
}
