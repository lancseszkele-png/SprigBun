[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$BinDir)
$ErrorActionPreference="Stop"
$dest=Join-Path (Resolve-Path -LiteralPath $BinDir).Path 'LocalAI'
if(!(Test-Path -LiteralPath (Join-Path $BinDir 'SprigBun.exe'))){throw "Select a SprigBun executable folder"}
[IO.Directory]::CreateDirectory($dest) | Out-Null
function Get-PinnedAsset([string]$Name,[string]$URL,[string]$Hash){
 $path=Join-Path $dest $Name
 if(Test-Path -LiteralPath $path){
  if((Get-FileHash -LiteralPath $path).Hash -eq $Hash){return}
  throw "Existing file has a different digest: $Name"
 }
 $stage=$path+'.'+[guid]::NewGuid().ToString('N')+'.tmp'
 try{
  curl.exe -fSL --proto '=https' --proto-redir '=https' --retry 2 -o $stage $URL
  if($LASTEXITCODE -or (Get-FileHash -LiteralPath $stage).Hash -ne $Hash){throw "Download or verification failed: $Name"}
  [IO.File]::Move($stage,$path)
 }finally{if(Test-Path -LiteralPath $stage){Remove-Item -LiteralPath $stage -Force}}
}
$registry='https://registry.ollama.ai/v2/library/qwen2.5/blobs/sha256:'
$license='832dd9e00a68dd83b3c3fb9f5588dad7dcf337a0db50f7d9483f310cd292e92e'
$model='c5396e06af294bd101b30dce59131a76d2b773e76950acc870eda801d3ab0515'
Get-PinnedAsset 'Qwen-LICENSE' ($registry+$license) $license
Get-PinnedAsset 'llama-LICENSE' 'https://raw.githubusercontent.com/ggml-org/llama.cpp/b13721/LICENSE' '94f29bbed6a22c35b992c5c6ebf0e7c92f13b836b90f36f461c9cf2f0f1d010d'
Get-PinnedAsset 'llama.zip' 'https://github.com/ggml-org/llama.cpp/releases/download/b13721/llama-b13721-bin-win-cpu-x64.zip' '70a96c31253011ed1950834ecb530e59a69054539a57d09ac87f83ca1ceea9a4'
Get-PinnedAsset 'qwen.gguf' ($registry+$model) $model
Write-Output 'LocalAI is ready. Choose Qwen 0.5B in Settings.'
