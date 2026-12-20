param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'bin'))
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '.NET Framework x64 compiler was not found.' }
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$src = Join-Path $PSScriptRoot 'src'
$compilerArgs = @('/nologo','/target:winexe','/platform:x64','/optimize+','/utf8output',
    '/reference:System.dll','/reference:System.Core.dll','/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll','/reference:System.Web.Extensions.dll','/reference:Microsoft.CSharp.dll',
    ('/win32manifest:' + (Join-Path $src 'app.manifest')),
    ('/win32icon:' + (Join-Path $src 'WindowShelf.ico')),
    ('/resource:' + (Join-Path $src 'WindowShelf.ico') + ',WindowShelf.WindowShelf.ico'),
    ('/resource:' + (Join-Path $PSScriptRoot 'LICENSE') + ',WindowShelf.LICENSE'),
    ('/resource:' + (Join-Path $src 'languages/en.json') + ',WindowShelf.languages.en.json'),
    ('/resource:' + (Join-Path $src 'languages/zh-CN.json') + ',WindowShelf.languages.zh-CN.json'),
    ('/out:' + (Join-Path $OutputDirectory 'WindowShelf.exe')),
    (Join-Path $src 'WindowShelf.cs'), (Join-Path $src 'AppSettings.cs'), (Join-Path $src 'ShelfLanguage.cs'),
    (Join-Path $src 'ShelfSettingsForm.cs'), (Join-Path $src 'ShelfThemeSettings.cs'), (Join-Path $src 'ShelfThemes.cs'), (Join-Path $src 'ShelfThemeTests.cs'), (Join-Path $src 'ShelfStartup.cs'),
    (Join-Path $src 'SideOptions.cs'), (Join-Path $src 'SideLayout.cs'), (Join-Path $src 'SideDisplays.cs'), (Join-Path $src 'SideTests.cs'), (Join-Path $src 'TraySpace.cs'))
& $compiler @compilerArgs
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Output (Join-Path $OutputDirectory 'WindowShelf.exe')
