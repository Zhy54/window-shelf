param([string]$Product)
$ErrorActionPreference='Stop'
if (!$Product) { $Product=Join-Path $PSScriptRoot '..\bin\WindowShelf.exe' }
$work=Join-Path $PSScriptRoot ('..\bin\group-close-'+[guid]::NewGuid().ToString('N'))
New-Item -Path $work -ItemType Directory | Out-Null
$target=Join-Path $work 'WindowShelf.exe'
Copy-Item -LiteralPath $Product -Destination $target
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$runner=Join-Path $work 'ShelfChecks.exe'
& $compiler /nologo /target:exe /platform:x64 /codepage:65001 /utf8output /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll ("/reference:"+$target) ("/out:"+$runner) (Join-Path $PSScriptRoot 'GroupCloseCheck.cs')
if ($LASTEXITCODE -ne 0) {throw 'Check compilation failed'}
& $runner (Join-Path $work 'fixtures')
if ($LASTEXITCODE -ne 0) {throw 'Checks failed'}
Write-Output (Join-Path $work 'fixtures\group-close.json')
