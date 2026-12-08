# Third-party components

TFVC Explorer source is MIT licensed. Its dependencies retain their own copyrights and licenses. NuGet package references and exact content hashes are recorded in the checked-in `packages.lock.json` files.

| Component | License / source |
| --- | --- |
| Avalonia desktop, themes, controls and platform backends | MIT; https://github.com/AvaloniaUI/Avalonia |
| Avalonia DataGrid | MIT; https://github.com/AvaloniaUI/Avalonia.Controls.DataGrid |
| SkiaSharp and native Skia assets | MIT plus bundled upstream notices; https://github.com/mono/SkiaSharp |
| HarfBuzzSharp and native text-shaping assets | MIT plus bundled upstream notices; https://github.com/mono/SkiaSharp |
| .NET runtime and runtime libraries | MIT and component notices; https://github.com/dotnet/runtime |

Self-contained distributions must retain the runtime's `LICENSE.txt` and `ThirdPartyNotices.txt` and applicable native dependency notices. The publishing workflow includes the app's license and these notes. Review and retain the licenses/notices supplied by each dependency when preparing an installer or public binary release.

The Microsoft TFVC SDK and the optional locally installed guarded workspace module are not included in this source release. Their installation, use and redistribution are subject to their own terms. They are not required to compile the portable app.
