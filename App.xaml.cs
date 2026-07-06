using System;
using System.Linq;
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

    protected override void OnStartup(WpfStartupEventArgs e)
    {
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
    }

    protected override void OnExit(WpfExitEventArgs e)
    {
        _controller?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
