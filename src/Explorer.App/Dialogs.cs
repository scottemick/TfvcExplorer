using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Explorer.Core;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace Explorer.App;

internal sealed record SessionLogin(Connection Connection, AuthenticationHeaderValue Header);
internal static class Dialogs
{
    public static async Task<string?> EditCommentAsync(Window owner, int id, string original)
    {
        var dialog = new Window { Title = $"Edit changeset {id} comment", Width = 850, Height = 650, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var panel = new DockPanel { Margin = new Thickness(18) };
        var description = new TextBlock { Text = "Edit the comment prose. Existing check-in receipt markers are preserved automatically.\nSaving requires server permission; the next screen shows the exact old and new comments.", TextWrapping = Avalonia.Media.TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(description, Dock.Top); panel.Children.Add(description);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var cancel = new Button { Content = "Cancel" }; cancel.Click += (_, _) => dialog.Close(null); buttons.Children.Add(cancel);
        var review = new Button { Content = "Review replacement" }; buttons.Children.Add(review); DockPanel.SetDock(buttons, Dock.Bottom); panel.Children.Add(buttons);
        var editor = new TextBox { Text = CommentPolicy.EditableText(original), AcceptsReturn = true, TextWrapping = Avalonia.Media.TextWrapping.Wrap, VerticalContentAlignment = VerticalAlignment.Top };
        review.Click += (_, _) => dialog.Close(editor.Text); panel.Children.Add(editor); dialog.Content = panel;
        return await dialog.ShowDialog<string?>(owner);
    }
    public static async Task<bool> ReviewAsync(Window owner, string title, string details, string? action = null, string? acknowledgement = null)
    {
        var dialog = new Window { Title = title, Width = 850, Height = 650, MinWidth = 500, MinHeight = 350, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var panel = new DockPanel { Margin = new Thickness(18) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var close = new Button { Content = action is null ? "Close" : "Cancel" }; close.Click += (_, _) => dialog.Close(false); buttons.Children.Add(close);
        CheckBox? check = null;
        if (acknowledgement is not null) check = new CheckBox { Content = acknowledgement, Margin = new Thickness(0, 10) };
        if (action is not null)
        {
            var confirm = new Button { Content = action, IsEnabled = check is null };
            if (check is not null) check.IsCheckedChanged += (_, _) => confirm.IsEnabled = check.IsChecked == true;
            confirm.Click += (_, _) => dialog.Close(true); buttons.Children.Add(confirm);
        }
        DockPanel.SetDock(buttons, Dock.Bottom); panel.Children.Add(buttons);
        if (check is not null) { DockPanel.SetDock(check, Dock.Bottom); panel.Children.Add(check); }
        panel.Children.Add(new TextBox { Text = details, IsReadOnly = true, AcceptsReturn = true, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontFamily = new Avalonia.Media.FontFamily("monospace"), FontSize = 12 });
        dialog.Content = panel; return await dialog.ShowDialog<bool>(owner);
    }
    public static async Task<SessionLogin?> LoginAsync(Window owner)
    {
        var dialog = new Window { Title = "Connect to TFVC", Width = 620, Height = 505, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var panel = new StackPanel { Margin = new Thickness(24), Spacing = 7 };
        panel.Children.Add(new TextBlock { Text = "Azure DevOps / TFS collection", FontSize = 20, FontWeight = Avalonia.Media.FontWeight.SemiBold });
        panel.Children.Add(new TextBlock { Text = "Your PAT stays in memory for this session. It is never saved.", TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        TextBox Field(string label, string hint)
        {
            panel.Children.Add(new TextBlock { Text = label });
            var field = new TextBox { PlaceholderText = hint }; panel.Children.Add(field); return field;
        }
        var url = Field("HTTPS collection URL", "https://dev.azure.com/your-organization/");
        var root = Field("TFVC server root", "$/YourProject");
        var account = Field("Expected account email", "you@example.com");
        var pat = Field("Personal access token (Code: Read is enough for history)", "PAT"); pat.PasswordChar = '●';
        var error = new TextBlock { Foreground = Avalonia.Media.Brushes.Firebrick, TextWrapping = Avalonia.Media.TextWrapping.Wrap }; panel.Children.Add(error);
        var button = new Button { Content = "Connect", HorizontalAlignment = HorizontalAlignment.Right };
        button.Click += (_, _) =>
        {
            try
            {
                var connection = new Connection(url.Text?.Trim() ?? "", root.Text?.Trim() ?? "", account.Text?.Trim() ?? ""); connection.Validate();
                if (string.IsNullOrWhiteSpace(pat.Text) || pat.Text.Contains('\r') || pat.Text.Contains('\n')) throw new ArgumentException("Enter a PAT.");
                var bytes = Encoding.UTF8.GetBytes(":" + pat.Text);
                try { dialog.Close(new SessionLogin(connection, new AuthenticationHeaderValue("Basic", Convert.ToBase64String(bytes)))); }
                finally { CryptographicOperations.ZeroMemory(bytes); pat.Text = ""; }
            }
            catch (ArgumentException ex) { error.Text = ex.Message; }
        };
        panel.Children.Add(button); dialog.Content = panel;
        return await dialog.ShowDialog<SessionLogin?>(owner);
    }
}
