param([string]$DotNet='dotnet',[string]$Feed,[string]$OutputDirectory=(Join-Path $PSScriptRoot 'bin\Settings'),[string]$PackageCache)
$ErrorActionPreference='Stop'
$root=Join-Path $PSScriptRoot 'bin\tools'
$env:DOTNET_CLI_HOME=$root
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'
$env:DOTNET_NOLOGO='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
$env:NUGET_PACKAGES=Join-Path $root 'packages'
if($PackageCache){$env:NUGET_PACKAGES=(Resolve-Path -LiteralPath $PackageCache).Path}
$env:NUGET_HTTP_CACHE_PATH=Join-Path $root 'http'
$env:NUGET_PLUGINS_CACHE_PATH=Join-Path $root 'plugins'
$env:NUGET_SCRATCH=Join-Path $root 'scratch'
$env:MSBUILDDISABLENODEREUSE='1'
$args1=@('publish',(Join-Path $PSScriptRoot 'Settings\Settings.csproj'),'-c','Release','-p:Platform=x64','-p:NuGetAudit=false','-p:UseSharedCompilation=false','-o',$OutputDirectory)
if($Feed) { $args1+=@('--source',(Resolve-Path -LiteralPath $Feed).Path) }
& $DotNet @args1
if($LASTEXITCODE -ne 0){throw "WinUI publish failed"}
$compiled=Join-Path $PSScriptRoot 'Settings\bin\x64\Release\net8.0-windows10.0.22621.0\win-x64'
foreach($asset in 'ShelfSettingsBeta114_10.pri','App.xbf','Shell.xbf') {
    Copy-Item -LiteralPath (Join-Path $compiled $asset) -Destination $OutputDirectory -Force
}
$makepri=Join-Path $env:NUGET_PACKAGES 'microsoft.windows.sdk.buildtools\10.0.26100.7175\bin\10.0.26100.0\x64\makepri.exe'
$dump=Join-Path $root 'resources.xml'
& $makepri dump /if (Join-Path $OutputDirectory 'ShelfSettingsBeta114_10.pri') /of $dump /o | Out-Null
if($LASTEXITCODE -ne 0){throw 'Resource dump failed'}
$index=Get-Content -LiteralPath $dump -Raw
foreach($entry in 'App.xbf','Shell.xbf','SettingsCard.xbf','SettingsExpander.xbf','Generic.xbf'){
    if(!$index.Contains($entry)){throw "Missing resource $entry"}
}
foreach($file in 'ShelfSettingsBeta114_10.exe','ShelfSettingsBeta114_10.dll','ShelfSettingsBeta114_10.pri','WindowShelf.ico','Microsoft.UI.Xaml.dll','coreclr.dll','CommunityToolkit.WinUI.Controls.SettingsControls.dll'){
    if(!(Test-Path -LiteralPath (Join-Path $OutputDirectory $file))){throw "Missing $file"}
}
