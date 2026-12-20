# 参数说明

[返回说明](../README.zh-CN.md)

编辑[数据目录](../README.zh-CN.md#登录启动升级与数据)中的 `settings.json`，保存后选择「⋯ → 设置文件 → 重新加载 JSON」。尺寸按 DPI 缩放，时间单位为毫秒。参见[示例配置](../settings.example.json)。

| 参数 | 默认值 | 有效范围 | 说明 |
|---|---|---|---|
| `ExpandedWidth` | `280` | 220–800 | 展开宽度，实际不小于窄栏宽度。 |
| `IconSize` | `32` | 16, 32, 48 | 标准逻辑图标尺寸，推荐 32；清晰度还取决于应用资源。 |
| `FontSize` | `16` | 10–28 | 文字大小，单位为逻辑像素。 |
| `FontFamily` | `Microsoft YaHei UI` | string | 已安装字体名称，也可填写 Segoe UI。 |
| `RowHeight` | `44` | max(IconSize+12, FontSize+16)–96 | 固定行高；会根据图标、字号自动提高最小值。 |
| `HeaderHeight` | `34` | 28–64 | 顶部工具栏高度。 |
| `HoverExpandDelayMs` | `180` | 0–3000 | 悬停展开延迟；由 300 毫秒界面计时器检查。 |
| `HoverCollapseDelayMs` | `450` | 100–5000 | 鼠标离开后收起延迟。 |
| `RefreshIntervalMs` | `900` | 300–5000 | 窗口、标题、屏幕归属的刷新间隔，受界面计时器粒度影响。 |
| `TopInset` | `0` | 0–500 | 侧栏上方留空高度。 |
| `ChildIndent` | `12` | 0–24 | 组内窗口图标的缩进。 |
| `CloseButtonWidth` | `40` | 32–64 | 标题区关闭按钮宽度。窄栏贴边按钮按图标旁的可用空间调整。 |
| `CenterList` | `true` | true / false | 内容放得下时居中；false 从顶部开始。 |
| `ShowStartButton` | `true` | true / false | 显示开始和系统快捷菜单按钮。 |
| `ShowSearchButton` | `true` | true / false | 显示 Windows 搜索按钮。 |
| `RightSide` | `false` | true / false | 开启后靠右，默认靠左。 |
| `RailWidth` | `92` | 72–140 | 独立栏宽。同侧竖向任务栏使用其实际宽度。 |
| `ReserveSpace` | `false` | true / false | 按固定或收起状态预留工作区。 |
| `Reading` | `false` | true / false | 未固定时悬停显示标题。 |
| `Neighbours` | `0` | 0, 2, 4, 6 | 上下相邻标题总数，接近边缘时可能较少。 |
| `AllMembers` | `false` | true / false | 固定时列出全部组员。 |
| `CustomGroups` | `false` | true / false | 使用已保存的自定义组合，优先于 AllMembers。 |
| `ShowGroupCount` | `true` | true / false | 角标和悬停数量。顶栏总数和整组关闭菜单上的数量仍保留。 |
| `GroupIndicator` | `0` | 0–3 | 0 关闭，1 底色，2 边线，3 两者。 |
| `EdgeClose` | `false` | true / false | 悬停时贴边关闭，含窄栏中的单窗口。 |
| `TrayContent` | `0` | 0–2 | 0 同色，1 月历，2 本地待办。需固定、预留空间且竖向托盘旁有空位。 |
| `Displays` | `{}` | object | 以 Windows 显示器名称为键，值为 `all` 全部、`local` 仅本屏或 `off` 关闭。主屏默认全部，其他屏默认关闭。 |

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
| `GroupLine` | `#507BA4` |
| `GroupBadge` | `#386799` |
| `GroupCue` | `#008578` |

GroupLine 控制组连线和分组底色，GroupBadge 控制角标，GroupCue 控制可选的图标底色及边线。Secondary 和 SecondaryActive 标出副屏窗口，Accent 标记前台窗口。Close 用于滚动指示，CloseHover 用于可见的关闭符号。Border 为兼容字段。

## 主题

在「设置 → 主题」管理命名配色及切换规则。`Colors` 保存外观页配色，对应保留 ID `original`。旧配置升级后默认沿用该配色。

`Themes.Mode` 可设为 `manual`、`windows-apps`、`windows-system` 或 `schedule`。跟随 Windows 时分别读取当前用户的 `AppsUseLightTheme` 和 `SystemUsesLightTheme`。`ManualId` 用于手动及回退主题，`LightId` 和 `DarkId` 用于自动切换。`Items` 中每个主题含独立的 `Id`、`Name` 和 `Colors`。

`DarkStartMinute` 和 `LightStartMinute` 以本机午夜后的分钟数表示（0–1439）。两个时刻相同或无法获取 Windows 模式时用手动主题。删除某主题后，引用它的规则回退到 `original`。

## 本地状态

`preferences.json` 保存固定状态、排序、别名和分组选择。CustomDefaultOpen 表示初始展开状态，CustomExceptions 列出取相反状态的应用组。切换预设会保留已有组合，直到在新预设下点击某组开始新组合。建议通过界面操作。关闭文档再打开后窗口标识可能改变。

`local-tasks.json` 是 UTF-8 明文 JSON 数组，条目示例为 `{"Text":"检查草稿","Done":false}`。更换数据目录前请备份此文件。

## 界面语言

`Language` 支持 `system`、`en`、`zh-CN` 或已安装语言包的 ID。默认跟随系统语言，中文系统使用简体中文，其他系统使用英文。

新增语言时，在「设置 → 外观」选择「打开语言包文件夹」。把[英文模板](../src/languages/en.json)复制进去，填写独立的 `Id` 和 `Name`，翻译 `Messages` 中的文案值。保留键名和 `{0}`、`{1}` 等占位符。重新打开设置后可选择新语言。缺失项或格式错误会回退到英文。语言包是 UTF-8 JSON 文件。
