param([string]$OutDir="$PSScriptRoot\dist",[string]$Godot,[string]$Template,[switch]$Tests,[switch]$OnlyHost)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force $OutDir | Out-Null
$OutDir=(Resolve-Path $OutDir).Path
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$meta="$env:windir\System32\WinMetadata"
$refs=@('WindowsBase','PresentationCore','PresentationFramework','System.Xaml','System.Speech')|ForEach-Object {if(Test-Path "$fx\WPF\$_.dll"){"/r:$fx\WPF\$_.dll"}else{"/r:$fx\$_.dll"}}
$refs+=@('System.Runtime','System.Runtime.WindowsRuntime','System.Runtime.InteropServices.WindowsRuntime','System.Net.Http','System.Web.Extensions','Microsoft.CSharp','System.Windows.Forms','System.Drawing','System.IO.Compression','System.IO.Compression.FileSystem')|ForEach-Object {"/r:$fx\$_.dll"}
$refs+=@('Foundation','Media','Storage','System','ApplicationModel','Graphics')|ForEach-Object {"/r:$meta\Windows.$_.winmd"}
$flags=@('/nologo','/platform:x64','/optimize+','/codepage:65001')
if ($Tests){
 & "$fx\csc.exe" @flags @refs /main:Sprig.Test "/out:$OutDir\Tests.exe" windows\*.cs ui\*.cs tests\*.cs
 if ($LASTEXITCODE){throw "Compiler failed"}
 & "$OutDir\Tests.exe"
 if ($LASTEXITCODE){throw "Tests failed"}
 return
}
& "$fx\csc.exe" @flags @refs /target:winexe /resource:assets\Logo.png,Logo /win32manifest:windows\app.manifest /win32icon:assets\Bun.ico "/out:$OutDir\SprigBun.exe" windows\*.cs ui\*.cs
if ($LASTEXITCODE){throw "Compiler failed"}
if ($OnlyHost){return}
if (!(Test-Path $Template) -or !(Test-Path $Godot)){throw "Specify Godot and Template"}
& $Godot --headless --path game --import
if($LASTEXITCODE){throw "Import failed"}
& $Godot --headless --path game --export-pack Windows "$OutDir\Grove.pck"
if($LASTEXITCODE){throw "Export failed"}
Copy-Item -LiteralPath $Template -Destination "$OutDir\Grove.exe"
Copy-Item LICENSE,GODOT-LICENSE.txt,NOTICE.md,README.zh-CN.md,README.md -Destination $OutDir

