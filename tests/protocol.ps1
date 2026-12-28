param([Parameter(Mandatory=$true)][string]$DeckSource,
    [Parameter(Mandatory=$true)][string]$Compiler,
    [string]$Product,[string]$Launcher)
$ErrorActionPreference='Stop'
if (!$Product) { $Product=Join-Path $PSScriptRoot '..\bin\WindowShelf-1.1.4-beta.10.exe' }
$work=Join-Path $PSScriptRoot ('..\bin\protocol-'+[guid]::NewGuid().ToString('N'))
New-Item -Path $work -ItemType Directory | Out-Null
$target=Join-Path $work 'WindowShelf-1.1.4-beta.10.exe'
Copy-Item -LiteralPath $Product -Destination $target
$lib=Join-Path $DeckSource 'DeckZ\Classes'
$check=Join-Path $lib 'WinXAvailability.cs'
$commands=Join-Path $lib 'LaunchRequest.cs'
$code=[IO.File]::ReadAllText((Resolve-Path -LiteralPath $commands).Path)
$parse=$code.IndexOf('internal enum LaunchRequest')
$end=$code.IndexOf('internal static bool OrdinaryUser()')
$queue=$code.IndexOf('internal sealed class LaunchQueue')
if($parse -lt 0 -or $end -lt $parse -or $queue -lt $end){throw 'Check the new DeckZ parser before proceeding.'}
$fragment=Join-Path $work 'Receiver.cs'
[IO.File]::WriteAllText($fragment,('using System; namespace DeckZ.Classes {'+$code.Substring($parse,$end-$parse)+'}'+$code.Substring($queue)+[Environment]::NewLine+'}'))
$runner=Join-Path $work 'ShelfBetaChecks.exe'
$options=@()
if ($Compiler.EndsWith('.dll')) {
    $net=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $dotnet=Join-Path (Split-Path -Parent $Compiler) '..\..\..\..\dotnet.exe'
    $options=@($Compiler,'/nostdlib',"/lib:$net",'/reference:mscorlib.dll','/reference:System.dll','/reference:System.Core.dll')
    $Compiler=(Resolve-Path $dotnet).Path
}
& $Compiler @options /nologo /langversion:9.0 /target:exe /platform:x64 /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Xml.dll /reference:System.Runtime.Serialization.dll /reference:System.Web.Extensions.dll ("/reference:"+$target) ("/out:"+$runner) (Join-Path $PSScriptRoot 'CrossCheck.cs') $check $fragment
if ($LASTEXITCODE -ne 0) {throw 'Cross-check compilation failed'}
$fixtures=Join-Path $work 'fixtures'
if ($Launcher) { & $runner $fixtures (Resolve-Path -LiteralPath $Launcher).Path }
else { & $runner $fixtures }
if ($LASTEXITCODE -ne 0) {throw 'Cross-check failed'}
Write-Output (Join-Path $work 'fixtures\interop.json')
