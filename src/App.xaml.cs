using System.IO;
using System.Windows;
using Windows11Defender.Core;

namespace Windows11Defender;

public partial class App : System.Windows.Application
{
    Mutex? _single;

    protected override void OnStartup(StartupEventArgs e)
    {
        _single = new Mutex(true, "Windows11Defender", out var first);
        if (!first)
        {
            MessageBox.Show("Die App läuft bereits (Symbol neben der Uhr).");
            Environment.Exit(0);
        }
        DispatcherUnhandledException += (_, args) =>
        {
            Directory.CreateDirectory(Quarantine.Root);
            File.AppendAllText(Path.Combine(Quarantine.Root, "crash.log"), $"{DateTime.Now:g} {args.Exception}\n");
            MessageBox.Show(args.Exception.Message, "Fehler");
            args.Handled = true;
        };
        base.OnStartup(e);
    }
}
