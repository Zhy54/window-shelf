# 参数说明

[返回说明](../README.zh-CN.md)

编辑数据目录中的 `settings.json`，保存后使用“⋯ → 重新加载设置”。尺寸按 DPI 缩放，毫秒不缩放。示例中的 `preferences.json` 不是参数文件，通常无需手动修改。

| 参数 | 默认值 | 有效范围 | 说明 |
|---|---|---|---|
| `ExpandedWidth` | `280` | 220–800 | 展开宽度；收起宽度始终跟随原生任务栏。 |
| `IconSize` | `32` | 16, 32, 48 | 标准逻辑图标尺寸，推荐 32；清晰度还取决于应用资源。 |
| `FontSize` | `16` | 10–28 | 文字大小，单位为逻辑像素。 |
| `FontFamily` | `Microsoft YaHei UI` | string | 已安装字体名称，也可填写 Segoe UI。 |
| `RowHeight` | `44` | max(IconSize+12, FontSize+16)–96 | 固定行高；会根据图标、字号自动提高最小值。 |
| `HeaderHeight` | `34` | 28–64 | 顶部工具栏高度。 |
| `HoverExpandDelayMs` | `180` | 0–3000 | 悬停展开延迟；由 300 毫秒界面计时器检查。 |
| `HoverCollapseDelayMs` | `450` | 100–5000 | 鼠标离开后收起延迟。 |
| `RefreshIntervalMs` | `900` | 300–5000 | 窗口、标题、屏幕归属的刷新间隔，受界面计时器粒度影响。 |
| `TopInset` | `0` | 0–500 | 顶部不覆盖高度；测试布局约 96 可保留原来的开始/搜索区域。 |
| `ChildIndent` | `12` | 0–24 | 子窗口图标距第二列左边缘的距离，标题紧随图标。 |
| `CloseButtonWidth` | `40` | 32–64 | 关闭按钮点击区域宽度；收起时隐藏且不响应关闭。 |
| `CenterList` | `true` | true / false | 内容放得下时居中；false 从顶部开始。 |

## 配色

`Colors` 内使用 `#RRGGBB`。无效颜色回退到该项默认颜色。

| 字段 | 默认值 |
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

`Background` 是主底色，`Header` 是顶栏，`Active` 是当前窗口，`Hover` 是悬停，`Secondary`/`SecondaryActive` 分别是副屏普通/当前窗口，`Accent` 是当前窗口细标记，`Close`/`CloseHover` 是关闭符号。标题文字用 `Text`，边线用 `Border`。图标本身保留原应用颜色。

## 主题

在「设置 → 主题」管理命名配色及切换规则。`Colors` 保存外观页配色，对应保留 ID `original`。旧配置升级后默认沿用该配色。

`Themes.Mode` 可设为 `manual`、`windows-apps`、`windows-system` 或 `schedule`。跟随 Windows 时分别读取当前用户的 `AppsUseLightTheme` 和 `SystemUsesLightTheme`。`ManualId` 用于手动及回退主题，`LightId` 和 `DarkId` 用于自动切换。`Items` 中每个主题含独立的 `Id`、`Name` 和 `Colors`。

`DarkStartMinute` 和 `LightStartMinute` 以本机午夜后的分钟数表示（0–1439）。两个时刻相同或无法获取 Windows 模式时用手动主题。删除某主题后，引用它的规则回退到 `original`。

## 状态与进阶修改

`preferences.json` 保存 `Pinned`、`GroupOrder`、`Collapsed`、`GroupAliases`、`WindowAliases`、`WindowOrder`。这些字段由界面管理，旧版遗留的 `ExpandedWidth`、`CompactWidth`、`TopInset` 不再覆盖 `settings.json`。不要把窗口句柄当作关闭重开后的稳定文档标识。

热键 Ctrl+Alt+F12、左侧主屏覆盖策略、300 毫秒布局计时器，以及图标提取/窗口筛选规则仍在源码中定义；修改这些需要重新编译。

## 界面语言

`Language` 支持 `system`、`en`、`zh-CN` 或已安装语言包的 ID。默认跟随系统语言，中文系统使用简体中文，其他系统使用英文。

新增语言时，在「设置 → 外观」选择「打开语言包文件夹」。把[英文模板](../src/languages/en.json)复制进去，填写独立的 `Id` 和 `Name`，翻译 `Messages` 中的文案值。保留键名和 `{0}`、`{1}` 等占位符。重新打开设置后可选择新语言。缺失项或格式错误会回退到英文。语言包是 UTF-8 JSON 文件。
