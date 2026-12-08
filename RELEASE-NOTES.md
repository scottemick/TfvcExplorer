# TFVC Explorer 1.0.1

Fixes macOS packaging after the 1.0.0 app was reported as damaged when opened from a download. Native code is signed first, then the complete app bundle is sealed with an ad-hoc integrity signature. CI verifies signatures again after extracting the ZIP and executes the extracted apphost on native Apple silicon and Intel runners.

- Browse history, changesets and folders; compare text files with cancellable async requests.
- Light Trail icon and animated three-second splash. Escape skips the splash.
- Right-click context menus, resizable grid columns and full-value hover tips.
- Visible app version and pending-file baseline changesets (`C1234`, or `New` for adds).
- Optional guarded Windows workspace adapter for exclusive checkout, explicit Add, scoped Get Latest, reviewed check-in and changeset-comment editing.

## Downloads

Self-contained packages are available for Windows, macOS and Linux, each in x64 and ARM64 variants. **Apple silicon Mac users should choose `osx-arm64.zip`; Intel Mac users should choose `osx-x64.zip`.** Extract the whole archive and follow its DISTRIBUTION.md. No separate .NET runtime install is required. SHA256SUMS.txt lists archive hashes.

**Binaries have no publisher certificate; macOS builds are not notarized.** Mac ad-hoc signatures verify integrity without establishing publisher identity or satisfying Apple's notarization requirements. Operating-system security checks may still warn or block them. After verifying the archive's origin and checksum, follow [Apple's normal approval instructions](https://support.apple.com/102445): attempt to open the app, then use System Settings → Privacy & Security → Open Anyway if offered. Do not disable Gatekeeper to work around a damaged-app error. Publisher signing is planned for a later release. Checksums are not publisher signatures.

The portable history/diff client does not require Visual Studio. Workspace writes and comment editing require a trusted, separately installed Windows adapter and TFVC SDK; those components are not included. CI verifies package integrity and native Mac apphost execution, plus core and headless UI checks on all three OS families. It does not replace interactive testing of browser-downloaded, quarantined apps on every macOS version. Older on-premises TFS and other authentication providers remain unverified.

MIT licensed. See the [README](https://github.com/scottemick/TfvcExplorer#readme) for configuration, capability limits and the reason for this project.
