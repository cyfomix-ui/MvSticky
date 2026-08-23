using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using MvSticky.Services;

namespace MvSticky.Windows;

public sealed class BrowserExtensionInstallHelpWindow : Window
{
    private readonly WebView2 _webView;
    private readonly List<ProfileCandidate> _profiles;
    private readonly List<ExtensionCandidate> _extensions;

    private static readonly Brush WindowBackground = new SolidColorBrush(Color.FromRgb(18, 19, 24));

    public BrowserExtensionInstallHelpWindow()
    {
        Title = UiText.T("MvSticky 拡張機能 Install Help", "MvSticky Extension Install Help");
        Width = 980;
        Height = 760;
        MinWidth = 760;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = WindowBackground;

        _profiles = FindProfiles();
        _extensions = FindExtensionCandidates(_profiles);

        _webView = new WebView2();
        Content = _webView;
        UiText.ApplyToWindow(this);
        Loaded += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        try
        {
            await _webView.EnsureCoreWebView2Async(await WebView2EnvironmentService.GetEnvironmentAsync());
            _webView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;
            _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            _webView.CoreWebView2.NavigateToString(BuildHtml());
        }
        catch (Exception ex)
        {
            MessageBox.Show(UiText.T("Install Helpの表示に失敗しました。\n", "Failed to show Install Help.\n") + ex.Message, "MvSticky", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var document = JsonDocument.Parse(e.WebMessageAsJson);
            var root = document.RootElement;
            var action = root.TryGetProperty("action", out var actionElement) ? actionElement.GetString() ?? string.Empty : string.Empty;
            var text = root.TryGetProperty("text", out var textElement) ? textElement.GetString() ?? string.Empty : string.Empty;

            switch (action)
            {
                case "copy":
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        Clipboard.SetText(text);
                        ShowToast(UiText.T("コピーしました: ", "Copied: ") + text);
                    }
                    break;

                case "openFolder":
                    OpenFolder(text);
                    break;

                case "openChromeExtensions":
                    OpenBrowserExtensionsPage("chrome");
                    break;

                case "openEdgeExtensions":
                    OpenBrowserExtensionsPage("edge");
                    break;

                case "openChromeWebStore":
                    OpenBrowserUrl("chrome", "https://chromewebstore.google.com/");
                    break;

                case "openEdgeAddons":
                    OpenBrowserUrl("edge", "https://microsoftedge.microsoft.com/addons/");
                    break;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(UiText.T("操作に失敗しました。\n", "Operation failed.\n") + ex.Message, "MvSticky", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ShowToast(string message)
    {
        try
        {
            var safe = JsonSerializer.Serialize(message);
            _webView.CoreWebView2?.ExecuteScriptAsync($"showToast({safe});");
        }
        catch
        {
        }
    }

    private static void OpenFolder(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                return;
            }

            var parent = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(parent) && Directory.Exists(parent))
            {
                Process.Start(new ProcessStartInfo(parent) { UseShellExecute = true });
            }
        }
        catch
        {
        }
    }

    private static void OpenBrowserExtensionsPage(string browser)
    {
        var url = string.Equals(browser, "edge", StringComparison.OrdinalIgnoreCase)
            ? "edge://extensions/"
            : "chrome://extensions/";

        if (!OpenBrowserUrl(browser, url))
        {
            MessageBox.Show(url + UiText.T(" を外部ブラウザで開けませんでした。手動でChrome/Edgeのアドレスバーへ入力してください。", " could not be opened in an external browser. Enter it manually in the Chrome/Edge address bar."), "MvSticky");
        }
    }

    private static bool OpenBrowserUrl(string browser, string url)
    {
        var exe = FindBrowserExecutable(browser);
        if (!string.IsNullOrWhiteSpace(exe) && File.Exists(exe))
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = "--new-window \"" + url + "\"",
                    UseShellExecute = false
                });
                return true;
            }
            catch
            {
            }
        }

        var command = string.Equals(browser, "edge", StringComparison.OrdinalIgnoreCase) ? "msedge.exe" : "chrome.exe";
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = command,
                    Arguments = "--new-window \"" + url + "\"",
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string? FindBrowserExecutable(string browser)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        var candidates = string.Equals(browser, "edge", StringComparison.OrdinalIgnoreCase)
            ? new[]
            {
                Path.Combine(programFiles, "Microsoft", "Edge", "Application", "msedge.exe"),
                Path.Combine(programFilesX86, "Microsoft", "Edge", "Application", "msedge.exe"),
                Path.Combine(local, "Microsoft", "Edge", "Application", "msedge.exe")
            }
            : new[]
            {
                Path.Combine(programFiles, "Google", "Chrome", "Application", "chrome.exe"),
                Path.Combine(programFilesX86, "Google", "Chrome", "Application", "chrome.exe"),
                Path.Combine(local, "Google", "Chrome", "Application", "chrome.exe")
            };

        return candidates.FirstOrDefault(File.Exists);
    }

    private string BuildHtml()
    {
        var profilesHtml = BuildProfilesHtml();
        var extensionsHtml = BuildExtensionsHtml();

        var html = """
<!doctype html>
<html lang="ja">
<head>
<meta charset="utf-8">
<title>MvSticky Extension Install Help</title>
<style>
:root { color-scheme: dark; }
body { margin: 0; padding: 20px; font-family: "Yu Gothic UI", Meiryo, system-ui, sans-serif; background:#101116; color:#eef0f6; }
h1 { font-size: 24px; margin: 0 0 14px; }
h2 { font-size: 18px; margin: 0 0 10px; }
p { color:#c9cedc; line-height: 1.55; margin: 6px 0; }
.panel { background:#181a21; border:1px solid #4e5365; border-radius:12px; padding:16px; margin: 0 0 16px; box-shadow:0 8px 20px rgba(0,0,0,.25); }
.step { display:inline-flex; align-items:center; justify-content:center; width:28px; height:28px; border-radius:50%; background:#78d8a8; color:#07120d; font-weight:700; margin-right:8px; }
button { background:#222532; color:#f4f6ff; border:1px solid #626981; border-radius:8px; padding:8px 12px; margin:4px 6px 4px 0; cursor:pointer; font-size:14px; }
button:hover { background:#30364a; border-color:#8a94b5; }
.code { font-family: Consolas, "Cascadia Mono", monospace; background:#0c0d12; border:1px solid #404656; border-radius:6px; padding:8px; color:#dce5ff; word-break:break-all; }
.row { border-top:1px solid #303443; padding:10px 0; }
.row:first-child { border-top:none; }
.badge { display:inline-block; font-size:12px; border:1px solid #61708a; border-radius:999px; padding:2px 8px; color:#cbd5ea; margin-left:6px; }
.exists { color:#93e5b4; }
.missing { color:#e5b093; }
.small { color:#aeb6c9; font-size:12px; }
.warn { color:#ffd897; }
.grid { display:grid; grid-template-columns: 140px 1fr; gap:6px 10px; align-items:start; }
.toast { position: fixed; right: 18px; bottom: 18px; max-width: 70vw; background:#78d8a8; color:#07120d; border-radius:10px; padding:10px 14px; font-weight:700; opacity:0; transform: translateY(10px); transition:.18s; }
.toast.show { opacity:1; transform: translateY(0); }
</style>
</head>
<body>
<h1>MvSticky WebView2 拡張機能 Install Help</h1>
<p>WebView2へ入れる拡張機能は、<b>manifest.jsonを含む解凍済みフォルダ</b>を選んでInstallします。Chrome/Edgeに入っている拡張を探す時は、下の手順で対象フォルダを確認してください。</p>

<section class="panel">
<h2><span class="step">1</span>Chrome / Edge の拡張管理画面を開く</h2>
<p>Chrome側で対象拡張が入っているか確認します。画面右上の<b>開発者モード</b>をONにすると、拡張IDが表示されます。</p>
<button onclick="send('openChromeExtensions','')">chrome://extensions/ をChromeで開く</button>
<button onclick="send('openEdgeExtensions','')">edge://extensions/ をEdgeで開く</button>
<button onclick="send('openChromeWebStore','')">Chrome Web StoreをChromeで開く</button>
<button onclick="send('openEdgeAddons','')">Edge Add-onsをEdgeで開く</button>
<p class="warn">※ chrome://extensions/ と Chrome Web Store はWebView2内部ではなく、外部Chrome/Edgeで開きます。</p>
</section>

<section class="panel">
<h2><span class="step">2</span>Profile / Extensions フォルダ候補</h2>
<p>Chromeは Default 以外に Profile 1 / Profile 2 などへ拡張が入ることがあります。存在するProfileの Extensions フォルダを表示しています。</p>
""" + profilesHtml + """
</section>

<section class="panel">
<h2><span class="step">3</span>ID確認後、manifest.json のあるパスをコピー</h2>
<p>下に検出された拡張候補を出しています。MvSticky管理画面へ戻り、<b>解凍済み拡張をInstall</b> で、このパスを選択してください。</p>
""" + extensionsHtml + """
</section>

<section class="panel">
<h2>Installする時の選択場所</h2>
<p>選ぶのは IDフォルダではなく、さらに下の<b>バージョン番号フォルダ</b>です。</p>
<div class="code">...\Extensions\&lt;拡張ID&gt;\&lt;バージョン番号&gt;\manifest.json</div>
<p>例: <span class="code">...\Extensions\abcdefghijk...\1.2.3_0\</span> を選びます。</p>
</section>

<div id="toast" class="toast"></div>
<script>
function send(action, text) { chrome.webview.postMessage({ action: action, text: text || '' }); }
function showToast(text) {
  const toast = document.getElementById('toast');
  toast.textContent = text;
  toast.classList.add('show');
  setTimeout(() => toast.classList.remove('show'), 2200);
}
</script>
</body>
</html>
""";
        return UiText.UseJapanese ? html : UiText.Translate(html);
    }

    private string BuildProfilesHtml()
    {
        if (_profiles.Count == 0)
        {
            return "<p class=\"warn\">Chrome/EdgeのUser Dataフォルダ候補が見つかりませんでした。</p>";
        }

        var sb = new StringBuilder();
        foreach (var profile in _profiles)
        {
            var existsText = profile.Exists ? UiText.T("存在あり", "Exists") : UiText.T("未作成", "Not created");
            var existsClass = profile.Exists ? "exists" : "missing";
            sb.Append("<div class=\"row\">");
            sb.Append("<div class=\"grid\">");
            sb.Append("<div>").Append(Html(UiText.T("ブラウザ", "Browser"))).Append("</div><div>").Append(Html(profile.Browser)).Append(" <span class=\"badge\">").Append(Html(profile.ProfileName)).Append("</span> <span class=\"").Append(existsClass).Append("\">").Append(existsText).Append("</span></div>");
            sb.Append("<div>Profile</div><div class=\"code\">").Append(Html(profile.ProfilePath)).Append("</div>");
            sb.Append("<div>Extensions</div><div class=\"code\">").Append(Html(profile.ExtensionsPath)).Append("</div>");
            sb.Append("</div>");
            sb.Append(Button("コピー", "copy", profile.ExtensionsPath));
            sb.Append(Button("フォルダを開く", "openFolder", profile.ExtensionsPath));
            sb.Append("</div>");
        }
        return sb.ToString();
    }

    private string BuildExtensionsHtml()
    {
        if (_extensions.Count == 0)
        {
            return "<p class=\"warn\">manifest.jsonを含む拡張フォルダはまだ検出されていません。対象拡張をChrome/Edgeへ通常Installしてから、この画面を開き直してください。</p>";
        }

        var sb = new StringBuilder();
        foreach (var extension in _extensions.OrderBy(x => x.Browser).ThenBy(x => x.ProfileName).ThenBy(x => x.Name))
        {
            sb.Append("<div class=\"row\">");
            sb.Append("<div class=\"grid\">");
            sb.Append("<div>").Append(Html(UiText.T("名前", "Name"))).Append("</div><div><b>").Append(Html(extension.Name)).Append("</b> <span class=\"badge\">").Append(Html(extension.Version)).Append("</span></div>");
            sb.Append("<div>").Append(Html(UiText.T("取得元", "Source"))).Append("</div><div>").Append(Html(extension.Browser)).Append(" / ").Append(Html(extension.ProfileName)).Append("</div>");
            sb.Append("<div>ID</div><div class=\"code\">").Append(Html(extension.ExtensionId)).Append("</div>");
            sb.Append("<div>").Append(Html(UiText.T("Install選択パス", "Install path"))).Append("</div><div class=\"code\">").Append(Html(extension.ExtensionPath)).Append("</div>");
            sb.Append("</div>");
            sb.Append(Button("Install選択パスをコピー", "copy", extension.ExtensionPath));
            sb.Append(Button("IDをコピー", "copy", extension.ExtensionId));
            sb.Append(Button("フォルダを開く", "openFolder", extension.ExtensionPath));
            sb.Append("</div>");
        }
        return sb.ToString();
    }

    private static string Button(string text, string action, string value)
    {
        return "<button onclick=\"send('" + HtmlAttribute(action) + "','" + JsString(value) + "')\">" + Html(UiText.Translate(text)) + "</button>";
    }

    private static string Html(string text) => WebUtility.HtmlEncode(text ?? string.Empty);
    private static string HtmlAttribute(string text) => WebUtility.HtmlEncode(text ?? string.Empty);
    private static string JsString(string text)
    {
        return (text ?? string.Empty)
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("'", "\\'", StringComparison.Ordinal)
            .Replace("\r", "", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
    }

    private static List<ProfileCandidate> FindProfiles()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var list = new List<ProfileCandidate>();
        AddBrowserProfiles(list, "Chrome", Path.Combine(local, "Google", "Chrome", "User Data"));
        AddBrowserProfiles(list, "Edge", Path.Combine(local, "Microsoft", "Edge", "User Data"));
        return list
            .GroupBy(x => x.ProfilePath, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(x => x.Browser)
            .ThenBy(x => ProfileSortKey(x.ProfileName))
            .ToList();
    }

    private static void AddBrowserProfiles(List<ProfileCandidate> list, string browser, string userDataRoot)
    {
        var names = new List<string> { "Default", "Profile 1", "Profile 2" };
        if (Directory.Exists(userDataRoot))
        {
            names.AddRange(Directory.EnumerateDirectories(userDataRoot, "Profile *", SearchOption.TopDirectoryOnly).Select(Path.GetFileName).Where(x => !string.IsNullOrWhiteSpace(x))!);
        }

        foreach (var name in names.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var profilePath = Path.Combine(userDataRoot, name);
            var extensionsPath = Path.Combine(profilePath, "Extensions");
            list.Add(new ProfileCandidate(browser, name, profilePath, extensionsPath, Directory.Exists(profilePath)));
        }
    }

    private static int ProfileSortKey(string profileName)
    {
        if (string.Equals(profileName, "Default", StringComparison.OrdinalIgnoreCase)) return 0;
        if (profileName.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase) && int.TryParse(profileName.Substring(8), out var number)) return number;
        return 9999;
    }

    private static List<ExtensionCandidate> FindExtensionCandidates(IEnumerable<ProfileCandidate> profiles)
    {
        var list = new List<ExtensionCandidate>();
        foreach (var profile in profiles.Where(x => Directory.Exists(x.ExtensionsPath)))
        {
            IEnumerable<string> manifests;
            try
            {
                manifests = Directory.EnumerateFiles(profile.ExtensionsPath, "manifest.json", SearchOption.AllDirectories).ToList();
            }
            catch
            {
                continue;
            }

            foreach (var manifestPath in manifests)
            {
                var extensionPath = Path.GetDirectoryName(manifestPath) ?? string.Empty;
                var version = Path.GetFileName(extensionPath);
                var idDir = Directory.GetParent(extensionPath);
                var extensionId = idDir?.Name ?? string.Empty;
                if (string.IsNullOrWhiteSpace(extensionPath) || string.IsNullOrWhiteSpace(extensionId)) continue;

                var (name, manifestVersion) = ReadManifestNameAndVersion(manifestPath, extensionPath);
                list.Add(new ExtensionCandidate(
                    profile.Browser,
                    profile.ProfileName,
                    extensionId,
                    string.IsNullOrWhiteSpace(name) ? extensionId : name,
                    string.IsNullOrWhiteSpace(manifestVersion) ? version : manifestVersion,
                    extensionPath));
            }
        }

        return list
            .GroupBy(x => x.ExtensionPath, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
    }

    private static (string Name, string Version) ReadManifestNameAndVersion(string manifestPath, string extensionPath)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
            var root = document.RootElement;
            var name = root.TryGetProperty("name", out var nameElement) ? nameElement.GetString() ?? string.Empty : string.Empty;
            var version = root.TryGetProperty("version", out var versionElement) ? versionElement.GetString() ?? string.Empty : string.Empty;
            var defaultLocale = root.TryGetProperty("default_locale", out var localeElement) ? localeElement.GetString() ?? string.Empty : string.Empty;
            name = ResolveLocalizedMessage(extensionPath, name, defaultLocale);
            return (name, version);
        }
        catch
        {
            return (string.Empty, string.Empty);
        }
    }

    private static string ResolveLocalizedMessage(string extensionPath, string value, string defaultLocale)
    {
        const string prefix = "__MSG_";
        const string suffix = "__";
        if (!value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        var key = value.Substring(prefix.Length, value.Length - prefix.Length - suffix.Length);
        var locales = new[] { "ja", "ja_JP", defaultLocale, "en", "en_US" }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var locale in locales)
        {
            var path = Path.Combine(extensionPath, "_locales", locale, "messages.json");
            if (!File.Exists(path)) continue;
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(path));
                if (document.RootElement.TryGetProperty(key, out var entry) &&
                    entry.TryGetProperty("message", out var message))
                {
                    return message.GetString() ?? value;
                }
            }
            catch
            {
            }
        }

        return value;
    }

    private sealed record ProfileCandidate(string Browser, string ProfileName, string ProfilePath, string ExtensionsPath, bool Exists);
    private sealed record ExtensionCandidate(string Browser, string ProfileName, string ExtensionId, string Name, string Version, string ExtensionPath);
}
