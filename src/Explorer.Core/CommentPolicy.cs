using System.Text.RegularExpressions;
namespace Explorer.Core;

public static partial class CommentPolicy
{
    // SE 12-07-26 Helper receipts are stable identities used after lost replies.
    // Keep all bracketed tool/GUID markers even when the prose is replaced.
    [GeneratedRegex(@"\[[A-Za-z][A-Za-z0-9_-]*:[A-Fa-f0-9-]{16,64}\]")]
    private static partial Regex Marker();
    public static string EditableText(string original) => Marker().Replace(original, "").TrimEnd();
    public static string[] Markers(string original) => Marker().Matches(original).Select(x => x.Value).ToArray();
    public static string Prepare(string original, string replacement)
    {
        var markers = Markers(original);
        if (Markers(replacement).Any(x => !markers.Contains(x, StringComparer.Ordinal))) throw new ArgumentException("Receipt markers cannot be changed or invented.");
        var text = EditableText(replacement).Trim();
        if (text.Length == 0) throw new ArgumentException("Enter a nonempty changeset comment.");
        if (text.Length > 30000) throw new ArgumentException("Comment exceeds the editor's 30,000 character limit.");
        return text + (markers.Length == 0 ? "" : "\r\n" + string.Join("\r\n", markers));
    }
}
