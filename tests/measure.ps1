param([string]$Product)
$ErrorActionPreference='Stop'
if(!$Product){$Product=Join-Path $PSScriptRoot '..\bin\WindowShelf-1.1.4-beta.10.exe'}
$work=Join-Path $PSScriptRoot ('..\bin\layout-'+[guid]::NewGuid().ToString('N'))
New-Item -Path $work -ItemType Directory | Out-Null
$target=Join-Path $work 'WindowShelf-1.1.4-beta.10.exe'
Copy-Item -LiteralPath $Product -Destination $target
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '..\LICENSE') -Destination $work
$net=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$runner=Join-Path $work 'ShelfBetaChecks.exe'
& (Join-Path $net 'csc.exe') /nologo /target:exe /platform:x64 /codepage:65001 /utf8output /reference:System.Web.Extensions.dll ("/reference:"+$net+"\WPF\WindowsBase.dll") ("/reference:"+$net+"\WPF\PresentationCore.dll") ("/reference:"+$target) ("/out:"+$runner) (Join-Path $PSScriptRoot 'Measure.cs')
if($LASTEXITCODE){throw 'Measurement build failed'}
& $runner $work (Join-Path $work 'layout.json')
if($LASTEXITCODE){throw 'Measurements failed'}
Write-Output (Join-Path $work 'layout.json')
