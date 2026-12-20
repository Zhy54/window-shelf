# Window Shelf localization

[简体中文](#中文)

## Add a language

1. In Window Shelf, go to **Settings → Appearance → Open Language Pack Folder**. Copy `en.json.example` to a new UTF-8 JSON file in the same folder, for example `fr-FR.json`. You can also copy the [English strings](../src/languages/en.json) from the repository.
2. Give the pack a unique `Id` such as `fr-FR` and a display `Name` such as `Français`. Leave the `Messages` keys unchanged and translate their values. Keep placeholders such as `{0}` and `{1}`, and preserve escaped line breaks.
3. Reopen Settings, choose the language under **Appearance → Interface language**, and select **Apply Appearance**. Missing or empty strings fall back to English.

The file ending in `.example` stays out of the language menu. The IDs `en`, `zh-CN`, and `system` are reserved. The built-in [English](../src/languages/en.json) and [Simplified Chinese](../src/languages/zh-CN.json) strings are embedded in Window Shelf at build time.

## 中文

1. 在「设置 → 外观」点击「打开语言包文件夹」。将 `en.json.example` 复制为同一文件夹中的 UTF-8 JSON 文件，例如 `fr-FR.json`。也可以从仓库复制[英文原文](../src/languages/en.json)。
2. 填写独有的 `Id`，例如 `fr-FR`，以及菜单中显示的 `Name`，例如 `Français`。翻译 `Messages` 中的值，保留键名、`{0}` 和 `{1}` 等占位符以及转义换行。
3. 重新打开设置，在「外观 → 界面语言」选择该语言，然后点「应用外观」。没有翻译或留空的文案会显示英文。

以 `.example` 结尾的文件不会出现在语言列表中。`en`、`zh-CN` 和 `system` 是保留 ID。内置的[英文](../src/languages/en.json)和[简体中文](../src/languages/zh-CN.json)在构建时嵌入程序。
