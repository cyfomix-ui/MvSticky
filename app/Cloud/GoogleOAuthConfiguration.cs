using System;
using System.Collections.Generic;

namespace MvSticky.Cloud;

public static class GoogleOAuthConfiguration
{
    public static string ClientId => GoogleOAuthBuildConfiguration.DesktopClientId;
    public static string ClientSecret => GoogleOAuthBuildConfiguration.DesktopClientSecret;
    public static bool IsConfigured => IsValidDesktopClientId(ClientId);
    public static bool IsClientSecretConfigured => IsValidDesktopClientSecret(ClientSecret);
    public static bool IsOfficialCloudBuild => GoogleOAuthBuildConfiguration.IsOfficialCloudBuild && IsConfigured && IsClientSecretConfigured;

    public const string AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    public const string TokenEndpoint = "https://oauth2.googleapis.com/token";
    public const string RevokeEndpoint = "https://oauth2.googleapis.com/revoke";
    public const string UserInfoEndpoint = "https://openidconnect.googleapis.com/v1/userinfo";
    public const string OfficialReleaseUrl = "https://github.com/cyfomix-ui/MvSticky/releases";

    public const string GmailComposeScope = "https://www.googleapis.com/auth/gmail.compose";

    public static IReadOnlyList<string> Scopes { get; } = new[]
    {
        "openid",
        "email",
        "profile",
        "https://www.googleapis.com/auth/drive.appdata"
    };

    public static IReadOnlyList<string> GmailComposeScopes { get; } = new[]
    {
        "openid",
        "email",
        "profile",
        "https://www.googleapis.com/auth/drive.appdata",
        GmailComposeScope
    };

    public static string Scope => string.Join(" ", Scopes);
    public static string GmailComposeScopeList => string.Join(" ", GmailComposeScopes);

    public static bool IsValidDesktopClientSecret(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 300 || value != value.Trim()) return false;
        if (value.IndexOfAny(new[] { '\r', '\n', '\t' }) >= 0) return false;
        if (value.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("PLACEHOLDER", StringComparison.OrdinalIgnoreCase)) return false;
        foreach (var ch in value)
        {
            if (!(char.IsLetterOrDigit(ch) || ch is '.' or '_' or '~' or '-')) return false;
        }
        return value.Length >= 8;
    }

    public static bool IsValidDesktopClientId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 240 || value != value.Trim()) return false;
        if (value.IndexOfAny(new[] { '\r', '\n', '\t' }) >= 0) return false;
        if (!value.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal)) return false;
        if (value.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("PLACEHOLDER", StringComparison.OrdinalIgnoreCase)) return false;
        foreach (var ch in value)
        {
            if (!(char.IsLetterOrDigit(ch) || ch is '.' or '_' or '-')) return false;
        }
        return value.Length >= 40;
    }
}
