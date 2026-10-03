using System.Diagnostics;
using System.Text;
using System.Windows.Forms;

namespace MvSticky.SamplePackManager;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

internal sealed class MainForm : Form
{
    private readonly TextBox _sourcePath = new() { Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
    private readonly TextBox _editor = new() { Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false, AcceptsTab = true, Font = new System.Drawing.Font("Consolas", 10f), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
    private readonly TextBox _log = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, ReadOnly = true, Font = new System.Drawing.Font("Consolas", 9f), Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
    private readonly string _repoRoot;

    public MainForm()
    {
        Text = "MvSticky SamplePack Manager v0.7.68";
        Width = 1280;
        Height = 780;
        MinimumSize = new System.Drawing.Size(860, 560);
        StartPosition = FormStartPosition.CenterScreen;
        _repoRoot = FindRepoRoot();
        BuildLayout();
        _sourcePath.Text = Path.Combine(_repoRoot, "_SampleSource", "sample-source.json");
        LoadSource();
    }

    private void BuildLayout()
    {
        var top = new Panel { Dock = DockStyle.Top, Height = 86, Padding = new Padding(10) };
        var label = new Label { Text = "sample-source.json", AutoSize = true, Left = 10, Top = 10 };
        _sourcePath.Left = 10;
        _sourcePath.Top = 34;
        _sourcePath.Width = 720;
        var browse = Button("参照", 742, 32, (_, _) => BrowseSource());
        var load = Button("読込", 822, 32, (_, _) => LoadSource());
        var save = Button("保存", 902, 32, (_, _) => SaveSource());
        var build = Button("JSON生成", 982, 32, async (_, _) => await RunScriptAsync(false));
        build.Width = 90;
        var upload = Button("Releaseへアップロード", 1078, 32, async (_, _) => await RunScriptAsync(true));
        upload.Width = 150;
        top.Controls.AddRange(new Control[] { label, _sourcePath, browse, load, save, build, upload });

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 138, Padding = new Padding(10) };
        var hint = new Label { Text = "JSON生成はSamplePack.ps1、ReleaseアップロードはUploadSampleRelease.ps1を使用します。PWAデプロイはbuild.ps1で別実行します。アップロードにはGitHub CLI (gh) が必要です。", AutoSize = false, Left = 10, Top = 8, Width = 1200, Height = 32 };
        _log.Left = 10;
        _log.Top = 46;
        _log.Width = 1060;
        _log.Height = 80;
        bottom.Controls.AddRange(new Control[] { hint, _log });

        _editor.Dock = DockStyle.Fill;
        Controls.Add(_editor);
        Controls.Add(bottom);
        Controls.Add(top);
    }

    private static Button Button(string text, int left, int top, EventHandler handler)
    {
        var button = new Button { Text = text, Left = left, Top = top, Width = 70, Height = 30 };
        button.Click += handler;
        return button;
    }

    private void BrowseSource()
    {
        using var dialog = new OpenFileDialog { Title = "sample-source.jsonを選択", Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*", FileName = _sourcePath.Text };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _sourcePath.Text = dialog.FileName;
            LoadSource();
        }
    }

    private void LoadSource()
    {
        try
        {
            _editor.Text = File.ReadAllText(_sourcePath.Text, Encoding.UTF8);
            Log("loaded: " + _sourcePath.Text);
        }
        catch (Exception ex) { Log(ex.Message); }
    }

    private void SaveSource()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_sourcePath.Text)!);
            File.WriteAllText(_sourcePath.Text, _editor.Text, new UTF8Encoding(false));
            Log("saved: " + _sourcePath.Text);
        }
        catch (Exception ex) { Log(ex.Message); }
    }

    private async Task RunScriptAsync(bool uploadReleaseAssets)
    {
        SaveSource();
        var scriptName = uploadReleaseAssets ? "UploadSampleRelease.ps1" : "SamplePack.ps1";
        var script = Path.Combine(_repoRoot, scriptName);
        if (!File.Exists(script)) { Log(scriptName + " not found: " + script); return; }
        var exe = FindShell();
        var args = $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" -Source \"{_sourcePath.Text}\"" + (uploadReleaseAssets ? "" : " -Clean");
        var psi = new ProcessStartInfo(exe, args)
        {
            WorkingDirectory = _repoRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        Log("run: " + exe + " " + args);
        using var process = Process.Start(psi)!;
        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (!string.IsNullOrWhiteSpace(output)) Log(output.TrimEnd());
        if (!string.IsNullOrWhiteSpace(error)) Log(error.TrimEnd());
        Log("exit code: " + process.ExitCode);
    }

    private static string FindShell()
    {
        var candidates = new[] { "pwsh.exe", "powershell.exe", "pwsh", "powershell" };
        foreach (var name in candidates)
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo(name, "-NoProfile -Command $PSVersionTable.PSVersion.ToString()") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
                p?.WaitForExit(1200);
                if (p?.ExitCode == 0) return name;
            }
            catch { }
        }
        return "powershell.exe";
    }

    private string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "SamplePack.ps1")) || File.Exists(Path.Combine(dir.FullName, "MvSticky.csproj"))) return dir.FullName;
            dir = dir.Parent;
        }
        return Directory.GetCurrentDirectory();
    }

    private void Log(string message)
    {
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
    }
}
