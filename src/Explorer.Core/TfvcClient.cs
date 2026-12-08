using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Explorer.Core;

public sealed class TfvcClient : IDisposable
{
    public const int MaxFileBytes = 4 * 1024 * 1024;
    private readonly Connection connection;
    private readonly HttpClient http;
    private readonly Func<AuthenticationHeaderValue> credential;
    private bool verified;
    public TfvcClient(Connection connection, HttpMessageHandler? handler = null, Func<AuthenticationHeaderValue>? credential = null)
    {
        this.connection = connection;
        connection.Validate();
        this.credential = credential ?? (() => PatCredential.ReadHeader(connection.PatFile ?? throw new InvalidOperationException("Enter a session PAT to connect.")));
        http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false, UseDefaultCredentials = false })
        { BaseAddress = new Uri(connection.CollectionUrl.TrimEnd('/') + "/"), Timeout = TimeSpan.FromSeconds(45) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("TfvcExplorer/0.1");
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }
    public async Task<string> VerifyIdentityAsync(CancellationToken token)
    {
        using var doc = await JsonAsync("_apis/connectionData?connectOptions=0&lastChangeId=-1&lastChangeId64=-1", token);
        var user = doc.RootElement.GetProperty("authenticatedUser");
        var account = Text(user, "uniqueName");
        if (string.IsNullOrEmpty(account) && user.TryGetProperty("properties", out var properties) && properties.TryGetProperty("Account", out var value)) account = Text(value, "$value");
        if (!account.Equals(connection.Account, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The authenticated account does not match the configured account. Requests stopped.");
        verified = true;
        return Text(user, "providerDisplayName") is { Length: > 0 } name ? name : account;
    }
    private void RequireIdentity() { if (!verified) throw new InvalidOperationException("Connect and verify the configured identity first."); }
    public async Task<List<Changeset>> HistoryAsync(string path, int skip, CancellationToken token)
    {
        RequireIdentity(); path = Connection.ValidateServerPath(path);
        using var doc = await JsonAsync("_apis/tfvc/changesets?api-version=7.1&searchCriteria.followRenames=true&maxCommentLength=10000&searchCriteria.itemPath=" + Uri.EscapeDataString(path) + "&$top=100&$skip=" + skip, token);
        return doc.RootElement.GetProperty("value").EnumerateArray().Select(x => new Changeset(x.GetProperty("changesetId").GetInt32(), Text(x.GetProperty("author"), "displayName"), x.GetProperty("createdDate").GetDateTimeOffset(), Text(x, "comment"))).ToList();
    }
    public async Task<List<ServerItem>> BrowseAsync(string path, CancellationToken token)
    {
        RequireIdentity(); path = Connection.ValidateServerPath(path);
        using var doc = await JsonAsync("_apis/tfvc/items?api-version=7.1&recursionLevel=OneLevel&scopePath=" + Uri.EscapeDataString(path), token);
        return doc.RootElement.GetProperty("value").EnumerateArray().Select(Item).Where(x => !x.Path.Equals(path, StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x.IsFolder).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }
    public async Task<List<ChangedItem>> ChangesAsync(int id, CancellationToken token)
    {
        RequireIdentity();
        if (id <= 0) throw new ArgumentException("Changeset must be positive.");
        var result = new List<ChangedItem>();
        for (var skip = 0; ; skip += 200)
        {
            using var doc = await JsonAsync($"_apis/tfvc/changesets/{id}/changes?api-version=7.1&$top=200&$skip={skip}", token);
            var page = doc.RootElement.GetProperty("value").EnumerateArray().ToArray();
            result.AddRange(page.Select(x => new ChangedItem(Item(x.GetProperty("item")), Text(x, "changeType"), Text(x, "sourceServerItem"))));
            if (page.Length < 200) return result;
            if (result.Count >= 50000) throw new InvalidOperationException("Changeset exceeds the 50,000 item safety limit; use the server client.");
        }
    }
    public async Task<JsonElement> DetailsAsync(int id, CancellationToken token)
    {
        RequireIdentity();
        if (id <= 0) throw new ArgumentException("Changeset must be positive.");
        using var doc = await JsonAsync($"_apis/tfvc/changesets/{id}?api-version=7.1&includeDetails=true&includeWorkItems=true&maxChangeCount=0&maxCommentLength=1000000", token);
        return doc.RootElement.Clone();
    }
    public async Task<FileText> ContentAsync(string path, int version, CancellationToken token)
    {
        RequireIdentity(); Connection.ValidateServerPath(path);
        if (version <= 0) return new FileText("", 65001, 0);
        using var doc = await JsonAsync("_apis/tfvc/items?api-version=7.1&path=" + Uri.EscapeDataString(path) + "&versionDescriptor.versionType=Changeset&versionDescriptor.version=" + version, token);
        var meta = Item(doc.RootElement);
        if (meta.IsFolder) throw new InvalidOperationException("Select a file to compare.");
        if (meta.Size > MaxFileBytes) throw new InvalidOperationException("This file exceeds the 4 MB diff limit.");
        var encoding = meta.Encoding;
        if (encoding <= 0) throw new InvalidOperationException("Binary file: text comparison is unavailable.");
        using var response = await SendAsync("_apis/tfvc/items?api-version=7.1&download=true&path=" + Uri.EscapeDataString(path) + "&versionDescriptor.versionType=Changeset&versionDescriptor.version=" + version, "application/octet-stream", token);
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        return Decode(await ReadLimitedAsync(stream, token), encoding);
    }
    public async Task<Comparison> CompareAsync(ChangedItem change, int id, CancellationToken token)
    {
        if (change.Item.IsFolder) throw new InvalidOperationException("Select a file to compare.");
        var flags = change.ChangeType.Split(',', StringSplitOptions.TrimEntries);
        bool Has(string s) => flags.Contains(s, StringComparer.OrdinalIgnoreCase);
        var empty = new FileText("", 65001, 0);
        var beforePath = Has("rename") ? change.SourcePath : change.Path;
        if (Has("rename") && string.IsNullOrEmpty(beforePath)) throw new InvalidOperationException("The server omitted the original rename path; automatic comparison is unavailable.");
        var before = Has("add") || Has("branch") ? Task.FromResult(empty) : ContentAsync(beforePath!, id - 1, token);
        var after = Has("delete") ? Task.FromResult(empty) : ContentAsync(change.Path, id, token);
        await Task.WhenAll(before, after);
        return new Comparison(change.Path, $"{beforePath} · C{id - 1}", $"{change.Path} · C{id}", await before, await after);
    }
    public async Task<Comparison> ComparePendingAsync(PendingFile file, CancellationToken token)
    {
        if (!file.ItemType.Equals("File", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Select a pending file.");
        var path = connection.ValidateLocalPath(file.LocalPath);
        var before = file.BaseVersion == 0 ? new FileText("", 65001, 0) : await ContentAsync(file.ServerPath, file.BaseVersion, token);
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 65536, true);
        var after = Decode(await ReadLimitedAsync(stream, token), file.Encoding);
        return new Comparison(file.ServerPath, $"Workspace baseline C{file.BaseVersion}", "Local file (unsaved editor changes excluded)", before, after);
    }
    public static FileText Decode(byte[] bytes, int codePage)
    {
        if (codePage <= 0) throw new InvalidOperationException("Binary file: text comparison is unavailable.");
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var encoding = Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        string text;
        try { text = encoding.GetString(bytes); } catch (DecoderFallbackException) { throw new InvalidOperationException("File contents do not match their recorded text encoding."); }
        text = text.TrimStart('\uFEFF');
        if (text.Contains('\0')) throw new InvalidOperationException("Binary contents detected; text comparison is unavailable.");
        return new FileText(text, codePage, bytes.Length);
    }
    private static async Task<byte[]> ReadLimitedAsync(Stream stream, CancellationToken token)
    {
        using var buffer = new MemoryStream(); var chunk = new byte[65536]; int count;
        while ((count = await stream.ReadAsync(chunk, token)) > 0)
        {
            if (buffer.Length + count > MaxFileBytes) throw new InvalidOperationException("This file exceeds the 4 MB diff limit.");
            buffer.Write(chunk, 0, count);
        }
        return buffer.ToArray();
    }
    private async Task<JsonDocument> JsonAsync(string uri, CancellationToken token)
    {
        using var response = await SendAsync(uri, "application/json", token);
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        return await JsonDocument.ParseAsync(stream, cancellationToken: token);
    }
    private async Task<HttpResponseMessage> SendAsync(string uri, string accept, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Authorization = credential(); request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
        HttpResponseMessage response;
        try { response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token); }
        catch (HttpRequestException) { throw new InvalidOperationException("TFVC could not be reached. Check the network and retry the read request."); }
        finally { request.Headers.Authorization = null; }
        if (!response.IsSuccessStatusCode)
        {
            var code = response.StatusCode; response.Dispose();
            throw new InvalidOperationException(code is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                ? "TFVC denied access. Renew the saved credential through its existing masked prompt, or reconnect with a current session PAT."
                : $"TFVC returned HTTP {(int)code}. No write was requested.");
        }
        return response;
    }
    private static string Text(JsonElement x, string key) => x.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    private static ServerItem Item(JsonElement x) => new(Text(x, "path"), x.TryGetProperty("isFolder", out var f) && f.GetBoolean(), x.TryGetProperty("version", out var v) ? v.GetInt32() : 0, x.TryGetProperty("size", out var s) ? s.GetInt64() : 0,
        x.TryGetProperty("encoding", out var e) ? e.GetInt32() : x.TryGetProperty("contentMetadata", out var m) && m.TryGetProperty("encoding", out e) ? e.GetInt32() : 0);
    public void Dispose() => http.Dispose();
}
