[CmdletBinding()]
param([string]$OutputFile)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if(-not $OutputFile){$version=([xml][IO.File]::ReadAllText((Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.Version;$OutputFile=Join-Path $root ('artifacts\TfvcExplorer-'+$version+'-source.zip')}
$output=[IO.Path]::GetFullPath($OutputFile)
if([IO.File]::Exists($output)){throw 'Output already exists. Choose a new archive path.'}
$null=[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($output))
Add-Type -AssemblyName System.IO.Compression
$top=@('README.md','LICENSE','THIRD-PARTY-NOTICES.md','DISTRIBUTION.md','RELEASE-NOTES.md','.gitignore','.gitattributes','global.json','NuGet.Config','Directory.Build.props','TfvcExplorer.sln')
$files=@($top|ForEach-Object {Join-Path $root $_})
foreach($folder in 'src','tests','examples','scripts','tools','.github'){
    $files+=@(Get-ChildItem -LiteralPath (Join-Path $root $folder) -Recurse -File|Where-Object {$_.FullName -notmatch '[\\/](bin|obj)[\\/]' -and $_.Name -ne 'local-profile.json'}|Select-Object -ExpandProperty FullName)
}
$stream=[IO.File]::Open($output,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
$zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
try{
    foreach($file in $files){
        $relative=$file.Substring($root.Length+1).Replace('\','/')
        if($relative -match '(?i)\.(dpapi|pfx|p12|key|snk|request\.json|plan\.json)$|local-profile\.json|unresolved-operation\.json'){throw 'Private runtime artifact refused.'}
        $entry=$zip.CreateEntry($relative,[IO.Compression.CompressionLevel]::Optimal)
        $input=[IO.File]::OpenRead($file); $target=$entry.Open()
        try{$input.CopyTo($target)}finally{$target.Dispose();$input.Dispose()}
    }
}finally{$zip.Dispose();$stream.Dispose()}
Get-Item -LiteralPath $output | Select-Object FullName,Length
