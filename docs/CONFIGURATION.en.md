# Configuration

[Back to README](../README.md)

Edit `settings.json` in the [data directory](../README.md#appearance-themes-and-settings-files). Save and select **⋯ → Settings File → Reload JSON**. Sizes scale with DPI. Times are in milliseconds. See [settings.example.json](../settings.example.json).

| Parameter | Default | Range | Meaning |
|---|---|---|---|
| `ExpandedWidth` | `280` | 220–800 | Width of the expanded shelf, at least the rail width. |
| `IconSize` | `32` | 16, 32, 48 | Standard logical icon size; 32 is recommended. Resource quality depends on the app. |
| `FontSize` | `16` | 10–28 | Text size in logical pixels. |
| `FontFamily` | `Microsoft YaHei UI` | string | Installed font family; Segoe UI is another option. |
| `RowHeight` | `44` | max(IconSize+12, FontSize+16)–96 | Fixed row height; adjusted up when necessary for the chosen icon/font. |
| `HeaderHeight` | `34` | 28–64 | Top toolbar height. |
| `HoverExpandDelayMs` | `180` | 0–3000 | Hover delay before expansion; observed on a 300 ms UI timer. |
| `HoverCollapseDelayMs` | `450` | 100–5000 | Delay before collapsing after leaving. |
| `RefreshIntervalMs` | `900` | 300–5000 | Window/title/monitor refresh cadence, rounded by the UI timer. |
| `TopInset` | `0` | 0–500 | Space above the shelf. |
| `ChildIndent` | `12` | 0–24 | Inset of grouped window icons. |
| `CloseButtonWidth` | `40` | 32–64 | Close target on a title. Compact edge targets use the available space beside the icon. |
| `CenterList` | `true` | true / false | Center when content fits; false starts at the top. |
| `ShowStartButton` | `true` | true / false | Show the Start / Quick Link button. |
| `ShowSearchButton` | `true` | true / false | Show Windows Search. |
| `RightSide` | `false` | true / false | Dock right instead of left. |
| `RailWidth` | `92` | 72–140 | Standalone icon rail. A matching vertical taskbar supplies its own width. |
| `ReserveSpace` | `false` | true / false | Request work area for the pinned or compact shelf. |
| `Reading` | `false` | true / false | Hover to show titles while unpinned. |
| `Neighbours` | `0` | 0, 2, 4, 6 | Adjacent titles in total, split above and below when available. |
| `AllMembers` | `false` | true / false | Expand all groups while pinned. |
| `CustomGroups` | `false` | true / false | Use saved groups. Takes precedence over AllMembers. |
| `ShowGroupCount` | `true` | true / false | Group badges and hover counts. The header total and close-all confirmation label remain. |
| `GroupIndicator` | `0` | 0–3 | 0 off, 1 tint, 2 edge, 3 both. |
| `EdgeClose` | `false` | true / false | Edge target on hover, including individual windows on the compact rail. |
| `TrayContent` | `0` | 0–2 | 0 matching fill, 1 month, 2 local tasks. Requires a pinned, reserved extension beside a vertical tray. |
| `Displays` | `{}` | object | Map Windows display names to `all`, `local` or `off`. Primary defaults to all, others off. |

## Colors

Use `#RRGGBB` inside `Colors`. Invalid colors fall back to that field's default.

| Field | Default |
|---|---|
| `Background` | `#F3F4F6` |
| `Header` | `#E9ECF0` |
| `Text` | `#303844` |
| `Border` | `#D8DDE4` |
| `Active` | `#E2E7ED` |
| `Hover` | `#E9EDF2` |
| `Secondary` | `#DCE5F2` |
| `SecondaryActive` | `#C5D6EC` |
| `Accent` | `#56759A` |
| `Close` | `#66717E` |
| `CloseHover` | `#A53841` |
| `GroupLine` | `#507BA4` |
| `GroupBadge` | `#386799` |
| `GroupCue` | `#008578` |

GroupLine controls the connector and group shading. GroupBadge colors the count, and GroupCue the optional icon tint or stripe. Secondary and SecondaryActive mark windows on other displays. Accent marks the foreground row. Close colors the scroll indicator and CloseHover the visible ×. Border is retained for compatibility.

## Themes

Use **Settings → Themes** to manage named palettes and assign them to switching rules. `Colors` is the Appearance palette, also referenced by the reserved ID `original`. Upgrades from old settings default to that palette.

`Themes.Mode` accepts `manual`, `windows-apps`, `windows-system`, or `schedule`. The Windows modes read `AppsUseLightTheme` and `SystemUsesLightTheme` for the current user. `ManualId` selects the manual and fallback palette. `LightId` and `DarkId` select the automatic palettes. Each entry in `Items` holds an `Id`, a `Name`, and its own `Colors`.

`DarkStartMinute` and `LightStartMinute` count local minutes after midnight (0–1439). Equal times or an unavailable Windows setting use the manual palette. Deleting a palette sends its assignments back to `original`.

## Saved state

`preferences.json` holds pin state, ordering, aliases and group choices. CustomDefaultOpen is the starting state and CustomExceptions lists application groups that invert it. Choosing another preset preserves that combination until you click a group in the new preset. Use the UI to change these fields. Closing and reopening a document can change its window identity.

`local-tasks.json` is a plain UTF-8 JSON array. An entry looks like `{"Text":"Check the draft","Done":false}`. Back up this file before moving to a different data directory.

## Interface languages

The `Language` field accepts `system`, `en`, `zh-CN`, or the ID of an installed language pack. The default, `system`, uses Simplified Chinese on Chinese Windows and English otherwise.

To add a translation, use **Open Language Pack Folder** under **Settings → Appearance**. Copy [the English template](../src/languages/en.json) there, give it a unique `Id` and `Name`, and translate the `Messages` values. Keep the keys and `{0}`, `{1}` placeholders. Reopen Settings to discover the pack. Missing or invalid format strings fall back to English. The pack is a UTF-8 JSON file and runs no code.
