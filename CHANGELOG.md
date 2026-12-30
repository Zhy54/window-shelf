# Changelog

## v1.1.4 · 2026-12-30

- Hover over a folded or expanded group and click **×** to close its windows across all pages. Move off the button before releasing to cancel. A member’s × still closes just that window. Applications can prompt you to save.
- Keep edits while switching settings pages. Export saved settings or a draft, and handle external changes before applying.
- Reduce repeated layout work and keep the icon column steady while the tray opens or closes.
- Pair with [DeckZ 1.0.2.4](https://github.com/Zhy54/DeckZ/releases/tag/v1.0.2.4). Left-click Start for Home and right-click for the enabled Win+X tab. If that tab is disabled, the Windows menu remains available.
- Restore the sign-in and administrator options under **Desktop → Startup & Permissions** and the **Ctrl+Alt+F12** pause shortcut. The About page uses the original vector icon and shows just the version number.

**Upgrade** · Back up `%LOCALAPPDATA%\WindowShelf` and exit Window Shelf from the tray. Extract the full ZIP, including `Settings` and `Notices`, into the installation folder. If you have an earlier 1.1.4 package, replace it with this build. Check the sign-in options in **Settings → Desktop** and the path to DeckZ. Beta profiles remain separate.

## v1.1.3 · 2026-12-26

- Add a compact mode, per-display layouts and separate close-button positions. Reading and pinned views now share a total width.
- Page or scroll through windows, filter by display and search across displays. Group different apps, assign individual windows and exclude apps from grouping.
- Open Home or the enabled Win+X tab in [DeckZ 1.0.2.3](https://github.com/Zhy54/DeckZ/releases/tag/v1.0.2.3) from the Start button. Improve handling of OneDrive flyouts and Windows Search alongside the calendar.
- Move settings into a WinUI 3 window with a JSON editor, partial updates, import, export and an English settings guide.

Exit the old version and extract the full runtime ZIP, including Settings. Run as a standard user. Startup is managed with the included scripts. Check the executable path and turn off highest privileges on any existing login task.

## v1.1.2

- Dock on either edge, with an independent icon rail or over a matching vertical taskbar. Reserve space for maximized windows and choose which windows each display lists.
- Keep selected groups open, preview folded groups on hover, and restore a custom layout. Reading mode can show adjacent titles. Window counts, group accents and edge close targets have independent controls.
- Put a calendar, local tasks or matching background beside a vertical system tray when pinned with space reserved.
- Add Warm Paper, Graphite and two high-contrast themes, separate group colors, stricter color validation and an English language pack template.
- Reduce repeated layout work when switching settings pages. Read startup status in the background and keep the shelf in place during Snipaste capture.

## v1.1.0

- Open **Settings → Themes** to create, duplicate, rename, edit, or delete named palettes. Light and Night Mist Blue presets are included. Existing Appearance colors remain the default after upgrading.
- Pick a manual theme, follow the Windows app or system mode, or schedule light and dark themes on a daily timer. Windows app and system modes are separate choices. Daily schedules can cross midnight and are reevaluated on launch and after resume.

## v1.0.0

- The Start, Search, pin and menu buttons stay in the compact strip while the shelf expands.
- Select **⋯ → Settings** for colors, width, font, hover delays, button visibility and login startup. The Startup & Permissions tab includes an optional administrator mode.
- English and Simplified Chinese are built in. Use **Appearance → Interface language → Apply Appearance** to switch without restarting.
- The appearance panel scrolls independently of the Apply button so the bottom color setting stays reachable in a small window.

[简体中文](CHANGELOG.zh-CN.md)

## 0.1.2.4 — 2026-12-02

Fixed some known issues.

## 0.1.2.1 — 2026-11-23

Middle-click a window row to maximize it, even when it is minimized. Double-click the row with the left mouse button to minimize it. For an app with multiple windows, use the individual window rows in the second column.

A single left click on the foreground window minimizes it immediately. For a background or minimized window, Shelf waits for the Windows double-click interval before switching to or restoring it.

## 0.1.2 — 2026-11-21

- Opening or closing the hidden tray icons could briefly expose the native taskbar. Shelf now responds to foreground and stacking changes, keeping the tray flyout accessible.
- Hover over a multi-window app to see its windows in a second column. The icon rail stays in place and the compact list has one row per app.
- Windows Security, Calculator and Microsoft Store use their individual app identities and icons. Shelf retries late-loading window icons, including those used by MuMu.
- The executable, Shelf window and notification area use the new neutral-gray and mist-blue icon. The SVG source and nine-size Windows icon are included.

## 0.1.1 — 2026-11-18

- Fix the native taskbar covering Window Shelf after sign-in or a background taskbar raise.
- Repair actual stacking order without requiring taskbar focus; preserve foreground focus, geometry and higher flyouts.
- Add eight native-window regression checks, for 51 passing checks in the patch validation. Local user verification confirmed hover display recovered.
- Update English and Chinese upgrade instructions and validation notes. Existing settings and delayed sign-in tasks remain compatible.

## 0.1.0 — 2026-11-18

- First public preview for a left-side vertical Windows taskbar.
- Neutral gray / mist blue theme, preserving secondary-display tint.
- Stable hover expansion, grouped windows, inline aliases, drag sorting, normal close and foreground-click minimize.
- Existing-window transfer to another display, including minimized windows.
- Editable JSON settings, bilingual documentation and optional delayed sign-in task scripts.
