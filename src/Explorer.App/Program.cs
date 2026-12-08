using Avalonia;
namespace Explorer.App;
internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Contains("--version")) { Console.WriteLine(ProductInfo.Version); return; }
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
