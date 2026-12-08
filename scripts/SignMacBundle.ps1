[CmdletBinding()]
param([Parameter(Mandatory)][string]$BundlePath)
$ErrorActionPreference='Stop'
if(-not $IsMacOS){throw 'macOS signing tools are required.'}
$bundle=[IO.Path]::GetFullPath($BundlePath)
if(-not $bundle.EndsWith('.app') -or -not(Test-Path -LiteralPath (Join-Path $bundle 'Contents/Info.plist'))){throw 'Expected a complete .app bundle.'}
$payload=Join-Path $bundle 'Contents/MacOS'
$main=Join-Path $payload 'TfvcExplorer'
$nested=@(Get-ChildItem -LiteralPath $payload -Recurse -File | Where-Object {$_.FullName -ne $main})
if(-not(Test-Path -LiteralPath $main)){throw 'The apphost is missing.'}
# Sign all files in the .NET code directory, including managed assemblies.
# macOS treats these as nested code. Sign the apphost via the bundle last.
# Ad-hoc signatures check integrity; they confer no publisher identity or notarization.
foreach($file in $nested){
    & /usr/bin/codesign --force --sign - --timestamp=none $file.FullName
    if($LASTEXITCODE -ne 0){throw ('Nested code signing failed: '+$file.Name)}
}
& /usr/bin/codesign --force --sign - --timestamp=none --identifier io.github.scottemick.tfvc-explorer $bundle
if($LASTEXITCODE -ne 0){throw 'App bundle signing failed.'}
foreach($file in $nested){
    & /usr/bin/codesign --verify --strict --verbose=2 $file.FullName
    if($LASTEXITCODE -ne 0){throw ('Nested code signature verification failed: '+$file.Name)}
}
& /usr/bin/codesign --verify --deep --strict --verbose=4 $bundle
if($LASTEXITCODE -ne 0){throw 'Complete bundle verification failed.'}
Write-Output "Verified ad-hoc app bundle and $($nested.Count) nested files. Publisher signing and notarization are not configured."
