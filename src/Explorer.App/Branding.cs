using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Explorer.App;

internal static class Branding
{
    private static readonly Uri IconUri = new("avares://TfvcExplorer/Assets/AppIcon.png");
    public static WindowIcon WindowIcon() => new(AssetLoader.Open(IconUri));
    public static Bitmap Bitmap() => new(AssetLoader.Open(IconUri));
}
