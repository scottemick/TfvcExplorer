[CmdletBinding()]
param([Parameter(Mandatory)][string]$BundlePath)
$ErrorActionPreference='Stop'
if(-not $IsMacOS){throw 'macOS signing tools are required.'}
$bundle=[IO.Path]::GetFullPath($BundlePath)
if(-not $bundle.EndsWith('.app') -or -not(Test-Path -LiteralPath (Join-Path $bundle 'Contents/Info.plist'))){throw 'Expected a complete .app bundle.'}
$native=@()
foreach($file in Get-ChildItem -LiteralPath $bundle -Recurse -File){
    $format=& /usr/bin/file --brief $file.FullName
    if($LASTEXITCODE -ne 0){throw 'Cannot identify a bundled file.'}
    if($format -match 'Mach-O'){$native+=$file.FullName}
}
if(-not $native.Count){throw 'No Mach-O code found in the app.'}
# Sign nested native code first, then bind the finished bundle and Info.plist.
# Ad-hoc signatures check integrity; they confer no publisher identity or notarization.
foreach($path in $native){
    & /usr/bin/codesign --force --sign - --timestamp=none $path
    if($LASTEXITCODE -ne 0){throw 'Native code signing failed.'}
}
& /usr/bin/codesign --force --sign - --timestamp=none --identifier io.github.scottemick.tfvc-explorer $bundle
if($LASTEXITCODE -ne 0){throw 'App bundle signing failed.'}
foreach($path in $native){
    & /usr/bin/codesign --verify --strict --verbose=2 $path
    if($LASTEXITCODE -ne 0){throw 'Native code signature verification failed.'}
}
& /usr/bin/codesign --verify --deep --strict --verbose=4 $bundle
if($LASTEXITCODE -ne 0){throw 'Complete bundle verification failed.'}
Write-Output "Verified ad-hoc app bundle and $($native.Count) native code files. Publisher signing and notarization are not configured."
