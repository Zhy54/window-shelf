param([string]$DotNet='dotnet',[string]$Feed,[string]$PackageCache)
$ErrorActionPreference='Stop'
& (Join-Path $PSScriptRoot 'build.ps1')
& (Join-Path $PSScriptRoot 'build-ui.ps1') -DotNet $DotNet -Feed $Feed -PackageCache $PackageCache
