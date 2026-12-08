using Explorer.Core;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

var passed = 0;
void Check(bool condition, string name) { if (!condition) throw new Exception("FAILED: " + name); passed++; Console.WriteLine("PASS " + name); }
async Task Reject(Func<Task> action, string name) { try { await action(); } catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or OperationCanceledException) { Check(true, name); return; } throw new Exception("Expected refusal: " + name); }
var profile = new Connection("https://example.invalid/collection/", "$/Project", "reader@example.invalid");
var token = CancellationToken.None;
// SE 12-07-26 Reconstruct both inputs from randomized edits, including duplicates.
var random = new Random(731);
for (var iteration = 0; iteration < 300; iteration++)
{
    string Make() => string.Join('\n', Enumerable.Range(0, random.Next(0, 30)).Select(_ => random.Next(0, 7).ToString()));
    var before = Make(); var after = Make(); var diff = LineDiff.Create(before, after, token);
    var left = string.Join('\n', diff.Lines.Where(x => x.Kind != "+").Select(x => x.Text));
    var right = string.Join('\n', diff.Lines.Where(x => x.Kind != "−").Select(x => x.Text));
    if (left != before || right != after) throw new Exception("Diff reconstruction failed at iteration " + iteration);
}
Check(true, "300 randomized diff reconstructions preserve both inputs");
Check(LineDiff.Create("a\r\n", "a\n", token).Note.Contains("Only line endings"), "line endings remain visible");
Check(LineDiff.Create("a", "a\n", token).Lines.Any(x => x.Kind == "+"), "final newline remains visible");
await Reject(() => Task.Run(() => LineDiff.Create("a", "b", new CancellationToken(true))), "diff cancellation");
await Reject(() => Task.Run(() => Connection.ValidateServerPath("$/Project/../Other")), "server traversal refusal");
await Reject(() => Task.Run(() => new Connection("http://example.invalid/", "$/Project", "a").Validate()), "HTTPS required");
await Reject(() => Task.Run(() => new Connection("https://user:password@example.invalid/", "$/Project", "a").Validate()), "URL credentials refused");
await Reject(() => Task.Run(() => TfvcClient.Decode([0, 1, 2], 0)), "binary metadata refused");
await Reject(() => Task.Run(() => TfvcClient.Decode([65, 0, 66], 65001)), "binary null contents refused");
Check(TfvcClient.Decode(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("hello Ω")).ToArray(), 1200).Text == "hello Ω", "UTF16 BOM decoded");
Check(TfvcClient.Decode([0x63, 0x61, 0x66, 0xE9], 1252).Text == "café", "legacy codepage decoded");
var fake = new FakeHandler();
using (var client = new TfvcClient(profile, fake, () => new AuthenticationHeaderValue("Basic", "test-placeholder")))
{
    await Reject(() => client.HistoryAsync("$/Project", 0, token), "identity verification required");
    Check(await client.VerifyIdentityAsync(token) == "Test Reader", "expected identity verified");
    var history = await client.HistoryAsync("$/Project/a & b.cs", 100, token);
    Check(history.Count == 1 && history[0].Id == 9 && fake.LastQuery.Contains("%26") && fake.LastQuery.Contains("$skip=100"), "history query escaping and pagination");
    var changes = await client.ChangesAsync(9, token);
    Check(changes.Count == 201 && fake.ChangePages == 2, "changeset file list pagination");
    var compare = await client.CompareAsync(new ChangedItem(new ServerItem("$/Project/renamed.cs", false, 9, 3), "rename, edit", "$/Project/original.cs"), 9, token);
    Check(compare.BeforeLabel.Contains("original.cs") && compare.Before.Text == "old" && compare.After.Text == "new", "rename comparison uses original server path");
    compare = await client.CompareAsync(new ChangedItem(new ServerItem("$/Project/new.cs", false, 9, 3), "add", null), 9, token);
    Check(compare.Before.Text == "" && compare.After.Text == "new", "new file compared against empty baseline");
    compare = await client.CompareAsync(new ChangedItem(new ServerItem("$/Project/deleted.cs", false, 9, 3), "delete", null), 9, token);
    Check(compare.Before.Text == "old" && compare.After.Text == "", "deleted file compared against empty result");
    using var cancel = new CancellationTokenSource(80); fake.Delay = true; var watch = Stopwatch.StartNew();
    await Reject(() => client.HistoryAsync("$/Project", 0, cancel.Token), "slow request cancellation");
    Check(watch.ElapsedMilliseconds < 1500, "slow read cancellation completes promptly");
}
using (var wrong = new TfvcClient(profile with { Account = "someone-else@example.invalid" }, new FakeHandler(), () => new AuthenticationHeaderValue("Basic", "test-placeholder")))
    await Reject(() => wrong.VerifyIdentityAsync(token), "wrong identity refused");
Check(!WorkspaceBridge.IsMutation(new WorkspaceRequest("get", Preview: true)) && WorkspaceBridge.IsMutation(new WorkspaceRequest("get")) && WorkspaceBridge.IsMutation(new WorkspaceRequest("submit")), "recovery mutation classification");
var marker = "[TfvcPatBatch:0123456789abcdef0123456789abcdef]";
Check(CommentPolicy.Prepare("Original prose\n" + marker, "Revised prose") == "Revised prose\r\n" + marker, "comment edit preserves durable receipt marker");
Check(CommentPolicy.EditableText("Original prose\r\n" + marker) == "Original prose", "receipt markers excluded from editable prose");
await Reject(() => Task.Run(() => CommentPolicy.Prepare("Original " + marker, "Wrong [TfvcPatBatch:11111111111111111111111111111111]")), "invented or replaced receipt markers refused");
await Reject(() => Task.Run(() => CommentPolicy.Prepare("Original", "  ")), "empty replacement comment refused");
Check(WorkspaceBridge.IsMutation(new WorkspaceRequest("comment-edit")) && !WorkspaceBridge.IsMutation(new WorkspaceRequest("comment-read")), "comment mutation has durable recovery guard");
if (args.Contains("--live"))
{
    var index = Array.IndexOf(args, "--profile");
    if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Live checks require --profile <local metadata file>. Never pass a PAT.");
    var connection = Connection.Load(args[index + 1]);
    using var client = new TfvcClient(connection); using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
    var watch = Stopwatch.StartNew(); await client.VerifyIdentityAsync(timeout.Token); Check(true, $"live expected identity ({watch.ElapsedMilliseconds} ms)");
    watch.Restart(); var folders = await client.BrowseAsync(connection.ServerRoot, timeout.Token); Check(folders.Count > 0, $"live one-level browse: {folders.Count} items ({watch.ElapsedMilliseconds} ms)");
    watch.Restart(); var history = await client.HistoryAsync(connection.ServerRoot, 0, timeout.Token); Check(history.Count > 0, $"live history: {history.Count} changesets ({watch.ElapsedMilliseconds} ms)");
    var changes = await client.ChangesAsync(history[0].Id, timeout.Token); Check(changes.Count > 0, $"live changeset: {changes.Count} changed items");
    var file = changes.First(x => !x.Item.IsFolder && new[] { ".cs", ".vb", ".txt", ".md", ".config" }.Contains(Path.GetExtension(x.Path).ToLowerInvariant()));
    var comparison = await client.CompareAsync(file, history[0].Id, timeout.Token);
    var diff = LineDiff.Create(comparison.Before.Text, comparison.After.Text, timeout.Token); Check(diff.Lines.Count > 0, $"live version download and diff: {diff.Lines.Count} rows (contents omitted)");
    if (args.Contains("--workspace"))
    {
        var bridgeIndex = Array.IndexOf(args, "--bridge"); var stateIndex = Array.IndexOf(args, "--state");
        var bridge = new WorkspaceBridge(connection, args[bridgeIndex + 1], args[stateIndex + 1]);
        var status = await bridge.RunAsync(new WorkspaceRequest("status", Path: connection.WorkspaceRoot), timeout.Token);
        Check(status.ValueKind == JsonValueKind.Object, "live guarded workspace status (read only)");
        var pending = await bridge.RunAsync(new WorkspaceRequest("pending", Path: connection.WorkspaceRoot), timeout.Token);
        Check(pending.ValueKind is JsonValueKind.Object or JsonValueKind.Array, "live guarded pending changes (read only)");
        var comment = await bridge.RunAsync(new WorkspaceRequest("comment-read", ChangesetId: history[0].Id), timeout.Token);
        Check(comment.GetProperty("UpdateApiAvailable").GetBoolean() && !comment.GetProperty("Updated").GetBoolean(), "live SDK comment read and editing API discovery (no edit)");
    }
}
Console.WriteLine($"Completed {passed} checks. No workspace mutations requested.");
sealed class FakeHandler : HttpMessageHandler
{
    public bool Delay;
    public int ChangePages;
    public string LastQuery = "";
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method != HttpMethod.Get) throw new Exception("Read client attempted a mutation.");
        if (Delay) await Task.Delay(30000, cancellationToken);
        LastQuery = request.RequestUri!.Query;
        if (request.RequestUri.AbsolutePath.EndsWith("connectionData")) return Json(new { authenticatedUser = new { uniqueName = "reader@example.invalid", providerDisplayName = "Test Reader" } });
        if (request.RequestUri.AbsolutePath.EndsWith("/changes"))
        {
            var count = ChangePages++ == 0 ? 200 : 1;
            return Json(new { value = Enumerable.Range(0, count).Select(i => new { item = new { path = "$/Project/a.cs", version = 9, size = 3, encoding = 65001 }, changeType = "edit" }).ToArray() });
        }
        if (request.RequestUri.AbsolutePath.EndsWith("/items"))
        {
            if (LastQuery.Contains("download=true")) return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Encoding.UTF8.GetBytes(LastQuery.Contains("version=8") ? "old" : "new")) };
            return Json(new { path = "$/Project/a.cs", version = 9, size = 3, encoding = 65001 });
        }
        return Json(new { value = new[] { new { changesetId = 9, author = new { displayName = "Test" }, createdDate = "2026-12-07T12:00:00Z", comment = "Test history" } } });
    }
    private static HttpResponseMessage Json(object value) => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json") };
}
