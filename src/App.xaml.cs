using System.IO;
using System.Windows;
using Windows11Defender.Core;

namespace Windows11Defender;

public partial class App : System.Windows.Application
{
    Mutex? _single;
    EventWaitHandle? _show;

    protected override void OnStartup(StartupEventArgs e)
    {
        _single = new Mutex(true, "Windows11Defender", out var first);
        _show = new EventWaitHandle(false, EventResetMode.AutoReset, "Windows11Defender.Show");
        if (!first)
        {
            // die schon laufende App nach vorne holen
            _show.Set();
            Environment.Exit(0);
        }
        ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => Dispatcher.BeginInvoke(ShowWindow), null, -1, false);
        DispatcherUnhandledException += (_, args) =>
        {
            Directory.CreateDirectory(Quarantine.Root);
            File.AppendAllText(Path.Combine(Quarantine.Root, "crash.log"), $"{DateTime.Now:g} {args.Exception}\n");
            MessageBox.Show(args.Exception.Message, "Fehler");
            args.Handled = true;
        };
        // Seiten fertig gestalten, nachdem das Fenster geladen ist
        EventManager.RegisterClassHandler(typeof(MainWindow), FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, _) =>
        {
            if (sender is not Windows11Defender.MainWindow window) return;
            window.Dispatcher.BeginInvoke(new Action(window.BuildPages));
            window.Dispatcher.BeginInvoke(new Action(window.Explain));
            window.Dispatcher.BeginInvoke(new Action(window.BuildUpdate));
            window.Dispatcher.BeginInvoke(new Action(window.BuildComfort));
            window.Dispatcher.BeginInvoke(new Action(window.BuildLook));
            window.Dispatcher.BeginInvoke(new Action(window.BuildEffects));
        }));
        base.OnStartup(e);
    }

    // vor einem Update freigeben, damit der Installer die App nicht als laufend meldet
    internal void ReleaseSingleInstance()
    {
        _single?.Dispose();
        _single = null;
    }

    void ShowWindow()
    {
        if (MainWindow is not { } window) return;
        window.Show();
        window.WindowState = WindowState.Normal;
        window.Activate();
        var top = window.Topmost;
        window.Topmost = true;
        window.Topmost = top;
    }
}
