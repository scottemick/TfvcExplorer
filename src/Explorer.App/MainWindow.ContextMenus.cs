using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Explorer.Core;

namespace Explorer.App;

public partial class MainWindow
{
    private ContextMenu? workspaceContextMenu;
    private void OpenWorkspaceMenu(ContextMenu menu, Control owner)
    {
        workspaceContextMenu?.Close(); workspaceContextMenu = menu; menu.Open(owner);
    }
    private void InitializeWorkspaceMenus()
    {
        // SE 12-07-26 Resolve the row under the context gesture, rather than acting
        // on a previously selected file. A blank-area click has no file target.
        BrowserGrid.ContextRequested += (_, args) =>
        {
            if (operation is not null) return;
            var item = ContextRow<ServerItem>(BrowserGrid, args);
            if (item is not null) BrowserGrid.SelectedItem = item;
            var folder = item?.IsFolder == true ? item.Path : item is not null ? ParentServerPath(item.Path) : browsePath;
            var localFolder = ExistingLocalFolder(folder);
            var menu = new ContextMenu();
            menu.Items.Add(Action("Open folder / file history", connected && item is not null, async () => await RunAsync("Open item", async token =>
            {
                PathBox.Text = item!.Path;
                if (item.IsFolder) await BrowseAsync(token); else await LoadHistoryAsync(false, token);
            })));
            menu.Items.Add(Action("File history", connected && item is not null, async () => await RunAsync("Read history", async token =>
            {
                PathBox.Text = item!.Path; await LoadHistoryAsync(false, token);
            })));
            menu.Items.Add(new Separator());
            var localFile = item is { IsFolder: false } ? ExistingLocalFile(item.Path) : null;
            menu.Items.Add(Action("Check out this file (exclusive)…", bridge is not null && localFile is not null, async () =>
                await RunAsync("Exclusive checkout", token => CheckoutFilesAsync([localFile!], token))));
            menu.Items.Add(Action("Add new files…", bridge is not null && localFolder is not null, async () =>
                await RunAsync("Preview explicit adds", async token =>
                {
                    var files = await ChooseFilesAsync("Select exact new files to add", localFolder);
                    if (files.Length > 0) await AddFilesAsync(files, token);
                })));
            menu.Items.Add(Action("View pending changes / prepare check-in…", bridge is not null && localFolder is not null, async () =>
                await RunAsync("Read pending changes", async token =>
                {
                    PathBox.Text = folder; await RefreshPendingAsync(token);
                })));
            menu.Items.Add(Action("Preview / Get Latest in this folder…", bridge is not null && localFolder is not null && !string.Equals(localFolder, connection?.WorkspaceRoot, StringComparison.OrdinalIgnoreCase), async () =>
                await RunAsync("Preview Get Latest", token => GetFolderAsync(localFolder!, token))));
            if (bridge is null) menu.Items.Add(new MenuItem { Header = connected ? "Workspace adapter is not configured" : "Connect to enable workspace actions", IsEnabled = false });
            else if (item is not null && (item.IsFolder ? localFolder is null : localFile is null)) menu.Items.Add(new MenuItem { Header = "Item is not downloaded in the local workspace", IsEnabled = false });
            args.Handled = true; OpenWorkspaceMenu(menu, BrowserGrid);
        };
        PendingGrid.ContextRequested += (_, args) =>
        {
            if (operation is not null) return;
            var item = ContextRow<PendingFile>(PendingGrid, args);
            if (item is not null && !PendingGrid.SelectedItems.Contains(item)) PendingGrid.SelectedItem = item;
            var menu = new ContextMenu();
            menu.Items.Add(Action("Compare this pending file", connected && item?.ItemType == "File", async () =>
                await RunAsync("Compare pending file", async token => await ShowDiffAsync(await client!.ComparePendingAsync(item!, token), token))));
            menu.Items.Add(Action("Review selected files for check-in…", bridge is not null && item is not null, () =>
            {
                MainTabs.SelectedIndex = 2; CommentBox.Focus();
                StatusLabel.Text = "Review the selected diffs, enter a comment, then choose Prepare check-in. Submission has a separate final review.";
                return Task.CompletedTask;
            }));
            menu.Items.Add(Action("Undo this unchanged checkout…", bridge is not null && item is { ItemType: "File", Lock: "CheckOut" }, async () =>
                await RunAsync("Undo unchanged checkout", async token =>
                {
                    if (await Dialogs.ReviewAsync(this, "Release unchanged checkout", item!.LocalPath + "\n\nThe guarded module will release only an unchanged edit checkout. Modified contents are refused; this action never discards edits.", "Release unchanged checkout", "I approve undoing this exact unchanged checkout."))
                        await WorkspaceAsync(new WorkspaceRequest("undo", Path: item.LocalPath), token);
                })));
            menu.Items.Add(Action("Refresh pending changes", bridge is not null, async () => await RunAsync("Read pending changes", RefreshPendingAsync)));
            args.Handled = true; OpenWorkspaceMenu(menu, PendingGrid);
        };
    }
    private static T? ContextRow<T>(DataGrid grid, ContextRequestedEventArgs args) where T : class
    {
        if (!args.TryGetPosition(grid, out var point)) return grid.SelectedItem as T;
        var visual = grid.InputHitTest(point) as Visual;
        return visual?.GetSelfAndVisualAncestors().OfType<DataGridRow>().FirstOrDefault()?.DataContext as T;
    }
    private static MenuItem Action(string label, bool enabled, Func<Task> action)
    {
        var item = new MenuItem { Header = label, IsEnabled = enabled };
        item.Click += async (_, _) => await action();
        return item;
    }
    private static string ParentServerPath(string path) => path.LastIndexOf('/') <= 1 ? "$/" : path[..path.LastIndexOf('/')];
    private string? ExistingLocalFolder(string serverPath)
    {
        try { var local = connection?.LocalPath(serverPath); return local is not null && Directory.Exists(local) ? local : null; }
        catch (ArgumentException) { return null; }
    }
    private string? ExistingLocalFile(string serverPath)
    {
        try { var local = connection?.LocalPath(serverPath); return local is not null && File.Exists(local) ? local : null; }
        catch (ArgumentException) { return null; }
    }
    private void OpenWorkspace_Click(object? sender, RoutedEventArgs args) => MainTabs.SelectedIndex = 2;
    private async void BrowserCheckout_Click(object? sender, RoutedEventArgs args) => await RunAsync("Exclusive checkout", async token =>
    {
        RequireBridge();
        if (BrowserGrid.SelectedItem is not ServerItem { IsFolder: false } file) throw new InvalidOperationException("Select a downloaded file in Folders, or use Check out files on the Pending & check-in tab.");
        await CheckoutFilesAsync([connection!.LocalPath(file.Path)], token);
    });
    private async void BrowserPending_Click(object? sender, RoutedEventArgs args) => await RunAsync("Read pending changes", async token =>
    {
        var item = BrowserGrid.SelectedItem as ServerItem;
        PathBox.Text = item?.IsFolder == true ? item.Path : item is not null ? ParentServerPath(item.Path) : browsePath;
        await RefreshPendingAsync(token);
    });
}
