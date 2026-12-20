# Validation

## v1.1.2

On a Windows 11 x64 test system with two displays, the release build passed 257 assertions with no skipped checks. This includes restoring custom groups from disk, hit testing a folded preview, independent scrolling, left and right layouts, reading mode, settings in both languages, calendar navigation, task storage and dual-display moves. The count depends on the display setup.

Run the following from a writable source directory on a test desktop. It opens test windows on attached screens and writes fixtures under `test-results`. The command does not register a sign-in task.

```powershell
.\build.ps1
$argsList = '--selftest test-results\selftest.json --settings-ui-test --theme-test --side-test --monitor-test --gesture-test --display-test'
$process = Start-Process -FilePath .\bin\WindowShelf.exe -ArgumentList $argsList -Wait -PassThru
$result = Get-Content -Raw -Encoding UTF8 .\test-results\selftest.json | ConvertFrom-Json
if ($process.ExitCode -ne 0 -or !$result.passed) { throw $result.error }
$result.tests
```

Isolated runs do not establish compatibility with every foreground application, mixed scaling, startup, sleep, or native flyout. Snipaste handling has automated coverage and was also tried interactively on a prerelease build. A reported brief width change when switching to Calendar could not be reproduced.

## v1.1.0

The isolated-desktop suite covers repeated taskbar raises, dual-monitor moves, gestures, theme selection and editing, legacy colors, bilingual settings, overnight schedule boundaries and palette painting. Windows mode changes and an elapsed sleep interval are simulated. Live Explorer stacking and foreground activation require validation on the interactive desktop.

## v0.1.2.4

The build passed 69 regression checks. A temporary window verified outside-click delivery and automatic collapse for both the row menu and the header menu.

## v0.1.2.1

The self-test passed 69 checks with `--monitor-test --gesture-test`. A temporary window on the installed build also verified middle-click maximization, double-click minimization that persisted after the double-click interval, and single-click restoration.

## v0.1.2

The x64 release build passed 62 layout, stacking and dual-monitor checks. The 16-pixel notification icon and 32-pixel executable icon matched their design frames pixel for pixel. In one open-and-close cycle on the installed build, the native taskbar did not cover the sampled Shelf point in 1,255 observations. The measurements sampled window order rather than individual display frames.

## v0.1.1 regression

The installed patch binary passed 51 checks: the original 43 interaction/layout checks and eight native-window stacking checks. Small non-activating fixtures reproduce a taskbar rising while it is not foreground, then verify overlay recovery, higher-flyout preservation, unchanged focus and geometry, an unchanged already-correct order, and recovery after another taskbar raise.

The local desktop stacking order and composite screenshot confirmed the original failure. After deployment, the user confirmed hover expansion was fully visible again. These desktop captures remain local and are not included in this repository or release. The repaired binary has not yet been observed through another full sign-out/reboot cycle. The two-monitor transfer results below come from v0.1.0; that feature was unchanged in this patch.

This is a locally tested preview, not a claim of compatibility with every Windows application.

- Internal regression checks cover inline aliases, cancel/reset, title updates, group/window sorting, collapse state, persistence, stable icon coordinates across hover, stable scroll offsets, fixed row sizes and compact-mode close hit testing.
- Two-monitor fixtures passed ordinary, minimized and maximized relocation. The minimized fixture stayed minimized during transfer and was restored only after its destination monitor was set.
- The native tray boundary and overlay geometry were inspected on a 92-pixel-wide left vertical taskbar with two 2560×1440 displays, one above the other.
- Real Windows focus tests may be rejected by foreground-activation rules. The internal branch tests are not proof that all apps can be activated.
- Whole-application UI automation was not completed; the external automation integration did not permit access to this newly built app. Internal input-path tests and practical local use are separate evidence.
- Mixed DPI, elevated windows, unusual host processes, all system menus, auto-hide, all full-screen modes and more than two displays remain incomplete coverage.

The README examples use the built application with synthetic windows. The older illustrations were drawn by `tools/render_preview.py`.

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /codepage:65001 /out:bin\RenderExamples.exe tools\RenderExamples.cs
.\bin\RenderExamples.exe .\bin\WindowShelf.exe .\docs\images
```
