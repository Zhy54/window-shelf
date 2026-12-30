<img src="docs/images/WindowShelf.svg" width="48" alt="">

# Window Shelf

**English** · [简体中文](README.zh-CN.md) · [Download for Windows x64](https://github.com/Zhy54/window-shelf/releases/latest) · [Changelog](CHANGELOG.md)

Window Shelf puts your open windows in a vertical list on either side of the screen. Keep two working documents in view, fold a busy app into a single row, and point at its icon to pick a window without rearranging the list.

| Keep notes open | Peek inside Folders | Search across screens |
| --- | --- | --- |
| ![Two notes stay visible while three folder windows share a row](docs/images/shelf-pinned-en.png) | ![Hovering over Folders reveals Documents, Downloads and Trip photos in the title area](docs/images/shelf-peek-en.png) | ![Searching for trip in the bottom bar finds Trip photos, Trip checklist and Trip budget across both screens](docs/images/shelf-search-en.png) |

Type **trip** in the bottom bar to search every screen. The results include **Trip budget**, a spreadsheet open on the other display. Clear the search to return to the previous scope.

These examples use sample titles and letter icons. On your desktop, Window Shelf uses the applications’ own icons.

We recommend pairing Window Shelf with [DeckZ 1.0.2.4](https://github.com/Zhy54/DeckZ) to launch apps from Home with a left-click on Start, open the enabled Win+X tab with a right-click and switch between running windows on the shelf.

## Get started

1. On Windows 11 x64, download the [runtime ZIP](https://github.com/Zhy54/window-shelf/releases/download/v1.1.4/WindowShelf-v1.1.4-win-x64.zip). Exit the old version, extract everything and keep the `Settings` folder. Run `WindowShelf.exe`. The unsigned app requires .NET Framework 4.8. The settings window includes its .NET and Windows App SDK runtimes.
2. Dock the rail on either edge or over the app area of a vertical taskbar on that side. Horizontal taskbars work too. Windhawk is optional. Choose **⋯ → Settings** or right-click the tray icon.
3. Click the tray icon or press **Ctrl+Alt+F12** to pause or resume. If the shortcut is unavailable, use the tray menu. Right-click the icon for the menu or to exit.

## Browse and find windows

- **Pinned and Hover**. Pin the wide list and click groups to fold or expand them. Hover over a folded group to preview its members. Expand all, fold all or restore your custom selection. Hover mode expands the rail on entry and folds it on exit.
- **Compact and Reading**. Keep icons visible and click a group to pick a member, or preview the current title with 0, 2, 4 or 6 nearby titles. Expanded width includes the icons. Each mode can place × on the left, on the right or between icon and title.
- **Navigation**. Page through windows or scroll continuously by 0.1 to 10 pages per wheel step. Select this display, all displays or a specific display in the footer. Search covers running windows across all displays. Clear it to restore the filter.
- **Groups**. Start with the Office preset, pick apps, enter executable names or leave rules empty for manual assignments. Choose an avatar and exclude apps as needed. Right-click a window to assign it temporarily or restore automatic grouping. Assignments expire when the window closes or the shelf exits. Dissolving a group keeps its windows open. Adjust counts, backgrounds and accent lines independently.

## Work with windows

| Action | Result |
| --- | --- |
| Left-click a window | Activate it, restore it if minimized, or minimize it if already in front. |
| Double-click the same row / middle-click | Minimize / maximize. |
| Point at a window and click **×** | Request a normal close. The app can ask to save or hide in its tray. **Edge close buttons on hover** brings the target to the outer edge in compact mode. |
| Point at a group heading and click **×** | Request closure of all members, including those on other pages, whether folded or expanded. Move off × before releasing to cancel. A member’s × closes only that window. |
| Right-click a group | Rename it, expand or fold it, or request closure of all its windows. Check the count before closing the group. |
| Drag | Move an application in the list or reorder windows within the same group. |
| Right-click → Rename | Give the row a local alias. Enter saves, Esc cancels, and clearing the name restores the live title. The underlying file and window title stay unchanged. |
| Right-click → Show on Other Display | Move the existing window. Choose a destination when there are several. |

## Set up displays and the tray area

Each display can show **All windows**, **This display only**, or **Off**. Initially only the primary display is enabled and lists all windows. A secondary-display row has a separate background color. A split tint indicates a group spanning the primary and another display.

**Reserve space for maximized windows** sets aside the compact rail width when unpinned and the expanded width when pinned. A temporary hover expansion can cover content. The standalone width setting applies when the shelf is independent of the taskbar.

With a **vertical taskbar on the same edge**, pin the shelf, enable reservation and choose **Reserved area beside tray**. The shelf must extend beyond the tray. Small spaces fall back to the sidebar color.

- **Match sidebar** fills the gap without covering notification icons.
- **Calendar** uses arrows or the wheel to change months. Click the month heading to return to today.
- **Local tasks** lets you add with **+**, check off an item, or click its text to edit or delete it. Scroll or use the page controls to see more. Tasks are local and shared by shelves using the same data directory.

## Desktop and DeckZ

Start opens Windows Start by default. Right-click for the Windows Win+X menu. In **Settings → Desktop**, select the outer `DeckZ.exe` beside the empty `deckz-show-v2.flag` on a fixed local drive. Choose each action separately and apply. A disabled Win+X tab or a definite launch failure falls back to Windows. The magnifier opens Windows Search, which can stay alongside the calendar.

## Appearance, themes and settings files

- Choose English, Simplified Chinese or a [language pack](localization/README.md). Adjust fonts, icons, widths, hover timing and colors. Create, copy, rename and delete themes. Switch manually, follow the Windows app or system mode, or set a schedule.
- **Apply changes** saves the draft across pages. Save groups separately. Reload discards pending edits. Back up `%LOCALAPPDATA%\WindowShelf` before upgrading.
- **Settings File** lets you edit, import and export JSON. Read the [settings guide](src/settinghelp.md) or ask an AI for just the fields to change. Try `{"ExpandedWidth":360}` in **Paste changes**, review and apply. Per-display overrides take precedence. Export saves the last applied settings by default. Choose Export draft to include pending edits. Both exclude groups and local tasks. Check paths before sharing.

## Startup and building from source

In **Settings → Desktop → Startup & Permissions**, turn on **Start when I sign in to Windows**. To manage elevated windows, select **Start as administrator**, then choose **Apply Startup Settings**. Approve the Windows prompt if asked. The task uses a 30-second delay by default. The new permissions take effect at the next sign-in. To use them immediately, exit from the tray and run Window Shelf as administrator. DeckZ still opens with standard permissions.

Alternatively, use the [registration script](tools/Register-StartupTask.ps1) with `-ExecutablePath` pointing to the outer `WindowShelf.exe`. For administrator mode, add `-Highest` from an elevated terminal. The [unregistration script](tools/Unregister-StartupTask.ps1) removes the task.

Run `.\build-all.ps1` on Windows x64 with .NET 8 SDK and .NET Framework 4.8. Both components go into `bin`. Run `.\tests\check.ps1`, `.\tests\measure.ps1` and `.\tests\pipe.ps1 -DotNet dotnet` for headless checks.

Independent project, unaffiliated with Microsoft or Windhawk.

**Window Shelf** → [Side Taskbar](https://github.com/Zhy54/Side.Taskbar)
