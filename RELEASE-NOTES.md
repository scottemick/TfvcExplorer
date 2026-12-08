# TFVC Explorer 1.0.0

A standalone Avalonia client for Azure DevOps TFVC, created after repeated authentication and folder-browsing failures in Visual Studio. Working with PAT authentication helped keep source control dependable; this app puts that connection behind a responsive desktop UI.

- Browse history, changesets and folders; compare text files with cancellable async requests.
- Light Trail icon and animated three-second splash. Escape skips the splash.
- Right-click context menus, resizable grid columns and full-value hover tips.
- Visible app version and pending-file baseline changesets (`C1234`, or `New` for adds).
- Optional guarded Windows workspace adapter for exclusive checkout, explicit Add, scoped Get Latest, reviewed check-in and changeset-comment editing.

## Downloads

Self-contained packages are available for Windows, macOS and Linux, each in x64 and ARM64 variants. Extract the whole archive and follow its DISTRIBUTION.md. No separate .NET runtime install is required. SHA256SUMS.txt lists archive hashes.

**Initial binaries have no publisher certificate; macOS builds are not notarized.** Operating-system security checks may warn or block them. Publisher signing is planned for a later release. Checksums are not publisher signatures.

The portable history/diff client does not require Visual Studio. Workspace writes and comment editing require a trusted, separately installed Windows adapter and TFVC SDK; those components are not included. CI runs core and headless UI checks on all three OS families, but this is not a claim that every OS/CPU combination has been interactively tested. Older on-premises TFS and other authentication providers remain unverified.

MIT licensed. See the [README](https://github.com/scottemick/TfvcExplorer#readme) for configuration, capability limits and the reason for this project.
