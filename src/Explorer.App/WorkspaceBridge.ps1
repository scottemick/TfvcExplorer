# SE 12-07-26 Adapter to the reviewed public module. It contains no SDK mutations.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$RequestFile)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$WarningPreference='SilentlyContinue'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
try {
    if ([IntPtr]::Size -ne 4 -or $PSVersionTable.PSEdition -ne 'Desktop') { throw 'Use x86 Windows PowerShell.' }
    $envelope=[IO.File]::ReadAllText($RequestFile)|ConvertFrom-Json
    $r=$envelope.Request
    $adapter=$envelope.Adapter
    if ($env:COMPUTERNAME -ne $adapter.ComputerName) { throw 'Run on the configured workspace host.' }
    Import-Module $adapter.ModulePath -ArgumentList $adapter.ConnectionName -ErrorAction Stop
    $common=@{Connection=[string]$adapter.ConnectionName;ErrorAction='Stop'}
    $result = switch ($r.Operation) {
        {$_ -in 'comment-read','comment-edit'} { & (Join-Path $PSScriptRoot 'ChangesetComment.ps1') -Envelope $envelope }
        'status' { Get-TfvcStatus -Path $r.Path @common }
        'pending' { @(Get-TfvcPendingChange -Path $r.Path @common) }
        'checkout' { Invoke-TfvcCheckout -Path ([string[]]$r.Paths) -Confirm:$false @common }
        'undo' { Undo-TfvcCheckout -Path $r.Path -Confirm:$false @common }
        'add' {
            $argsAdd=@{Path=[string[]]$r.Paths;Preview=[bool]$r.Preview;Confirm=$false}
            if ($r.ExpectedServerPaths) { $argsAdd.ExpectedServerPath=[string[]]$r.ExpectedServerPaths }
            Add-TfvcItem @argsAdd @common
        }
        'get' { Update-TfvcWorkspace -Path $r.Path -Preview:([bool]$r.Preview) -Confirm:$false @common }
        'plan' {
            $planArgs=@{Path=[string[]]$r.Paths;Comment=[string]$r.Comment;Confirm=$false}
            if ($r.ScopeReviewPath) { $planArgs.ScopeReviewPath=[string]$r.ScopeReviewPath }
            New-TfvcCheckinPlan @planArgs @common
        }
        'preview-plan' { Submit-TfvcChange -PlanFile $r.PlanFile -Preview -Confirm:$false @common }
        'submit' { Submit-TfvcChange -PlanFile $r.PlanFile -ScopeReviewPath $r.ScopeReviewPath -Confirm:$false @common }
        default { throw 'Unsupported Explorer operation.' }
    }
    if ($null -eq $result) { $result=@() }
    ConvertTo-Json -InputObject $result -Depth 30 -Compress | ForEach-Object { [Console]::Out.WriteLine($_) }
    exit 0
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}
