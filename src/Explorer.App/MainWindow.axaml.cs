using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Explorer.Core;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

namespace Explorer.App;

public partial class MainWindow : Window
{
    private Connection? connection;
    private TfvcClient? client;
    private WorkspaceBridge? bridge;
    private CancellationTokenSource? operation;
    private readonly List<Changeset> history = [];
    private string historyPath = "";
    private string browsePath = "";
    private int displayedChangeset;
    private string? planFile;
    private string? previewedPlan;
    private string? previewedPlanHash;
    private bool connected;

    public MainWindow()
    {
        InitializeComponent();
        Icon = Branding.WindowIcon();
        Title = "TFVC Explorer · " + ProductInfo.Version;
        VersionLabel.Text = "Version " + ProductInfo.Version;
        InitializeWorkspaceMenus();
        var args = Environment.GetCommandLineArgs();
        var option = Array.IndexOf(args, "--profile");
        var profile = option >= 0 && option + 1 < args.Length ? args[option + 1] : Path.Combine(AppContext.BaseDirectory, "local-profile.json");
        if (File.Exists(profile))
        {
            try { connection = Connection.Load(profile); PathBox.Text = connection.ServerRoot; IdentityLabel.Text = "Local profile · saved DPAPI credential"; }
            catch (Exception ex) when (ex is IOException or ArgumentException or JsonException or InvalidOperationException) { StatusLabel.Text = "Profile could not be loaded: " + ex.Message; }
        }
        SetBusy(false);
    }
    private void SetBusy(bool busy)
    {
        if (busy) workspaceContextMenu?.Close();
        foreach (var control in new Control[] { NavigationButtons, HistoryActions, FolderActions, WorkspaceActions, PlanActions, CompareButton, PathBox, CommentBox, ScopeBox, HistoryGrid, ChangesGrid, BrowserGrid, PendingGrid }) control.IsEnabled = !busy;
        CancelButton.IsEnabled = busy;
        WorkspaceActions.IsEnabled = !busy && bridge is not null;
        PlanActions.IsEnabled = !busy && bridge is not null;
        WorkspaceStatus.Text = !connected ? "Connect first to enable checkout, add and check-in."
            : bridge is null ? "This connection supports history and diffs. Workspace actions require a configured Windows adapter."
            : "Choose files to check out or add, or select pending files below to prepare a check-in.";
    }
    private async Task RunAsync(string label, Func<CancellationToken, Task> action)
    {
        if (operation is not null) return;
        using var source = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        operation = source; SetBusy(true); StatusLabel.Text = label + "…";
        var watch = Stopwatch.StartNew();
        try { await action(source.Token); StatusLabel.Text = $"{label} · completed in {watch.Elapsed.TotalSeconds:0.00}s"; }
        catch (OperationCanceledException)
        {
            StatusLabel.Text = bridge?.HasUnresolvedOperation == true ? "Stopped waiting · workspace outcome needs review; preserve the original plan and receipts." : "Operation cancelled or timed out. Read requests can be retried.";
        }
        catch (Exception ex)
        {
            StatusLabel.Text = ex.Message;
            await Dialogs.ReviewAsync(this, "Operation stopped", ex.Message + (bridge?.HasUnresolvedOperation == true ? "\n\nWorkspace outcome requires review. Open Recovery details. Keep the original plan and module receipts; do not submit using a replacement plan." : ""));
        }
        finally { operation = null; SetBusy(false); }
    }
    private void RequireConnection() { if (!connected || client is null || connection is null) throw new InvalidOperationException("Connect first."); }
    private WorkspaceBridge RequireBridge() { RequireConnection(); return bridge ?? throw new InvalidOperationException("No guarded Windows workspace adapter is configured. History and diffs work on every desktop platform."); }
    private async void Connect_Click(object? sender, RoutedEventArgs e)
    {
        if (operation is not null) return;
        SessionLogin? session = null;
        if (connection?.PatFile is null)
        {
            session = await Dialogs.LoginAsync(this); if (session is null) return;
            connection = session.Connection; PathBox.Text = connection.ServerRoot;
        }
        await RunAsync("Connect and read history", async token =>
        {
            connected = false; bridge = null; client?.Dispose();
            client = new TfvcClient(connection!, credential: session is null ? null : () => session.Header);
            var identity = await client.VerifyIdentityAsync(token); connected = true;
            IdentityLabel.Text = identity + " · " + new Uri(connection!.CollectionUrl).Host;
            bridge = OperatingSystem.IsWindows() && connection.Adapter is not null ? new WorkspaceBridge(connection, Path.Combine(AppContext.BaseDirectory, "WorkspaceBridge.ps1")) : null;
            await LoadHistoryAsync(false, token);
        });
    }
    private async Task LoadHistoryAsync(bool older, CancellationToken token)
    {
        RequireConnection();
        var path = Connection.ValidateServerPath(PathBox.Text ?? "");
        if (!older || historyPath != path) { history.Clear(); HistoryGrid.ItemsSource = null; ChangesGrid.ItemsSource = null; displayedChangeset = 0; ChangesLabel.Text = "Select a changeset to see its complete file list."; historyPath = path; }
        var page = await client!.HistoryAsync(path, history.Count, token);
        history.AddRange(page); HistoryGrid.ItemsSource = history.ToArray();
        HistoryLabel.Text = $"{path} · {history.Count} changesets"; OlderButton.IsEnabled = page.Count == 100;
        MainTabs.SelectedIndex = 0;
    }
    private async void History_Click(object? sender, RoutedEventArgs e) => await RunAsync("Read history", t => LoadHistoryAsync(false, t));
    private async void Older_Click(object? sender, RoutedEventArgs e) => await RunAsync("Read older history", t => LoadHistoryAsync(true, t));
    private async void Path_KeyDown(object? sender, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; await RunAsync("Read history", t => LoadHistoryAsync(false, t)); } }
    private async Task ShowChangesAsync(int id, CancellationToken token)
    {
        RequireConnection(); displayedChangeset = 0; ChangesGrid.ItemsSource = null;
        var changes = await client!.ChangesAsync(id, token);
        ChangesGrid.ItemsSource = changes; displayedChangeset = id; ChangesetBox.Text = id.ToString();
        ChangesLabel.Text = $"C{id} · {changes.Count} changed items";
        MainTabs.SelectedIndex = 0;
    }
    private async void History_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (operation is null && HistoryGrid.SelectedItem is Changeset row) await RunAsync("Read changeset", t => ShowChangesAsync(row.Id, t));
    }
    private async void OpenChangeset_Click(object? sender, RoutedEventArgs e) => await RunAsync("Read changeset", async t =>
    {
        if (!int.TryParse(ChangesetBox.Text, out var id) || id < 1) throw new ArgumentException("Enter a positive changeset number.");
        await ShowChangesAsync(id, t);
    });
    private async void Details_Click(object? sender, RoutedEventArgs e) => await RunAsync("Read changeset details", async token =>
    {
        RequireConnection();
        if (displayedChangeset <= 0) throw new InvalidOperationException("Load a changeset first.");
        var details = await client!.DetailsAsync(displayedChangeset, token);
        await Dialogs.ReviewAsync(this, $"Changeset {displayedChangeset} details", JsonSerializer.Serialize(details, Connection.JsonOptions));
    });
    private async void EditComment_Click(object? sender, RoutedEventArgs e) => await RunAsync("Review changeset comment", async token =>
    {
        RequireBridge();
        if (displayedChangeset <= 0) throw new InvalidOperationException("Load a changeset first.");
        var id = displayedChangeset;
        var snapshot = await WorkspaceAsync(new WorkspaceRequest("comment-read", ChangesetId: id), token);
        var original = snapshot.GetProperty("Comment").GetString() ?? "";
        var edited = await Dialogs.EditCommentAsync(this, id, original); if (edited is null) return;
        var replacement = CommentPolicy.Prepare(original, edited);
        if (replacement == original) return;
        if (!await Dialogs.ReviewAsync(this, $"Save comment for C{id}", "AUTHOR / OWNER: " + snapshot.GetProperty("Owner").GetString() + "\n\nCURRENT COMMENT\n" + original + "\n\nREPLACEMENT COMMENT\n" + replacement + "\n\nThe server controls permission. Only comment metadata is updated; file revisions are unchanged. Explorer checks for a changed server comment immediately before saving; the SDK has no atomic compare-and-swap, so avoid simultaneous comment edits.", "Save this comment", "I approve replacing this exact changeset comment and preserving its receipt markers.")) return;
        await WorkspaceAsync(new WorkspaceRequest("comment-edit", ChangesetId: id, Comment: replacement, ExpectedComment: original), token);
        var index = history.FindIndex(x => x.Id == id);
        if (index >= 0) { history[index] = history[index] with { Comment = replacement }; HistoryGrid.ItemsSource = history.ToArray(); }
    });
    private async Task ShowDiffAsync(Comparison comparison, CancellationToken token)
    {
        var result = await Task.Run(() => LineDiff.Create(comparison.Before.Text, comparison.After.Text, token), token);
        DiffTitle.Text = comparison.Title + "\n" + comparison.BeforeLabel + "  →  " + comparison.AfterLabel;
        DiffNote.Text = result.Note + $" | {comparison.Before.Bytes:N0} → {comparison.After.Bytes:N0} bytes; encoding {comparison.Before.Encoding} → {comparison.After.Encoding}";
        DiffGrid.ItemsSource = result.Lines; MainTabs.SelectedItem = DiffTab;
    }
    private async Task CompareSelectedAsync(CancellationToken token)
    {
        RequireConnection();
        if (ChangesGrid.SelectedItem is not ChangedItem change || displayedChangeset == 0) throw new InvalidOperationException("Select a file in a loaded changeset.");
        await ShowDiffAsync(await client!.CompareAsync(change, displayedChangeset, token), token);
    }
    private async void Compare_Click(object? sender, RoutedEventArgs e) => await RunAsync("Compare revisions", CompareSelectedAsync);
    private async void Change_DoubleClick(object? sender, TappedEventArgs e) => await RunAsync("Compare revisions", CompareSelectedAsync);
    private async Task BrowseAsync(CancellationToken token)
    {
        RequireConnection(); var path = Connection.ValidateServerPath(PathBox.Text ?? "");
        BrowserGrid.ItemsSource = await client!.BrowseAsync(path, token); browsePath = path; MainTabs.SelectedIndex = 1;
    }
    private async void Browse_Click(object? sender, RoutedEventArgs e) => await RunAsync("Browse folder", BrowseAsync);
    private async void Up_Click(object? sender, RoutedEventArgs e) => await RunAsync("Browse parent", async token =>
    {
        var path = Connection.ValidateServerPath(browsePath.Length == 0 ? PathBox.Text ?? "" : browsePath);
        var index = path.LastIndexOf('/'); PathBox.Text = index <= 1 ? "$/" : path[..index]; await BrowseAsync(token);
    });
    private async Task OpenItemAsync(CancellationToken token)
    {
        if (BrowserGrid.SelectedItem is not ServerItem item) throw new InvalidOperationException("Select a folder or file.");
        PathBox.Text = item.Path;
        if (item.IsFolder) await BrowseAsync(token); else await LoadHistoryAsync(false, token);
    }
    private async void OpenItem_Click(object? sender, RoutedEventArgs e) => await RunAsync("Open item", OpenItemAsync);
    private async void Item_DoubleClick(object? sender, TappedEventArgs e) => await RunAsync("Open item", OpenItemAsync);
    private string FolderScope()
    {
        RequireBridge(); var path = connection!.LocalPath(PathBox.Text ?? "");
        if (File.Exists(path)) path = Path.GetDirectoryName(path)!;
        if (!Directory.Exists(path)) throw new InvalidOperationException("The guarded module requires an existing local folder. Choose a mapped folder already present in the workspace.");
        return path;
    }
    private async Task<JsonElement> WorkspaceAsync(WorkspaceRequest request, CancellationToken token)
    {
        var result = await RequireBridge().RunAsync(request, token);
        WorkspaceOutput.Text = JsonSerializer.Serialize(result, Connection.JsonOptions); return result;
    }
    private async Task RefreshPendingAsync(CancellationToken token)
    {
        var result = await WorkspaceAsync(new WorkspaceRequest("pending", Path: FolderScope()), token);
        var rows = result.ValueKind == JsonValueKind.Array ? result.Deserialize<PendingFile[]>(Connection.JsonOptions) ?? [] : result.ValueKind == JsonValueKind.Object ? [result.Deserialize<PendingFile>(Connection.JsonOptions)!] : [];
        PendingGrid.ItemsSource = rows; MainTabs.SelectedIndex = 2;
    }
    private async void Pending_Click(object? sender, RoutedEventArgs e) => await RunAsync("Read pending changes", RefreshPendingAsync);
    private async void PendingDiff_Click(object? sender, RoutedEventArgs e) => await RunAsync("Compare pending file", async token =>
    {
        RequireConnection(); if (PendingGrid.SelectedItem is not PendingFile file) throw new InvalidOperationException("Select a pending file.");
        await ShowDiffAsync(await client!.ComparePendingAsync(file, token), token);
    });
    private async Task<string[]> ChooseFilesAsync(string title, string? startFolder = null)
    {
        RequireBridge();
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = title, AllowMultiple = true, SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(startFolder ?? connection!.WorkspaceRoot!) });
        return files.Select(x => x.TryGetLocalPath() ?? throw new ArgumentException("Only local files can be selected.")).Select(connection!.ValidateLocalPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    private string Coordination(IEnumerable<string> paths) => paths.Any(p => (connection?.Adapter?.CoordinationPaths ?? []).Any(c => p.Equals(c, StringComparison.OrdinalIgnoreCase) || p.StartsWith(c.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)))
        ? connection?.Adapter?.CoordinationMessage ?? "I coordinated this shared path with its maintainers and approve the exact operation."
        : "I reviewed the exact paths, completed required Get Latest and coordination, and approve this workspace operation.";
    private async void Checkout_Click(object? sender, RoutedEventArgs e) => await RunAsync("Exclusive checkout", async token =>
    {
        var files = await ChooseFilesAsync("Select exact tracked files for exclusive checkout"); if (files.Length == 0) return;
        await CheckoutFilesAsync(files, token);
    });
    private async Task CheckoutFilesAsync(string[] files, CancellationToken token)
    {
        RequireBridge();
        foreach (var file in files)
        {
            connection!.ValidateLocalPath(file);
            if (!File.Exists(file)) throw new InvalidOperationException("This file is not present locally. Get it into the mapped workspace before checking it out.");
        }
        if (await Dialogs.ReviewAsync(this, "Confirm exclusive checkout", "Acquire and verify exclusive locks for:\n\n" + string.Join("\n", files) + "\n\nGet Latest must be completed first. Existing shared edits are not silently upgraded.", "Acquire exclusive locks", Coordination(files)))
            await WorkspaceAsync(new WorkspaceRequest("checkout", Paths: files), token);
    }
    private async void Add_Click(object? sender, RoutedEventArgs e) => await RunAsync("Preview explicit adds", async token =>
    {
        var files = await ChooseFilesAsync("Select exact new files to add (no recursive folders)"); if (files.Length == 0) return;
        await AddFilesAsync(files, token);
    });
    private async Task AddFilesAsync(string[] files, CancellationToken token)
    {
        var preview = await WorkspaceAsync(new WorkspaceRequest("add", Paths: files, Preview: true), token);
        var destinations = preview.GetProperty("Files").EnumerateArray().Select(x => x.GetProperty("ServerPath").GetString()!).ToArray();
        if (await Dialogs.ReviewAsync(this, "Review explicit adds", WorkspaceOutput.Text ?? "", "Pend exactly these files", Coordination(files)))
            await WorkspaceAsync(new WorkspaceRequest("add", Paths: files, ExpectedServerPaths: destinations), token);
    }
    private async void Get_Click(object? sender, RoutedEventArgs e) => await RunAsync("Preview Get Latest", async token =>
    {
        var path = FolderScope();
        await GetFolderAsync(path, token);
    });
    private async Task GetFolderAsync(string path, CancellationToken token)
    {
        RequireBridge(); connection!.ValidateLocalPath(path);
        if (path.Equals(connection!.WorkspaceRoot, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Choose a specific project or folder before Get Latest. Workspace-root Get is disabled.");
        await WorkspaceAsync(new WorkspaceRequest("get", Path: path, Preview: true), token);
        if (await Dialogs.ReviewAsync(this, "Review Get Latest", path + "\n\n" + WorkspaceOutput.Text + "\n\nThe module rechecks affected pending work, modified files, links and conflicts before applying. It never forces overwrites or automatic conflict resolution.", "Run guarded Get Latest", Coordination([path])))
            await WorkspaceAsync(new WorkspaceRequest("get", Path: path), token);
    }
    private async void Plan_Click(object? sender, RoutedEventArgs e) => await RunAsync("Create and preview check-in plan", async token =>
    {
        var files = PendingGrid.SelectedItems.Cast<PendingFile>().Where(x => x.ItemType == "File").ToArray();
        if (files.Length == 0 || files.Any(x => !x.Eligible)) throw new InvalidOperationException("Select eligible pending files. Review every selected diff first.");
        if ((CommentBox.Text?.Trim().Length ?? 0) < 15) throw new ArgumentException("Supply a descriptive comment of at least 15 characters.");
        var result = await WorkspaceAsync(new WorkspaceRequest("plan", Paths: files.Select(x => x.LocalPath).ToArray(), Comment: CommentBox.Text, ScopeReviewPath: ScopeBox.Text), token);
        planFile = result.GetProperty("PlanFile").GetString(); previewedPlan = null; PlanLabel.Text = planFile;
        await PreviewPlanAsync(token);
    });
    private async Task PreviewPlanAsync(CancellationToken token)
    {
        if (string.IsNullOrEmpty(planFile)) throw new InvalidOperationException("Create or open a saved plan first.");
        var beforeHash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(planFile, token)));
        await WorkspaceAsync(new WorkspaceRequest("preview-plan", PlanFile: planFile), token);
        var afterHash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(planFile, token)));
        if (beforeHash != afterHash) throw new InvalidOperationException("The saved plan changed during preview. Open and review it again.");
        previewedPlan = planFile; previewedPlanHash = afterHash;
    }
    private async void LoadPlan_Click(object? sender, RoutedEventArgs e) => await RunAsync("Open saved check-in plan", async token =>
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Choose the original saved check-in plan", AllowMultiple = false });
        if (files.Count != 1) return;
        planFile = files[0].TryGetLocalPath() ?? throw new ArgumentException("Choose a local plan."); previewedPlan = null; PlanLabel.Text = planFile;
        await PreviewPlanAsync(token);
    });
    private async void Submit_Click(object? sender, RoutedEventArgs e) => await RunAsync("Review saved plan", async token =>
    {
        if (planFile is null || previewedPlan != planFile) throw new InvalidOperationException("Create or open a saved plan and complete its policy preview first.");
        if (string.IsNullOrWhiteSpace(ScopeBox.Text) || !File.Exists(ScopeBox.Text)) throw new InvalidOperationException("Supply an existing approved release-scope review path. Explorer cannot approve a release scope.");
        var plan = await File.ReadAllTextAsync(planFile, token);
        if (Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(planFile, token))) != previewedPlanHash) throw new InvalidOperationException("The saved plan changed after preview. Open and review it again.");
        if (await Dialogs.ReviewAsync(this, "Final check-in review", "ORIGINAL PLAN: " + planFile + "\nAPPROVED SCOPE: " + ScopeBox.Text + "\n\n" + plan + "\n\nThe module revalidates hashes, locks, policies and scope approval, then verifies the durable receipt. If the outcome is uncertain, keep this original plan and inspect history; never create a replacement submission.", "Submit reviewed check-in", "I reviewed all selected diffs, the exact plan/comment and approved scope, completed required coordination, and authorize this check-in."))
        {
            if (Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(planFile, token))) != previewedPlanHash) throw new InvalidOperationException("The saved plan changed during review. Open and review it again.");
            await WorkspaceAsync(new WorkspaceRequest("submit", PlanFile: planFile, ScopeReviewPath: ScopeBox.Text), token);
        }
    });
    private async void Recovery_Click(object? sender, RoutedEventArgs e)
    {
        if (operation is not null || bridge is null) return;
        if (await Dialogs.ReviewAsync(this, "Workspace recovery details", bridge.RecoveryDetails + "\n\nReview pending state and server history. For check-in, retain and reconcile the original plan and TfvcPat receipts using the established helper. Explorer does not rewrite receipts or automatically retry submissions. The known parent-folder receipt issue may require manual investigation.", bridge.HasUnresolvedOperation ? "Acknowledge completed recovery" : null, bridge.HasUnresolvedOperation ? "I verified the actual outcome externally and resolved any uncertainty using the original plan/receipts." : null)) bridge.AcknowledgeRecovery();
    }
    private void Cancel_Click(object? sender, RoutedEventArgs e) => operation?.Cancel();
    private void Window_Closing(object? sender, WindowClosingEventArgs e)
    {
        if (operation is not null) { operation.Cancel(); e.Cancel = true; StatusLabel.Text = "Cancelling the active operation. Close again after it stops."; }
        else client?.Dispose();
    }
}
