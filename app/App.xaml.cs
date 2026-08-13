using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MvSticky.Services;
using MvSticky.Windows;
using WpfApplication = System.Windows.Application;
using WpfExitEventArgs = System.Windows.ExitEventArgs;
using WpfStartupEventArgs = System.Windows.StartupEventArgs;

namespace MvSticky;

public partial class App : WpfApplication
{
    private SingleInstanceService? _singleInstance;
    private AppController? _controller;
    private readonly CancellationTokenSource _shutdownCancellation = new();
    private int _startupUpdateCheckStarted;
    private readonly ActivityLogService _activityLog = new();

    protected override void OnStartup(WpfStartupEventArgs e)
    {
        // Must run before base.OnStartup or any WebView2 control is constructed.
        WebView2EnvironmentService.ConfigureProcessUserDataFolder();
        DispatcherUnhandledException += (_, args) =>
        {
            _activityLog.Write("Fatal", "Application", "DispatcherUnhandledException", errorCode: args.Exception.GetType().Name, detail: args.Exception.ToString());
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            _activityLog.Write("Fatal", "Application", "UnhandledException", errorCode: args.ExceptionObject?.GetType().Name ?? "Unknown", detail: args.ExceptionObject?.ToString() ?? "null");
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            _activityLog.Write("Error", "Application", "UnobservedTaskException", errorCode: args.Exception.GetType().Name, detail: args.Exception.ToString());
            args.SetObserved();
        };
        _activityLog.Write("Info", "Application", "Startup");
        base.OnStartup(e);

        _singleInstance = new SingleInstanceService();
        var wantsNewNote = e.Args.Any(a => string.Equals(a, "--new-note", StringComparison.OrdinalIgnoreCase));

        if (!_singleInstance.IsPrimary)
        {
            if (wantsNewNote)
            {
                SingleInstanceService.SendCommandToPrimary("new-note");
            }
            Shutdown();
            return;
        }

        SplashWindow? splash = null;
        if (!wantsNewNote)
        {
            splash = new SplashWindow();
            splash.Show();
        }

        _controller = new AppController(suppressWelcomeNote: wantsNewNote);

        if (splash is not null)
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(1200);
                Dispatcher.Invoke(() =>
                {
                    if (splash.IsVisible)
                    {
                        splash.Close();
                    }
                });
            });
        }

        _singleInstance.CommandReceived += command =>
        {
            Dispatcher.Invoke(() =>
            {
                if (command.Equals("new-note", StringComparison.OrdinalIgnoreCase))
                {
                    _controller.CreateNoteNearCursor();
                }
            });
        };
        _singleInstance.StartServer();

        if (wantsNewNote)
        {
            _controller.CreateNoteNearCursor();
        }

        _ = CheckForUpdatesAfterStartupAsync(_shutdownCancellation.Token);
    }

    private async Task CheckForUpdatesAfterStartupAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _startupUpdateCheckStarted, 1) != 0)
        {
            return;
        }

        try
        {
            // 初期ウィンドウ生成やスプラッシュ終了と競合しないよう、短時間待ってから確認する。
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);

            var updateService = new UpdateService();
            var latest = await updateService.CheckLatestAsync(cancellationToken);
            if (latest is null || !latest.IsNewer || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            await Dispatcher.InvokeAsync(() =>
            {
                if (cancellationToken.IsCancellationRequested || Current is null)
                {
                    return;
                }

                var window = new UpdateAvailableWindow(updateService, latest, cancellationToken);
                var owner = Current.Windows
                    .OfType<System.Windows.Window>()
                    .FirstOrDefault(w => w.IsVisible && w is not SplashWindow && w is not UpdateAvailableWindow);
                if (owner is not null)
                {
                    window.Owner = owner;
                }

                window.ShowDialog();
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // アプリ終了時は静かに中断する。
        }
        catch
        {
            // 起動時更新確認の失敗は通常起動へ影響させず、通知もしない。
        }
    }

    protected override void OnExit(WpfExitEventArgs e)
    {
        _shutdownCancellation.Cancel();
        _controller?.Dispose();
        _singleInstance?.Dispose();
        _shutdownCancellation.Dispose();
        base.OnExit(e);
    }
}
