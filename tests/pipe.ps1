param([Parameter(Mandatory=$true)][string]$DotNet,[string]$Feed,[string]$Product,[string]$PackageCache)
$ErrorActionPreference='Stop'
if(!$Product){$Product=Join-Path $PSScriptRoot '..\bin\WindowShelf-1.1.4-beta.10.exe'}
$work=Join-Path $PSScriptRoot ('..\bin\pipe-'+[guid]::NewGuid().ToString('N'))
New-Item -Path $work -ItemType Directory|Out-Null
$root=Join-Path $PSScriptRoot '..\bin\tools'
$env:DOTNET_CLI_HOME=$root
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'
$env:DOTNET_NOLOGO='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
$env:NUGET_PACKAGES=Join-Path $root 'packages'
if($PackageCache){$env:NUGET_PACKAGES=(Resolve-Path -LiteralPath $PackageCache).Path}
$env:NUGET_HTTP_CACHE_PATH=Join-Path $root 'http'
$env:MSBUILDDISABLENODEREUSE='1'
$publish=@('publish',(Join-Path $PSScriptRoot 'PipePeer\Peer.csproj'),'-c','Release','-p:NuGetAudit=false','-p:UseSharedCompilation=false','-o',(Join-Path $work 'peer'))
if($Feed){$publish+=@('--source',(Resolve-Path -LiteralPath $Feed).Path)}
& $DotNet @publish
if($LASTEXITCODE){throw "Peer build failed"}
$target=Join-Path $work 'WindowShelf-1.1.4-beta.10.exe'
Copy-Item -LiteralPath $Product -Destination $target
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$runner=Join-Path $work 'ShelfBetaChecks.exe'
& $compiler /nologo /target:exe /platform:x64 /codepage:65001 /utf8output /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll ("/reference:"+$target) ("/out:"+$runner) (Join-Path $PSScriptRoot 'PipeOwner.cs')
if($LASTEXITCODE){throw 'Owner build failed'}
& $runner (Join-Path $work 'peer\Peer.exe')
if($LASTEXITCODE){throw 'Pipe test failed'}
$results=Join-Path $work 'peer\peer.json'
Write-Output $results
(Get-Content $results -Raw|ConvertFrom-Json).passed
