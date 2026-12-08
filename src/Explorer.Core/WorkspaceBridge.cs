using System.Diagnostics;
using System.Text.Json;

namespace Explorer.Core;

public sealed record WorkspaceRequest(string Operation, string? Path = null, string[]? Paths = null, bool Preview = false, string[]? ExpectedServerPaths = null, string? Comment = null, string? PlanFile = null, string? ScopeReviewPath = null, int ChangesetId = 0, string? ExpectedComment = null);
public sealed class WorkspaceBridge
{
    private readonly string script;
    private readonly string stateRoot;
    private readonly Connection connection;
    public string RecoveryFile => System.IO.Path.Combine(stateRoot, "unresolved-operation.json");
    public bool HasUnresolvedOperation => File.Exists(RecoveryFile);
    public WorkspaceBridge(Connection connection, string script, string? stateRoot = null)
    {
        this.connection = connection; this.script = script;
        this.stateRoot = stateRoot ?? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TfvcExplorer");
    }
    public string RecoveryDetails => HasUnresolvedOperation ? File.ReadAllText(RecoveryFile) : "No unresolved operation recorded by Explorer.";
    public static bool IsMutation(WorkspaceRequest request) => !request.Preview && request.Operation is "checkout" or "add" or "get" or "submit" or "comment-edit" or "undo";
    public async Task<JsonElement> RunAsync(WorkspaceRequest request, CancellationToken token)
    {
        if (!OperatingSystem.IsWindows() || connection.Adapter is null || !Environment.MachineName.Equals(connection.Adapter.ComputerName, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Workspace operations require the configured Windows workspace host and guarded module.");
        if (request.Path is not null) connection.ValidateLocalPath(request.Path);
        if (request.Paths is not null) foreach (var path in request.Paths) connection.ValidateLocalPath(path);
        var mutation = IsMutation(request);
        if ((mutation || request.Operation == "plan") && HasUnresolvedOperation) throw new InvalidOperationException("An earlier workspace operation needs review. Open Recovery details; inspect history, pending state and the original plan/receipts before clearing it.");
        Directory.CreateDirectory(stateRoot);
        var requestFile = System.IO.Path.Combine(stateRoot, Guid.NewGuid().ToString("N") + ".request.json");
        await File.WriteAllTextAsync(requestFile, JsonSerializer.Serialize(new { Request = request, Adapter = connection.Adapter, Connection = connection }, Connection.JsonOptions), token);
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SysWOW64", "WindowsPowerShell", "v1.0", "powershell.exe"))
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8 };
        foreach (var arg in new[] { "-NoProfile", "-NonInteractive", "-File", script, "-RequestFile", requestFile }) process.StartInfo.ArgumentList.Add(arg);
        // SE 12-07-26 Isolate the legacy SDK worker from ARM/PowerShell 7 module paths.
        process.StartInfo.Environment["PSModulePath"] = @"C:\Windows\SysWOW64\WindowsPowerShell\v1.0\Modules;C:\Windows\System32\WindowsPowerShell\v1.0\Modules";
        var started = false;
        var ownMarker = false;
        try
        {
            token.ThrowIfCancellationRequested();
            if (mutation)
            {
                // Atomic creation also stops a second Explorer process starting a mutation.
                await using var marker = new FileStream(RecoveryFile, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
                ownMarker = true;
                await JsonSerializer.SerializeAsync(marker, new { StartedUtc = DateTimeOffset.UtcNow, Request = request, Note = "Outcome requires verification if this marker remains. Preserve the original plan and TfvcPat receipts. Do not resubmit using a new plan." }, Connection.JsonOptions, token);
                marker.Flush(flushToDisk: true);
            }
            started = process.Start();
            var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
            try { await process.WaitForExitAsync(token); }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
                throw;
            }
            var output = await stdout; var error = await stderr;
            if (process.ExitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "TFVC helper failed. Inspect Pending Changes before retrying." : error.Trim());
            using var doc = JsonDocument.Parse(output);
            if (mutation) File.Delete(RecoveryFile);
            return doc.RootElement.Clone();
        }
        finally
        {
            if (!started && ownMarker && File.Exists(RecoveryFile)) File.Delete(RecoveryFile);
            File.Delete(requestFile);
        }
    }
    // Clearing this marker acknowledges an external review; it never edits module receipts.
    public void AcknowledgeRecovery() { if (HasUnresolvedOperation) File.Delete(RecoveryFile); }
}
