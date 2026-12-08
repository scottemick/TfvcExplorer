using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using System.Diagnostics;
namespace Explorer.App;
public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            if (desktop.Args?.Contains("--no-splash") == true) desktop.MainWindow = new MainWindow();
            else
            {
                var splash = new SplashWindow(); desktop.MainWindow = splash;
                splash.Opened += async (_, _) =>
                {
                    var clock = Stopwatch.StartNew();
                    await Task.Delay(30);
                    var main = new MainWindow();
                    await Task.WhenAny(Task.Delay(Math.Max(0, 3000 - (int)clock.ElapsedMilliseconds)), splash.SkipRequested);
                    if (!splash.IsVisible) { main.Close(); return; }
                    desktop.MainWindow = main; main.Show(); splash.Close();
                };
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
