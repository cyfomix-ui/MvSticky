using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace MvSticky.Services;

internal static class BrowserWindowUrlResolver
{
    private static readonly HashSet<string> BrowserProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome", "msedge", "firefox", "brave", "opera", "opera_gx", "vivaldi"
    };

    public static bool TryGetCurrentUrl(IntPtr hwnd, out string url)
    {
        url = string.Empty;
        if (hwnd == IntPtr.Zero || !LooksLikeBrowserProcess(hwnd))
        {
            return false;
        }

        try
        {
            var root = AutomationElement.FromHandle(hwnd);
            if (root is null)
            {
                return false;
            }

            var edits = root.FindAll(
                TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));

            var bestScore = int.MinValue;
            string? bestUrl = null;
            foreach (AutomationElement edit in edits)
            {
                string value;
                try
                {
                    if (!edit.TryGetCurrentPattern(ValuePattern.Pattern, out var pattern) || pattern is not ValuePattern valuePattern)
                    {
                        continue;
                    }
                    value = (valuePattern.Current.Value ?? string.Empty).Trim();
                }
                catch
                {
                    continue;
                }

                if (!TryNormalizeHttpUrl(value, out var candidate))
                {
                    continue;
                }

                var score = ScoreAddressBar(edit);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestUrl = candidate;
                }
            }

            if (!string.IsNullOrWhiteSpace(bestUrl) && bestScore >= 20)
            {
                url = bestUrl;
                return true;
            }
        }
        catch
        {
            // UI Automation support varies by browser/version. Capture still succeeds without URL.
        }

        return false;
    }

    private static int ScoreAddressBar(AutomationElement element)
    {
        var score = 0;
        string name = string.Empty;
        string automationId = string.Empty;
        string className = string.Empty;
        try { name = element.Current.Name ?? string.Empty; } catch { }
        try { automationId = element.Current.AutomationId ?? string.Empty; } catch { }
        try { className = element.Current.ClassName ?? string.Empty; } catch { }
        var hints = $"{name} {automationId} {className}".ToLowerInvariant();

        foreach (var token in new[] { "address", "location", "url", "omnibox", "search bar", "検索", "アドレス" })
        {
            if (hints.Contains(token, StringComparison.Ordinal))
            {
                score += 20;
            }
        }

        // Browser address bars are normally near the top of the selected window.
        try
        {
            var rect = element.Current.BoundingRectangle;
            if (!rect.IsEmpty && rect.Top >= 0)
            {
                score += rect.Top < 300 ? 10 : 0;
            }
        }
        catch { }

        return score;
    }

    private static bool TryNormalizeHttpUrl(string value, out string url)
    {
        url = string.Empty;
        var candidate = (value ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(candidate) || candidate.Contains(' '))
        {
            return false;
        }

        // Chromium browsers normally hide the scheme in the address bar. UI Automation therefore
        // often returns values such as "store.example.com/item/123" instead of the real
        // "https://store.example.com/item/123" URL. Re-add https only when the text looks like
        // a host name, while still rejecting ordinary search text.
        if (!candidate.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            var slash = candidate.IndexOf('/');
            var host = slash >= 0 ? candidate[..slash] : candidate;
            if (!LooksLikeHostName(host))
            {
                return false;
            }

            candidate = "https://" + candidate;
        }

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(uri.Host))
        {
            return false;
        }

        url = uri.AbsoluteUri;
        return true;
    }

    private static bool LooksLikeHostName(string value)
    {
        var host = (value ?? string.Empty).Trim().TrimEnd('.');
        if (host.Length < 3 || host.StartsWith('.') || host.EndsWith('.'))
        {
            return false;
        }

        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (System.Net.IPAddress.TryParse(host, out _))
        {
            return true;
        }

        var labels = host.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (labels.Length < 2)
        {
            return false;
        }

        foreach (var label in labels)
        {
            if (label.Length == 0 || label.StartsWith('-') || label.EndsWith('-'))
            {
                return false;
            }
            foreach (var ch in label)
            {
                if (!(char.IsLetterOrDigit(ch) || ch == '-'))
                {
                    return false;
                }
            }
        }

        return labels[^1].Length >= 2;
    }

    private static bool LooksLikeBrowserProcess(IntPtr hwnd)
    {
        try
        {
            _ = GetWindowThreadProcessId(hwnd, out var processId);
            if (processId == 0)
            {
                return false;
            }
            using var process = Process.GetProcessById(unchecked((int)processId));
            return BrowserProcesses.Contains(process.ProcessName);
        }
        catch
        {
            return false;
        }
    }

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
}
