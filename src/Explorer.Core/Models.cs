using System.Text.Json;

namespace Explorer.Core;

public sealed record WorkspaceAdapter(string ModulePath, string ConnectionName, string ComputerName, string[]? CoordinationPaths = null, string? CoordinationMessage = null, string? SdkDirectory = null, string? MutexPrefix = null);
public sealed record Connection(string CollectionUrl, string ServerRoot, string Account, string? WorkspaceRoot = null, string? PatFile = null, WorkspaceAdapter? Adapter = null)
{
    public static Connection Load(string file)
    {
        var result = JsonSerializer.Deserialize<Connection>(File.ReadAllText(file), JsonOptions) ?? throw new InvalidOperationException("Connection profile is missing.");
        result.Validate();
        return result;
    }
    public void Validate()
    {
        if (!Uri.TryCreate(CollectionUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0)
            throw new ArgumentException("Collection URL must be HTTPS without credentials, a query or fragment.");
        if (string.IsNullOrWhiteSpace(Account)) throw new ArgumentException("Supply the expected account email to verify the PAT identity.");
        if (string.IsNullOrWhiteSpace(ServerRoot)) throw new ArgumentException("Supply a TFVC server root.");
        ValidateServerPath(ServerRoot);
    }
    public static JsonSerializerOptions JsonOptions { get; } = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };
    public static string ValidateServerPath(string value)
    {
        value = value.Trim();
        if (value != "$/") value = value.TrimEnd('/');
        if (!value.StartsWith("$/", StringComparison.Ordinal) || value.Split('/').Any(s => s is "." or ".." || s.IndexOfAny(['*', '?', '\\', '\0']) >= 0))
            throw new ArgumentException("Choose a literal TFVC server path beginning with $/.");
        return value;
    }
    public string LocalPath(string serverPath)
    {
        serverPath = ValidateServerPath(serverPath);
        if (WorkspaceRoot is null || (!serverPath.Equals(ServerRoot, StringComparison.OrdinalIgnoreCase) && !serverPath.StartsWith(ServerRoot.TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Path is outside the configured workspace mapping.");
        return ValidateLocalPath(Path.Combine(WorkspaceRoot, serverPath[ServerRoot.TrimEnd('/').Length..].TrimStart('/').Replace('/', Path.DirectorySeparatorChar)));
    }
    public string ValidateLocalPath(string value)
    {
        if (value.StartsWith(@"\\", StringComparison.Ordinal) || !Path.IsPathFullyQualified(value) || value.IndexOfAny(['*', '?', '"', '\0']) >= 0)
            throw new ArgumentException("Choose a literal absolute local workspace path.");
        var full = Path.GetFullPath(value).TrimEnd('\\');
        var root = Path.GetFullPath(WorkspaceRoot ?? throw new InvalidOperationException("No local workspace configured.")).TrimEnd('\\');
        if (!full.Equals(root, StringComparison.OrdinalIgnoreCase) && !full.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Path is outside the configured workspace.");
        for (var cursor = full; !string.IsNullOrEmpty(cursor); cursor = Path.GetDirectoryName(cursor))
            if ((File.Exists(cursor) || Directory.Exists(cursor)) && (File.GetAttributes(cursor) & FileAttributes.ReparsePoint) != 0)
                throw new ArgumentException("Workspace links are refused.");
        return full;
    }
}

public sealed record Changeset(int Id, string Author, DateTimeOffset Date, string Comment)
{
    public DateTimeOffset LocalDate => Date.ToLocalTime();
}
public sealed record ServerItem(string Path, bool IsFolder, int Version, long Size, int Encoding = 65001)
{
    public string Name => Path[(Path.LastIndexOf('/') + 1)..];
    public string Kind => IsFolder ? "Folder" : "File";
}
public sealed record ChangedItem(ServerItem Item, string ChangeType, string? SourcePath)
{
    public string Path => Item.Path;
}
public sealed record PendingFile(string ServerPath, string LocalPath, string ItemType, string Change, string Lock, bool Eligible, string? Reason, string? Hash, long Length, int BaseVersion, int Encoding)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string BaseVersionLabel => BaseVersion == 0 ? "New" : $"C{BaseVersion}";
}
public sealed record FileText(string Text, int Encoding, long Bytes);
public sealed record Comparison(string Title, string BeforeLabel, string AfterLabel, FileText Before, FileText After);
