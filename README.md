<img src="docs/images/WindowShelf.svg" width="48" alt="">

# Window Shelf

**English** · [简体中文](README.zh-CN.md) · [Download for Windows x64](https://github.com/Zhy54/window-shelf/releases/latest) · [Changelog](CHANGELOG.md)

Window Shelf puts your open windows in a vertical list on either side of the screen. Keep two working documents in view, fold a busy app into a single row, and point at its icon to pick a window without rearranging the list.

| Pin the windows you use | Peek inside a folded group |
| --- | --- |
| ![Two Notes windows stay visible while three Folders windows share one row](docs/images/pinned-en.png) | ![Hovering over Folders shows its three windows over the title area](docs/images/hover-en.png) |

The app rendered these examples with sample titles and letter icons. On your desktop it uses the applications’ own icons.

## Get started

1. On **Windows 11 x64 with .NET Framework 4.8**, download the file ending in `-win-x64.zip` from [Releases](https://github.com/Zhy54/window-shelf/releases/latest). Extract it to a folder you plan to keep, then run `WindowShelf.exe`. The executable is unsigned.
2. Look for the icon strip along the **left edge of your primary display**. Point at an icon to see titles. Use the pin button to keep the list open.
3. Open **⋯ → Settings → Sidebar** to choose the right edge, reserve space for maximized windows, or choose which displays show a shelf. Select **Apply sidebar settings**.
4. To get back to the original taskbar, press **Ctrl+Alt+F12** if available, or click the Window Shelf notification icon to pause. Repeat to resume. Right-click that icon for settings and exit, even if every shelf is off.

A standard horizontal taskbar works. Window Shelf then draws an independent rail alongside your desktop. If a vertical taskbar is already on the chosen edge, the shelf uses its width and covers its application area above the tray. Windows still manages the taskbar, Start, Search and notifications. Window Shelf does not rotate the taskbar or require Windhawk.

## Choose how much to show

| Goal | What to do |
| --- | --- |
| Keep the screen clear | Unpin the shelf. Hover to expand it and move away to return to icons. Adjust the delays in **Appearance**. |
| Read long titles | Turn on **Show titles on hover when unpinned**. Choose 0, 2, 4 or 6 adjacent titles in total. Move across to a title to use its close button. |
| Keep selected groups open | Pin the shelf and click a group icon or heading. Click again to fold it. Point at a folded group to preview its members. The preview scrolls independently when needed. |
| Start from a preset | Choose **Expand All and Pin** or **Collapse All** in **⋯**. Clicking a group while pinned starts a new custom layout from that preset. To recall your previous layout instead, choose **Custom** directly. |
| Spot groups quickly | Show or hide the count badge independently of the multi-window indicator. Pick a tint, a colored edge, both or neither. Adjust their colors in **Appearance** or **Themes**. |

Custom choices follow the application group. If only one window remains, it gets an ordinary row. When more windows return, the saved choice applies again. The list scrolls instead of shrinking icons.

## Work with windows

| Action | Result |
| --- | --- |
| Left-click a window | Activate it, restore it if minimized, or minimize it if already in front. |
| Double-click the same row / middle-click | Minimize / maximize. |
| Point at a window and click **×** | Request a normal close. The app can ask to save or hide in its tray. **Edge close buttons on hover** brings the target to the outer edge in compact mode. |
| Right-click a group | Rename it, expand or fold it, or request closure of all its windows. Check the count before closing the group. |
| Drag | Move an application in the list or reorder windows within the same group. |
| Right-click → Rename | Give the row a local alias. Enter saves, Esc cancels, and clearing the name restores the live title. The underlying file and window title stay unchanged. |
| Right-click → Show on Other Display | Move the existing window. Choose a destination when there are several. |

The Start button opens Windows Start. Right-click it for Win+X. Search opens Windows Search. You can hide either button in **Appearance**. Windows shortcuts such as Win+1 still use the native taskbar order.

## Set up displays and the tray area

Each display can show **All windows**, **This display only**, or **Off**. Initially only the primary display is enabled and lists all windows. A secondary-display row has a separate background color. A split tint indicates a group spanning the primary and another display.

**Reserve space for maximized windows** sets aside the compact rail width when unpinned and the expanded width when pinned. A temporary hover expansion can cover content. The standalone width setting applies when the shelf is independent of the taskbar.

With a **vertical taskbar on the same edge**, pin the shelf, enable reservation and choose **Reserved area beside tray**. The shelf must extend beyond the tray. Small spaces fall back to the sidebar color.

- **Match sidebar** fills the gap without covering notification icons.
- **Calendar** uses arrows or the wheel to change months. Click the month heading to return to today.
- **Local tasks** lets you add with **+**, check off an item, or click its text to edit or delete it. Scroll or use the page controls to see more. Tasks are local and shared by shelves using the same data directory.

## Appearance and languages

Use **Appearance** for width, font, icon size, hover timing, colors and interface language. In **Themes**, create, duplicate, rename or delete palettes. Start with Mist Blue, Warm Paper, Graphite or a high-contrast palette. Select a theme manually, follow Windows app or system mode separately, or set a daily light/dark schedule across midnight.

English and Simplified Chinese are built in. To translate the app, select **Appearance → Open Language Pack Folder**, copy `en.json.example` to a new JSON file, then follow the [language pack guide](localization/README.md). Reopen Settings to select the pack.

## Startup, updates and local files

Startup is optional. Enable it in **Settings → Startup & Permissions**. Use ordinary privileges for everyday use. Windows may block operations on elevated applications. Pause the shelf to access the native taskbar, or choose elevated startup if you need it and trust the installation.

To upgrade, exit the running copy, back up the data directory and extract the runtime into the same program folder. Preserve any `window-shelf.data-dir` file. Start the new executable. If moving or renaming the program, disable its sign-in task from the old copy first, then enable it from the new one. Before removal, disable startup and exit.

The default data directory is `%LOCALAPPDATA%\WindowShelf`. A `window-shelf.data-dir` file beside the executable can point to another directory. Relative paths resolve from the program folder.

| File | Contents |
| --- | --- |
| `settings.json` | Appearance, themes, display rules, language and group mode |
| `preferences.json` | Pin state, custom groups, order and aliases |
| `local-tasks.json` | UTF-8 plain-text JSON, created when you first save a task |
| `languages/` | Optional translation files and the example |
| `status.json` | Current geometry, counts and diagnostic window identifiers |

Keep personal files private. Use **⋯ → Settings File → Open JSON**, then **Reload JSON** after an external edit. See the [configuration reference](docs/CONFIGURATION.en.md) for ranges and defaults.

## Limits and troubleshooting

- If the shelf disappears, check pause and display settings. It can yield to full-screen applications, Start or Search. When it cannot locate the primary vertical tray boundary, it hides to keep the tray accessible.
- The shelf lists open windows. Browser tabs and pinned apps that are not running stay outside the list. Some applications share a host or change their identity. Aliases for individual windows may not survive closing and reopening a document.
- Apps can reposition windows and open new dialogs. Moving a window does not protect it from screen capture. Check your sharing setup with non-sensitive content first.
- Auto-hide, mixed DPI, taskbar modifications, application-specific focus rules and additional displays can affect behavior. See [validation and limits](docs/VALIDATION.en.md).

## Build from source

Run `.\build.ps1` in PowerShell from the source root on Windows. The script uses the .NET Framework x64 C# compiler and produces `bin\WindowShelf.exe`. No NuGet restore or separate .NET SDK is required. See [test instructions](docs/VALIDATION.en.md) and [versioning](docs/VERSIONING.md).

[MIT license](LICENSE) · Independent project, unaffiliated with Microsoft or Windhawk.
