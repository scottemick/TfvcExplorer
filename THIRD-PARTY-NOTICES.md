# Third-party components

TFVC Explorer source is MIT licensed. Its dependencies retain their own copyrights and licenses. NuGet package references and exact content hashes are recorded in the checked-in `packages.lock.json` files.

| Component | License / source |
| --- | --- |
| Avalonia desktop, themes, controls and platform backends | MIT; https://github.com/AvaloniaUI/Avalonia |
| Avalonia DataGrid | MIT; https://github.com/AvaloniaUI/Avalonia.Controls.DataGrid |
| SkiaSharp and native Skia assets | MIT plus bundled upstream notices; https://github.com/mono/SkiaSharp |
| HarfBuzzSharp and native text-shaping assets | MIT plus bundled upstream notices; https://github.com/mono/SkiaSharp |
| .NET runtime and runtime libraries | MIT and component notices; https://github.com/dotnet/runtime |
| MicroCom.Runtime | MIT; https://github.com/kekekeks/MicroCom |
| Tmds.DBus.Protocol | MIT; https://github.com/tmds/Tmds.DBus |

Self-contained distributions retain the runtime's `LICENSE.txt` and `ThirdPartyNotices.txt`. `scripts/PackageRelease.ps1` copies the restored NuGet packages' license and native upstream notice files into `THIRD-PARTY-LICENSES`, using the exact versions in the application lock file. For MIT packages declaring the license expression without a bundled license file, it includes the MIT text with the package's declared copyright. The archive also contains the app's license and these notes. Retain these files when redistributing.

The Microsoft TFVC SDK and the optional locally installed guarded workspace module are not included in this source release. Their installation, use and redistribution are subject to their own terms. They are not required to compile the portable app.
