# SE 12-07-26 Metadata-only SDK adapter. File/workspace mutations remain in TfvcPat.
# The token is decrypted only in this worker's memory; it never crosses a process boundary.
[CmdletBinding()]
param([Parameter(Mandatory=$true)]$Envelope)
$ErrorActionPreference='Stop'
$connection=$null; $mutex=$null; $held=$false; $plain=$null
try {
    $config=$Envelope.Connection; $adapter=$Envelope.Adapter; $request=$Envelope.Request
    if ($request.Operation -notin 'comment-read','comment-edit' -or [int]$request.ChangesetId -lt 1) { throw 'Invalid comment operation.' }
    if (-not $adapter.SdkDirectory -or -not $config.PatFile) { throw 'Comment editing requires a configured Windows SDK directory and existing DPAPI credential.' }
    $uri=[uri]$config.CollectionUrl
    if ($uri.Scheme -ne 'https' -or $uri.UserInfo -or $uri.Query -or $uri.Fragment) { throw 'Invalid collection URL.' }
    foreach ($name in 'Microsoft.VisualStudio.Services.Common.dll','Microsoft.TeamFoundation.Client.dll','Microsoft.TeamFoundation.VersionControl.Client.dll') {
        [void][Reflection.Assembly]::LoadFrom((Join-Path $adapter.SdkDirectory $name))
    }
    $secure=ConvertTo-SecureString ([IO.File]::ReadAllText($config.PatFile).Trim())
    try { $plain=[Net.NetworkCredential]::new('',$secure).Password } finally { $secure.Dispose() }
    $basic=[Microsoft.VisualStudio.Services.Common.VssBasicCredential]::new('',$plain)
    $credentials=[Microsoft.VisualStudio.Services.Common.VssCredentials]::new($null,$basic,[Microsoft.VisualStudio.Services.Common.CredentialPromptType]::DoNotPrompt)
    $connection=[Microsoft.TeamFoundation.Client.TfsTeamProjectCollection]::new($uri,$credentials)
    if ($adapter.MutexPrefix) {
        $sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
        $mutex=[Threading.Mutex]::new($false,([string]$adapter.MutexPrefix+$sid))
        while (-not $held) { try { $held=$mutex.WaitOne(250) } catch [Threading.AbandonedMutexException] { $held=$true } }
    }
    $connection.Authenticate()
    if ($connection.AuthorizedIdentity.UniqueName -ne $config.Account) { throw 'Authenticated identity differs from the configured account.' }
    $vc=$connection.GetService([Microsoft.TeamFoundation.VersionControl.Client.VersionControlServer])
    $changeset=$vc.GetChangeset([int]$request.ChangesetId,$false,$false)
    if ($request.Operation -eq 'comment-edit') {
        if ([string]$changeset.Comment -cne [string]$request.ExpectedComment) { throw 'The server comment changed since review. Reload it before saving.' }
        $replacement=[string]$request.Comment
        if ([string]::IsNullOrWhiteSpace($replacement) -or $replacement.Length -gt 32767) { throw 'Invalid replacement comment.' }
        $pattern='\[[A-Za-z][A-Za-z0-9_-]*:[A-Fa-f0-9-]{16,64}\]'
        $before=@([regex]::Matches([string]$changeset.Comment,$pattern)|ForEach-Object Value)
        $after=@([regex]::Matches($replacement,$pattern)|ForEach-Object Value)
        if (($before -join [char]0) -cne ($after -join [char]0)) { throw 'Receipt markers must remain exactly intact.' }
        # Re-fetch immediately before Update, and never retry the write automatically.
        $changeset=$vc.GetChangeset([int]$request.ChangesetId,$false,$false)
        if ([string]$changeset.Comment -cne [string]$request.ExpectedComment) { throw 'The server comment changed during preflight. Reload it.' }
        $changeset.Comment=$replacement
        $changeset.Update()
        $verified=$vc.GetChangeset([int]$request.ChangesetId,$false,$false)
        if ([string]$verified.Comment -cne $replacement) { throw 'Comment update could not be verified. Read this changeset before retrying.' }
        $changeset=$verified
    }
    [pscustomobject]@{ChangesetId=[int]$changeset.ChangesetId;Owner=[string]$changeset.Owner;Committer=[string]$changeset.Committer;Comment=[string]$changeset.Comment;Updated=($request.Operation -eq 'comment-edit');UpdateApiAvailable=($null -ne $changeset.PSObject.Methods['Update'])}
} catch {
    $message=$_.Exception.Message
    if ($plain) { $message=$message.Replace($plain,'[REDACTED]').Replace([Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes(':'+$plain)),'[REDACTED]') }
    throw $message
} finally {
    if ($connection) { $connection.Dispose() }
    if ($held) { $mutex.ReleaseMutex() }
    if ($mutex) { $mutex.Dispose() }
    $plain=$null
}
