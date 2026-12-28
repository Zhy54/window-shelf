# Window Shelf settings guide

For Window Shelf 1.1.4 Beta 10. This guide lives beside settings.json.

## Ask an AI to change a setting

Send this guide and describe what you want. For example, "I want to read the
title under my pointer and the two titles on each side, with 360 pixels of
total width. Return only the JSON changes." A suitable answer is

    {
      "DefaultLayout": 2,
      "Neighbours": 4,
      "ExpandedWidth": 360
    }

In Settings → Settings File, choose Paste changes and paste the object.
Stage changes, review the listed fields and the relevant settings pages,
then apply. A per-screen Layout other than 0 overrides DefaultLayout.
Reload discards the whole draft and reads the saved file again.

Export saved settings uses the last values confirmed by Window Shelf.
It excludes pending edits. Reload reads settings.json from disk.
Export draft includes the current valid edits, even after a disconnect.
Neither action applies settings. Choose an output folder for a new file.
Keep a backup first. Review DeckZPath, display IDs,
custom theme names and fonts before sharing. A small excerpt often suffices.
Group membership, window history and local tasks live outside this file.

## Instructions for an assistant

Return one UTF-8 JSON object with exact case-sensitive keys, no Markdown
fences, comments, duplicate keys or trailing commas. Prefer the smallest
patch. Omitted fields stay unchanged. Nested objects merge by key. Arrays
replace the entire array. Never invent display IDs, executable paths or
theme IDs. Ask for the relevant excerpt when needed. Leave DeckZPath alone
unless the user explicitly requests a change. Use booleans true or false,
integers unless specified, and strings in double quotes. Limit input to 1 MiB.

## Layout and displays

- DefaultLayout is 1 for hover expansion, 2 for local reading, 3 for always
  expanded, 4 for always collapsed. 0 uses legacy pin and Reading state.
  Leave Reading unchanged when choosing an explicit layout.
- RailWidth is 72–140. ExpandedWidth is 220–800 including the rail, in
  logical pixels. Neighbours is 0, 2, 4 or 6 additional titles in total.
- ReadingClosePosition and CompactClosePosition use 0 between icon and
  title, 1 at the far left, 2 at the far right.
- RightSide and ReserveSpace are booleans. TopInset is 0–500.
- Displays maps each exported screen ID to "off", "all" or "local".
  Keep at least one connected screen visible. ScreenOptions maps those
  same IDs to objects. Layout uses the codes above with 0 inheriting the
  default. Side is 0 inherit, 1 left, 2 right. Space is 0 inherit, 1 reserve,
  2 overlay. Preserve BeforePin, which stores the previous mode.
- HoverExpandDelayMs is 0–3000, HoverCollapseDelayMs is 100–5000,
  RefreshIntervalMs is 300–5000. ContinuousScroll enables smooth scrolling.
  WheelPages is 0.1–10 in steps of 0.1.

## Appearance and grouping

- FontFamily is an installed font. FontSize is 10–28. IconSize is 16, 32
  or 48. RowHeight is at most 96 and grows to fit both IconSize + 12 and
  FontSize + 16. HeaderHeight is 28–64. ChildIndent is 0–24.
  CloseButtonWidth is 32–64. CenterList and EdgeClose are booleans.
- Language accepts "system", "en", "zh-CN" or an installed language ID.
- Use CustomGroups true for custom grouping. Otherwise set it false and
  use AllMembers true for expanded groups or false for folded groups.
  ShowGroupCount is boolean. GroupIndicator is 0 none, 1 tint, 2 edge,
  3 both. TrayContent is 0 matching background, 1 calendar, 2 local tasks.
  When pinned with reserved space beside a vertical taskbar, navigation
  and search sit above the bottom-aligned widget. With no widget, search
  sits at the bottom. Changes to the tray do not move these controls.

## Colors and themes

To change the original palette and make it visible immediately, try

    {
      "Themes": { "Mode": "manual", "ManualId": "original" },
      "Colors": { "Background": "#202834", "Text": "#F3F6FA" }
    }

Colors accepts six-digit RGB strings with a leading #. Keys are Background,
Header, Text, Border, Active, Hover, Secondary, SecondaryActive, Accent,
Close, CloseHover, GroupLine, GroupBadge and GroupCue. Check text contrast
on normal, active and hovered backgrounds.

Themes.Mode accepts "manual", "windows-apps", "windows-system" or "schedule".
Set ManualId, LightId and DarkId to "original" or an existing theme Id.
LightStartMinute and DarkStartMinute are minutes after midnight, 0–1439.
For example, 07:00 is 420 and 20:00 is 1200. Preserve PresetRevision.
To edit Themes.Items, start with the complete exported array. Preserve every
unrelated item, Id, Name and Colors object. Prefer the built-in theme editor
when you only need to change one named theme.

## Desktop shortcuts

ShowStartButton, ShowSearchButton and SearchCoexist are booleans. DeckZHome
and DeckZWinX control the left and right Start actions respectively. True
requests DeckZ, false uses Windows, and null inherits the legacy UseDeckZ
boolean. DeckZPath points to a trusted local DeckZ.exe launcher. Escape
backslashes in JSON. Review the path before applying changes.

## Files and recovery

Edit JSON starts with the current draft. Import JSON accepts a full exported
copy or a partial object. Save exports outside the live settings directory.
Only Apply writes the draft to settings.json. If another program edits the
file, reload before trying again. To undo a saved change, import your backup,
review it and apply. Unspecified dictionary entries remain in place.
