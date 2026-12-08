[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('win-x64','win-arm64','linux-x64','linux-arm64','osx-x64','osx-arm64')][string]$Runtime,
    [Parameter(Mandatory)][string]$PublishDirectory,
    [string]$OutputDirectory,
    [string]$NugetPackages,
    [string]$Commit
)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$version=([xml][IO.File]::ReadAllText((Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.Version
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Release packages require a stable three-part version.'}
$publish=[IO.Path]::GetFullPath($PublishDirectory)
if(-not $OutputDirectory){$OutputDirectory=Join-Path $root 'packages'}
$output=[IO.Path]::GetFullPath($OutputDirectory)
$null=[IO.Directory]::CreateDirectory($output)
if(-not $Commit){$Commit=(git -C $root rev-parse HEAD);if($LASTEXITCODE -ne 0){throw 'Cannot determine source commit.'}}
if($Commit -notmatch '^[a-f0-9]{40}$'){throw 'Expected a full source commit hash.'}
if(-not $NugetPackages){
    $cache=dotnet nuget locals global-packages --list
    if($LASTEXITCODE -ne 0){throw 'Cannot locate the NuGet cache.'}
    $NugetPackages=($cache -replace '^global-packages:\s*','').Trim()
}
$name="TfvcExplorer-$version-$Runtime"
$extension=if($Runtime.StartsWith('linux-')){'.tar.gz'}else{'.zip'}
$archive=Join-Path $output ($name+$extension)
if(Test-Path -LiteralPath $archive){throw 'Archive already exists; use a new output directory.'}
$stage=Join-Path $output ('_work/'+[Guid]::NewGuid().ToString('N'))
$package=Join-Path $stage $name
$null=[IO.Directory]::CreateDirectory($package)
$exe=if($Runtime.StartsWith('win-')){'TfvcExplorer.exe'}else{'TfvcExplorer'}
if(-not(Test-Path -LiteralPath (Join-Path $publish $exe))){throw 'Published executable is missing.'}
foreach($file in Get-ChildItem -LiteralPath $publish -Recurse -Force){
    if(($file.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $file.Name -match '(?i)^local-profile\.json$|^unresolved-operation\.json$|\.(dpapi|pfx|p12|key|snk|request\.json|plan\.json)$|^\.git$'){throw 'Private artifact or linked content refused.'}
}
$payload=$package
if($Runtime.StartsWith('osx-')){
    if(-not $IsMacOS){throw 'Create macOS bundles on a macOS host to preserve executable permissions.'}
    $bundle=Join-Path $package 'TFVC Explorer.app'
    $payload=Join-Path $bundle 'Contents/MacOS'
    $resources=Join-Path $bundle 'Contents/Resources'
    $null=[IO.Directory]::CreateDirectory($payload)
    $null=[IO.Directory]::CreateDirectory($resources)
    $iconset=Join-Path $stage 'AppIcon.iconset'
    $null=[IO.Directory]::CreateDirectory($iconset)
    foreach($size in 16,32,128,256,512){
        foreach($scale in 1,2){
            $suffix=if($scale -eq 2){'@2x'}else{''}
            $pixels=$size*$scale
            & sips -z $pixels $pixels (Join-Path $root 'src/Explorer.App/Assets/AppIcon-1024.png') --out (Join-Path $iconset ("icon_${size}x${size}${suffix}.png")) | Out-Null
            if($LASTEXITCODE -ne 0){throw 'Icon conversion failed.'}
        }
    }
    & iconutil -c icns $iconset -o (Join-Path $resources 'AppIcon.icns')
    if($LASTEXITCODE -ne 0){throw 'ICNS generation failed.'}
    @"
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleName</key><string>TFVC Explorer</string>
<key>CFBundleDisplayName</key><string>TFVC Explorer</string>
<key>CFBundleIdentifier</key><string>io.github.scottemick.tfvc-explorer</string>
<key>CFBundleExecutable</key><string>TfvcExplorer</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleVersion</key><string>$version</string>
<key>CFBundleShortVersionString</key><string>$version</string>
<key>CFBundleIconFile</key><string>AppIcon.icns</string>
<key>NSHighResolutionCapable</key><true/>
</dict></plist>
"@ | Set-Content -LiteralPath (Join-Path $bundle 'Contents/Info.plist') -Encoding utf8
}
Get-ChildItem -LiteralPath $publish | Where-Object {$_.Extension -ne '.pdb'} | Copy-Item -Destination $payload -Recurse -Force
$deps=Get-Content -LiteralPath (Join-Path $publish 'TfvcExplorer.deps.json') -Raw | ConvertFrom-Json
$runtimePack=@($deps.libraries.PSObject.Properties.Name | Where-Object {$_ -like "runtimepack.Microsoft.NETCore.App.Runtime.$Runtime/*"})
if($runtimePack.Count -ne 1){throw 'Cannot identify the exact bundled .NET runtime.'}
$runtimeDirectory=Join-Path $NugetPackages ($runtimePack[0].Substring('runtimepack.'.Length).ToLowerInvariant())
$runtimeVersion=$runtimePack[0].Split('/')[-1]
Copy-Item -LiteralPath (Join-Path $runtimeDirectory 'LICENSE.TXT') -Destination (Join-Path $payload 'LICENSE.txt')
Copy-Item -LiteralPath (Join-Path $runtimeDirectory 'THIRD-PARTY-NOTICES.TXT') -Destination (Join-Path $payload 'ThirdPartyNotices.txt')
foreach($document in 'LICENSE','THIRD-PARTY-NOTICES.md','DISTRIBUTION.md'){
    Copy-Item -LiteralPath (Join-Path $root $document) -Destination $package
}
# Retain the actual package notices, including upstream Skia/HarfBuzz terms.
$licenses=Join-Path $package 'THIRD-PARTY-LICENSES'
$null=[IO.Directory]::CreateDirectory($licenses)
$lock=Get-Content -LiteralPath (Join-Path $root 'src/Explorer.App/packages.lock.json') -Raw | ConvertFrom-Json
$mitBody=([IO.File]::ReadAllText((Join-Path $root 'LICENSE')) -split 'Permission is hereby granted',2)[1]
foreach($dependency in $lock.dependencies.'net10.0'.PSObject.Properties | Where-Object {$_.Value.type -ne 'Project'}){
    $id=$dependency.Name;$resolved=$dependency.Value.resolved
    $directory=Join-Path $NugetPackages ($id.ToLowerInvariant()+'/'+$resolved)
    $specFile=Get-ChildItem -LiteralPath $directory -Filter '*.nuspec' -File | Select-Object -First 1
    if(-not $specFile){throw "Missing restored license metadata for $id."}
    $metadata=([xml][IO.File]::ReadAllText($specFile.FullName)).package.metadata
    $destination=Join-Path $licenses ($id+'/'+$resolved)
    $null=[IO.Directory]::CreateDirectory($destination)
    $notices=@(Get-ChildItem -LiteralPath $directory -File | Where-Object {$_.Name -match '(?i)license|notice'})
    foreach($notice in $notices){Copy-Item -LiteralPath $notice.FullName -Destination $destination}
    if(-not($notices | Where-Object {$_.Name -match '(?i)license'})){
        if($metadata.license.InnerText -ne 'MIT' -or -not $metadata.copyright){throw "A license text requires review for $id."}
        "MIT License`n`n$($metadata.copyright)`n`nPermission is hereby granted$mitBody" | Set-Content -LiteralPath (Join-Path $destination 'LICENSE.txt') -Encoding utf8
    }
    "$id $resolved`nhttps://www.nuget.org/packages/$id/$resolved`n$($metadata.copyright)" | Set-Content -LiteralPath (Join-Path $destination 'PACKAGE.txt') -Encoding utf8
}
foreach($notice in 'LICENSE.txt','ThirdPartyNotices.txt'){
    if(-not(Test-Path -LiteralPath (Join-Path $payload $notice))){throw "The self-contained runtime notice $notice is missing."}
}
[ordered]@{Product='TFVC Explorer';Version=$version;Runtime=$Runtime;DotnetRuntime=$runtimeVersion;Commit=$Commit;SelfContained=$true;PublisherSigned=$false;AppleNotarized=$false;MacAdHocSigned=$Runtime.StartsWith('osx-')} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $package 'BUILD-INFO.json') -Encoding utf8
if($Runtime.StartsWith('win-')){
    Compress-Archive -LiteralPath $package -DestinationPath $archive -CompressionLevel Optimal
}elseif($Runtime.StartsWith('linux-')){
    if(-not $IsLinux){throw 'Create Linux archives on a Linux host.'}
    & chmod +x (Join-Path $payload $exe)
    if($LASTEXITCODE -ne 0){throw 'Cannot set executable permission.'}
    & tar -czf $archive -C $stage $name
    if($LASTEXITCODE -ne 0){throw 'Linux archive creation failed.'}
}else{
    & chmod +x (Join-Path $payload $exe)
    if($LASTEXITCODE -ne 0){throw 'Cannot set executable permission.'}
    & plutil -lint (Join-Path $bundle 'Contents/Info.plist')
    if($LASTEXITCODE -ne 0){throw 'Invalid app bundle metadata.'}
    & (Join-Path $PSScriptRoot 'SignMacBundle.ps1') -BundlePath $bundle
    & ditto -c -k --sequesterRsrc --keepParent $package $archive
    if($LASTEXITCODE -ne 0){throw 'macOS archive creation failed.'}
    # Verify the extracted bytes, as well as the bundle before archiving.
    $roundtrip=Join-Path $stage 'roundtrip'
    & ditto -x -k $archive $roundtrip
    if($LASTEXITCODE -ne 0){throw 'macOS archive extraction failed.'}
    $extracted=Join-Path $roundtrip ($name+'/TFVC Explorer.app')
    & codesign --verify --deep --strict --verbose=4 $extracted
    if($LASTEXITCODE -ne 0){throw 'The archived bundle failed signature verification.'}
    $architecture=(& uname -m).Trim()
    $expected=if($Runtime -eq 'osx-arm64'){'arm64'}else{'x86_64'}
    if($architecture -ne $expected){throw 'Validate the Mac package on its native CPU runner.'}
    $reportedVersion=& (Join-Path $extracted 'Contents/MacOS/TfvcExplorer') --version
    if($LASTEXITCODE -ne 0 -or $reportedVersion.Trim() -ne $version){throw 'The extracted native apphost version check failed.'}
}
Get-Item -LiteralPath $archive | Select-Object Name,Length
