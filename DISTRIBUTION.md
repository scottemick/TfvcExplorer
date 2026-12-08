# Running the download

These portable packages include the .NET runtime. Extract the complete archive before launching; keep its files together. Choose the CPU architecture for your computer.

| Platform | Package | Launch |
| --- | --- | --- |
| Windows Intel/AMD | win-x64.zip | Open TfvcExplorer.exe |
| Windows ARM | win-arm64.zip | Open TfvcExplorer.exe |
| macOS Apple silicon | osx-arm64.zip | Open TFVC Explorer.app |
| macOS Intel | osx-x64.zip | Open TFVC Explorer.app |
| Linux Intel/AMD | linux-x64.tar.gz | Run ./TfvcExplorer |
| Linux ARM64 | linux-arm64.tar.gz | Run ./TfvcExplorer |

Version 1.0 packages have no publisher certificate. macOS packages are not notarized. Windows SmartScreen or Apple Gatekeeper may warn or block execution. Signing is planned for a later release. Follow your organization's software policies and your platform's normal verification process. See [Microsoft SmartScreen](https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation) and [Apple's guidance](https://support.apple.com/102445).

The release includes SHA256SUMS.txt. On Windows use `Get-FileHash <archive> -Algorithm SHA256`; on macOS use `shasum -a 256 <archive>`; on Linux use `sha256sum <archive>`. Compare the complete hash with the matching release entry. A checksum detects differing bytes; it does not establish publisher identity.

See [Avalonia's supported platforms](https://docs.avaloniaui.net/docs/supported-platforms) for OS requirements and native Linux dependencies. The runtime is bundled; system graphics/windowing libraries are not. Packages are built on Windows, Linux and macOS CI hosts, with automated core and headless UI checks. Full interactive testing on every OS/CPU combination has not been completed.

Connect in the app using your own HTTPS Azure DevOps collection, TFVC path, expected account email and PAT. Do not put your PAT in command-line arguments. The portable history/diff client works on all three platforms. Workspace checkout/Add/Get/check-in and changeset-comment editing require the separately installed Windows adapter described in the repository README; that module and the TFVC SDK are not bundled.

Keep the included application, runtime and dependency licenses when redistributing. BUILD-INFO.json identifies the app version, runtime target and source commit. No personal connection profile or credentials are included.
