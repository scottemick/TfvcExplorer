using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using System.Diagnostics;

namespace Explorer.App;

internal sealed class SplashWindow : Window
{
    private readonly TaskCompletionSource skip = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Task SkipRequested => skip.Task;
    public SplashWindow()
    {
        Title = "TFVC Explorer"; Width = 680; Height = 430; CanResize = false;
        WindowDecorations = WindowDecorations.None; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = false; Background = Brushes.Transparent; TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Icon = Branding.WindowIcon();
        var canvas = new Canvas();
        var art = new LightTrailBackdrop { Width = 680, Height = 430 }; canvas.Children.Add(art);
        var logo = new Image { Source = Branding.Bitmap(), Width = 120, Height = 120 };
        Canvas.SetLeft(logo, 280); Canvas.SetTop(logo, 77); canvas.Children.Add(logo);
        AddText(canvas, "TFVC Explorer", 233, 34, "#EDFDFE", FontWeight.SemiBold);
        AddText(canvas, "EVERY CHANGE. IN VIEW.", 281, 14, "#64D8E9", FontWeight.Medium);
        AddText(canvas, "History  ·  Diffs  ·  Check-in", 331, 13, "#83AABA", FontWeight.Normal);
        AddText(canvas, "Version " + ProductInfo.Version, 354, 11, "#83AABA", FontWeight.Normal);
        AddText(canvas, "ESC TO SKIP", 399, 11, "#83AABA", FontWeight.Normal);
        Content = new Border
        {
            CornerRadius = new CornerRadius(24), ClipToBounds = true,
            BorderBrush = Brush.Parse("#164358"), BorderThickness = new Thickness(1),
            Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative), GradientStops = [new GradientStop(Color.Parse("#030A12"), 0), new GradientStop(Color.Parse("#0A2634"), 1)] },
            Child = canvas
        };
        Closed += (_, _) => art.Stop();
        AddHandler(KeyDownEvent, (_, args) =>
        {
            if (args.Key == Key.Escape) { args.Handled = true; skip.TrySetResult(); }
        }, RoutingStrategies.Tunnel);
    }
    private static void AddText(Canvas canvas, string value, double top, double size, string color, FontWeight weight)
    {
        var text = new TextBlock { Text = value, Width = 680, TextAlignment = TextAlignment.Center, FontSize = size, Foreground = Brush.Parse(color), FontWeight = weight };
        Canvas.SetTop(text, top); canvas.Children.Add(text);
    }
}

// SE 12-07-26 Draw and animate the light trails in code at 30 fps. Startup work
// stays separate; the motion has no fake completion percentage or network calls.
internal sealed class LightTrailBackdrop : Control
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private static readonly Point[] Cyan = [new(62, 204), new(132, 204), new(132, 81), new(254, 81)];
    private static readonly Point[] Orange = [new(618, 228), new(555, 228), new(555, 150), new(440, 150)];
    public LightTrailBackdrop() { timer.Tick += (_, _) => InvalidateVisual(); AttachedToVisualTree += (_, _) => timer.Start(); DetachedFromVisualTree += (_, _) => timer.Stop(); }
    public void Stop() => timer.Stop();
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var grid = new Pen(Brush.Parse("#124052"), 1);
        for (var x = -100; x <= 780; x += 65) context.DrawLine(grid, new Point(340 + (x - 340) * .23, 305), new Point(x, 430));
        foreach (var y in new[] { 314, 332, 358, 393, 428 }) context.DrawLine(grid, new Point(0, y), new Point(680, y));
        DrawTrail(context, Cyan, Color.Parse("#2BE6FA"), clock.Elapsed.TotalSeconds * .55);
        DrawTrail(context, Orange, Color.Parse("#FF9C52"), clock.Elapsed.TotalSeconds * .55 + .38);
        var track = new Pen(Brush.Parse("#214A5C"), 2);
        context.DrawLine(track, new Point(244, 378), new Point(436, 378));
        var progress = (Math.Sin(clock.Elapsed.TotalSeconds * 2) + 1) * .5;
        context.DrawLine(new Pen(Brush.Parse("#5DEFF6"), 2), new Point(244 + progress * 136, 378), new Point(300 + progress * 136, 378));
    }
    private static void DrawTrail(DrawingContext context, Point[] points, Color color, double phase)
    {
        for (var i = 1; i < points.Length; i++)
        {
            context.DrawLine(new Pen(new SolidColorBrush(color, .05), 15), points[i - 1], points[i]);
            context.DrawLine(new Pen(new SolidColorBrush(color, .16), 7), points[i - 1], points[i]);
            context.DrawLine(new Pen(new SolidColorBrush(color, .7), 1.5), points[i - 1], points[i]);
        }
        var lengths = points.Zip(points.Skip(1), (a, b) => Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2))).ToArray();
        var distance = (phase - Math.Floor(phase)) * lengths.Sum();
        for (var i = 0; i < lengths.Length; i++)
        {
            if (distance <= lengths[i])
            {
                var p = points[i] + (points[i + 1] - points[i]) * (distance / lengths[i]);
                context.DrawEllipse(new SolidColorBrush(color, .08), null, p, 13, 13);
                context.DrawEllipse(new SolidColorBrush(color, .25), null, p, 6, 6);
                context.DrawEllipse(Brushes.White, null, p, 2.5, 2.5); break;
            }
            distance -= lengths[i];
        }
    }
}
