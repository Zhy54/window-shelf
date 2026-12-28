param([string]$Product,[switch]$TimingOnly)
$ErrorActionPreference='Stop'
if (!$Product) { $Product=Join-Path $PSScriptRoot '..\bin\WindowShelf-1.1.4-beta.10.exe' }
$work=Join-Path $PSScriptRoot ('..\bin\paint-'+[guid]::NewGuid().ToString('N'))
New-Item -Path $work -ItemType Directory | Out-Null
$target=Join-Path $work ([Reflection.AssemblyName]::GetAssemblyName((Resolve-Path -LiteralPath $Product).Path).Name+'.exe')
Copy-Item -LiteralPath $Product -Destination $target
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$runner=Join-Path $work 'ShelfBetaChecks.exe'
& $compiler /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 /utf8output /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll ("/reference:"+$target) ("/out:"+$runner) (Join-Path $PSScriptRoot 'PaintCheck.cs')
if ($LASTEXITCODE -ne 0) {throw 'Compilation failed'}
$data=Join-Path $work 'fixtures'
if($TimingOnly){ & $runner $data 'timings' }else{ & $runner $data }
if ($LASTEXITCODE -ne 0) {throw 'Render checks failed'}
Write-Output (Join-Path $data 'paint.json')
