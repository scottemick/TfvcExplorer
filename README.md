# TFVC Explorer

A small, independent desktop client for Azure DevOps TFVC, built with Avalonia, .NET 10 LTS and C# 14. MIT licensed. It opens without Visual Studio or the TFVC SDK.

## Why I built this

I created TFVC Explorer after repeated trouble with the standard TFS/TFVC integration in Visual Studio, especially when connecting to Azure DevOps. Authentication could drop, folder browsing could hang, and source control would interrupt the work I was trying to do.

Working with personal access token (PAT) authentication gave me a dependable way to connect and keep working. That became the foundation for this standalone client: quick history and diffs, cancellable requests, and clear reviews before submitting changes. My goal is to keep using Visual Studio as an editor while making day-to-day TFVC work more reliable.

## Related Visual Studio PAT work

I also have separate PAT integration code for Visual Studio. My longer-term goal is to make that source public and provide an extension people can install in Visual Studio. This is a separate companion project and is not included in this repository or these downloads. A link will be added here when it is publicly available.

## Version and downloads

The app displays its version in the title bar, header and splash screen. `TfvcExplorer --version` also prints it. Download precompiled builds from [GitHub Releases](https://github.com/scottemick/TfvcExplorer/releases). Each release names its version, operating system and CPU architecture and includes SHA-256 checksums.

Publisher code signing and Apple notarization are not configured for the initial downloads. Starting with 1.0.1, macOS packages have complete ad-hoc bundle signatures and are verified again after archive extraction on their native CPU runners. These integrity signatures provide no verified publisher identity and do not satisfy Apple's notarization requirements. Operating-system security checks may still warn about or block these downloads. See [download instructions](DISTRIBUTION.md) for signing status and Apple's normal first-launch approval. Checksums verify downloaded bytes; they are not a publisher signature.

## Build and run

Install the .NET 10 SDK or a newer stable SDK. From this directory:

```sh
dotnet restore TfvcExplorer.sln --locked-mode
dotnet build TfvcExplorer.sln -c Release --no-restore
dotnet run --project src/Explorer.App -c Release --no-build
```

Open `TfvcExplorer.sln` in a Visual Studio version that supports .NET 10. C# and Avalonia XAML are editable there. Avalonia's optional IDE extension adds XAML tooling and preview; no extension is required to build. See [Avalonia IDE setup](https://docs.avaloniaui.net/docs/get-started/set-up-your-ide).

The portable projects target `net10.0`, not a Windows-only framework. Avalonia supports Windows, macOS and Linux; see its [supported platforms](https://docs.avaloniaui.net/docs/supported-platforms) for OS versions and native Linux dependencies. Interactive workspace testing was performed on Windows 11 ARM64. Mac CI additionally verifies the extracted bundles and executes their apphosts on native Apple silicon and Intel runners. These checks do not replace interactive testing of a browser-downloaded app on every macOS version.

## History and diffs

Choose **Connect**, enter your HTTPS Azure DevOps collection URL, TFVC project path and expected account email, then enter a PAT. Code read permission is sufficient for the portable history features. The session PAT is kept in memory and never saved. There is no token command-line option.

Enter a literal path such as `$/Project/Folder/File.cs`, then choose **History**. Select a changeset to load its complete changed-file list; double-click a file to compare its contents as of that changeset against the preceding server revision. Adds and deletes compare against an empty side; renames use the original path supplied by the server. **Load older** pages through history. **Details** shows the full changeset metadata and comment. **Folders** loads only one level at a time.

Text diffs show line numbers, additions/removals, encodings, byte counts, line endings and final-newline differences. The decoder respects recorded UTF and legacy code-page metadata. Binary files are refused. File downloads are limited to 4 MB per side and comparisons to 60,000 combined lines. Complex changes use a clearly labelled complete-replacement view when the alignment budget is reached.

Requests and diff calculation are cancellable. Network and legacy SDK operations run without blocking the UI dispatcher. Operations have a three-minute application deadline, with a 45-second HTTP response-header deadline. Cancel stops waiting and terminates legacy worker processes; interrupted writes require review of the actual server/workspace state.

## Optional Windows workspace adapter

History and file comparison do not require a workspace. Pending changes and workspace writes require a separately installed, trusted `TfvcPat` module exposing these public commands:

- `Get-TfvcStatus`, `Get-TfvcPendingChange`, `Update-TfvcWorkspace`
- `Invoke-TfvcCheckout`, `Add-TfvcItem`
- `New-TfvcCheckinPlan`, `Submit-TfvcChange`

The module and proprietary TFVC SDK are not bundled or redistributed. This adapter runs in isolated x86 Windows PowerShell on the workspace-owning Windows computer. The module must already be configured with its own account, mapping, policies, approved release-scope gate and receipt handling. Explorer does not configure workspaces, change Visual Studio settings or create approval records.

Use `examples/profile.example.json` as a metadata-only template. Place a real profile in `local-profile.json` beside the executable, or launch with `--profile /path/to/profile.json`. Keep real profiles private. The `PatFile` field references an existing PowerShell DPAPI-protected credential; the app never copies or replaces that file. DPAPI works only in its owning Windows logon.

Choose **Pending / Check in** in the top toolbar or the **Pending & check-in** tab for pending-file diffs, explicit exclusive checkout, previewed file adds, guarded Get Latest, saved check-in plans, policy preview and reviewed submission. The page explains whether a connection or Windows adapter is required to enable its controls.

The pending grid includes the baseline server changeset, such as `C2190`; `New` identifies a pending add. This file revision is separate from the app's version. Drag the divider between column headings to resize any grid column, or hover over a cell to see its complete value. TFVC flags such as `Edit, Encoding` are shown in full by default in the wider Change column.

Right-click a file or folder in **Folders** for history, exclusive checkout, Add, pending/check-in review and scoped Get Latest. The menu uses the row under the pointer. File checkout is enabled only for a downloaded local file. Right-click pending changes for a diff, check-in review, refresh, or unchanged-checkout undo. Undo refuses modified contents and never silently discards edits.

Get Latest is scoped to an existing mapped local folder; workspace-root Get is disabled. The adapter refuses recursive adds and delegates all workspace mutation checks to the existing module.

A saved plan pins the selected files, hashes, comment and workspace. Submission requires an existing approved release-scope review and a final review of the exact plan. Explorer checks that the plan has not changed after preview. The module still revalidates contents, locks, policies, approval and durable receipts at submission time.

If a write is cancelled or fails, Explorer leaves `unresolved-operation.json` in the current user's local application-data `TfvcExplorer` directory. Further writes and replacement plan creation stop until recovery is reviewed. Preserve the original check-in plan and the module's receipts. Recovery acknowledgement clears only Explorer's marker, never a module receipt. Do not blindly resubmit or recreate a plan after an uncertain outcome. Some installed module versions have a documented implicit-parent-folder receipt issue; use their established reconciliation procedure.

## Edit a changeset comment

The optional Windows adapter also provides **Edit comment** for a loaded changeset. It uses the installed TFVC SDK's documented metadata update API; the public REST history API does not expose this operation. The UI separates editable prose from durable receipt markers, shows the exact old and replacement comments, and requires confirmation before writing.

The SDK worker re-reads the current comment before saving, refuses stale expected text, preserves tool receipt markers, writes once without automatic retry, and reads back the result. The SDK has no atomic compare-and-swap for comments, so avoid simultaneous edits by different clients. Server permissions determine whether you may edit your own or another user's comment. See [Microsoft's changeset documentation](https://learn.microsoft.com/en-us/azure/devops/repos/tfvc/changeset-command).

Comment updates change metadata, not file revisions, checkouts or workspace contents. They still require a PAT with the appropriate write scope and server permissions. A Code Read-only PAT cannot save a comment.

## Checks and distribution

The Light Trail icon is drawn in C# and supplied as PNG, SVG and a Windows ICO with seven sizes. Regenerate it with `dotnet run --project tools/Branding -- src/Explorer.App/Assets --tron --export-g`. The app shows the same mark in its title bar and header. A three-second startup splash animates its cyan/orange light trails using native Avalonia drawing; press Escape to skip to the ready app, or use `--no-splash` to disable the splash entirely.

```sh
dotnet run --project tests/Explorer.Checks -c Release
dotnet publish src/Explorer.App -c Release -r linux-x64 --self-contained true -o artifacts/linux-x64
```

Supported publish targets in the included GitHub workflow are `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64` and `osx-arm64`. Native Windows, Linux and macOS hosts build self-contained archives, including macOS `.app` bundles. Each build runs the portable core and headless UI checks; no live credentials are required by CI. A matching version tag publishes the six packages from the successful build of that exact main-branch commit, plus SHA-256 checksums. Publisher signing, Apple notarization and installers remain future work. See [running a download](DISTRIBUTION.md).

The check runner verifies randomized diff reconstruction, newline and encoding handling, binary refusal, identity pinning, URL escaping, history/change pagination, adds/deletes/renames, cancellation and receipt-marker preservation.

`dotnet run --project tests/Explorer.UiChecks -c Release` additionally verifies real right-click row targeting, context-menu discovery, safe disabled write actions without an adapter, icon loading, actual column-divider dragging, complete hover text, base-version labels, visible app version and the splash Escape handler. These checks use Avalonia's headless platform and do not contact TFVC or open a desktop window.

Optional live reads use a private profile:

```sh
dotnet run --project tests/Explorer.Checks -c Release -- --live --profile /private/profile.json
```

Live checks are read-only. Private workspace integration checks additionally take `--workspace --bridge <WorkspaceBridge.ps1> --state <private scratch folder>` and read pending state and SDK comment metadata. No real checkout, add, Get or check-in is performed by the tests.

Package public source with `scripts/PackSource.ps1`. It uses an explicit allowlist and excludes local profiles, credentials, build output, worker requests, plans and receipts. Never upload the entire personal project directory or application-data directory. Review the resulting source archive before publishing it.

## Compatibility status

This is an independent client. Azure DevOps Services REST API 7.1 was verified live. Older on-premises TFS servers and other authentication providers have not been validated. Workspace mutations retain the external module's capabilities and limitations; the portable UI does not make those Windows-only SDK operations cross-platform.

See `LICENSE` and `THIRD-PARTY-NOTICES.md` before redistribution.
