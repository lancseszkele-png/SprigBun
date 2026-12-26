[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$BinDir,
    [Parameter(Mandatory=$true)][string]$Destination
)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$BinDir=(Resolve-Path -LiteralPath $BinDir).Path
$Destination=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
[IO.Directory]::CreateDirectory($Destination) | Out-Null
$files=@('SprigBun.exe','Grove.exe','Grove.pck','LICENSE','NOTICE.md','README.zh-CN.md','README.md','GODOT-LICENSE.txt')
foreach($name in $files) {
    $item=Get-Item -LiteralPath (Join-Path $BinDir $name)
    if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or !$item.Length) {throw "Expected regular nonempty file $name"}
}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$flags=@('/nologo','/platform:x64','/optimize+','/codepage:65001','/target:winexe',
    "/win32icon:$PSScriptRoot\assets\Bun.ico","/win32manifest:$PSScriptRoot\windows\app.manifest",
    "/r:$fx\Microsoft.CSharp.dll","/r:$fx\System.Windows.Forms.dll","/r:$fx\System.IO.Compression.dll")
$stage=Join-Path $Destination ('.sprig-package-'+[Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($stage) | Out-Null
$zipName='SprigBun-2.0-win64.zip'
$setupName='SprigBun-2.0-Setup.exe'
$zip=Join-Path $stage $zipName
$setup=Join-Path $stage $setupName
$remove=Join-Path $stage 'Uninstall.exe'
$hashes=Join-Path $stage 'payload.sha256'
$sums=Join-Path $stage 'SHA256SUMS.txt'
try {
    $archive=[IO.Compression.ZipFile]::Open($zip,[IO.Compression.ZipArchiveMode]::Create)
    try {
        $manifest=foreach($name in $files) {
            $src=Join-Path $BinDir $name
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$src,$name,[IO.Compression.CompressionLevel]::Optimal) | Out-Null
            (Get-FileHash -LiteralPath $src -Algorithm SHA256).Hash
        }
    } finally { $archive.Dispose() }
    & "$fx\csc.exe" @flags '/define:UNINSTALL' "/out:$remove" "$PSScriptRoot\installer\Setup.cs"
    if($LASTEXITCODE){throw 'Could not compile uninstaller'}
    $manifest+=(Get-FileHash -LiteralPath $remove -Algorithm SHA256).Hash
    [IO.File]::WriteAllLines($hashes,[string[]]$manifest,[Text.Encoding]::ASCII)
    & "$fx\csc.exe" @flags "/resource:$zip,Bundle" "/resource:$remove,Remove" "/resource:$hashes,Hashes" "/out:$setup" "$PSScriptRoot\installer\Setup.cs"
    if($LASTEXITCODE){throw 'Could not compile installer'}
    # The check branch only uses an isolated temporary directory.
    $check=Start-Process -FilePath $setup -ArgumentList '--check' -PassThru -Wait -WindowStyle Hidden
    if($check.ExitCode -ne 0){throw "Installer payload or ownership test failed ($($check.ExitCode))"}
    $summary=foreach($artifact in $zip,$setup) {
        $digest=(Get-FileHash -LiteralPath $artifact -Algorithm SHA256).Hash.ToLowerInvariant()
        "$digest  $([IO.Path]::GetFileName($artifact))"
    }
    [IO.File]::WriteAllLines($sums,[string[]]$summary,[Text.Encoding]::ASCII)
    foreach($file in $zip,$setup,$sums) {
        $target=Join-Path $Destination ([IO.Path]::GetFileName($file))
        if (Test-Path -LiteralPath $target) {
            if ((Get-Item -LiteralPath $target -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {throw "Refusing link $target"}
            [IO.File]::Replace($file,$target,[System.Management.Automation.Language.NullString]::Value)
        } else { [IO.File]::Move($file,$target) }
    }
    $summary
} finally {
    foreach($temp in $remove,$hashes,$zip,$setup,$sums) {
        if (Test-Path -LiteralPath $temp -PathType Leaf) {Remove-Item -LiteralPath $temp -Force}
    }
    [IO.Directory]::Delete($stage)
}
