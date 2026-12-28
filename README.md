# Window Shelf 1.1.4 Beta 10

Windows x64 本地试用版

GitHub 预发行版：[Window Shelf 1.1.4 Beta 10](https://github.com/Zhy54/window-shelf/releases/tag/v1.1.4-beta.10) · [Windows x64 ZIP](https://github.com/Zhy54/window-shelf/releases/download/v1.1.4-beta.10/WindowShelf-1.1.4-beta.10-win-x64.zip)

## 设置窗口与页面切换

右键单击 Window Shelf 托盘图标，打开「设置-Shelf」。标题栏只显示短标题。窗口默认 1056 × 770，最小 500 × 400，按显示器缩放和可用工作区调整。点菜单按钮可以收窄或展开导航。窄窗的产品名和版本号会避开菜单按钮。「关于」保留底部的「重新加载」和「应用」。

设置组件只在需要时启动。各页第一次访问时创建，切走后保留控件和有效编辑。外观页的颜色编辑器在展开色板时加载，部分数值框接近可视区域时加载。关闭设置后独立进程退出。

## 保存、放弃和导出设置

- 普通设置共用草稿，切页不会保存。点「应用」一起保存。改回原值后，未应用提示消失。「重新加载」从磁盘读取 `settings.json`。有未应用的编辑时，关闭或重新加载都要确认，默认继续编辑。
- 小组在编辑器中单独保存，禁组规则立即生效。放弃普通设置不会撤销这些操作。
- 「设置文件」默认导出侧栏最近确认的已保存设置，**不含未应用的更改**。想保留尚未应用的修改，选「导出草稿」。选择文件夹后新建带时间的 JSON 文件，文件名中分别有 `settings` 或 `draft`。不会覆盖同名文件。
- 文件被其他程序修改时，先导出需要的草稿，再重新加载。失去连接时也能导出草稿。无效输入、小组规则、排序和本地待办不随这两种副本导出。导入设置后，核对屏幕、主题和 DeckZ 路径，再点「应用」。

## 试用和返回原版

1. 从托盘退出正在使用的 Window Shelf。暂停会保留进程。用普通权限运行 `WindowShelf-1.1.4-beta.10.exe`，保留旁边的 `Settings` 和 `Notices` 目录。
2. 本版使用独立目录 `%LOCALAPPDATA%\WindowShelf-Trials\1.1.4-beta.10`，不自动导入个人设置，不接管登录任务或注册全局暂停键。
3. 如需联动，在「桌面入口」选择 DeckZ 1.0.2.4 Beta 7、Beta 8、Beta 9 或兼容副本的外层 `DeckZ.exe`。左键主页和右键 Win+X 可以分别设置，默认使用 Windows。
4. 结束试用时从托盘退出 Beta 10，再打开原版。不同版本的设置、小组、排序和待办分别保存。

## 构建与无界面复验

从源码根目录执行 `.\build-all.ps1`，需要 Windows x64、.NET Framework 4.8、.NET 8 SDK 和项目中指定的 NuGet 包。可用 `-DotNet` 指定 SDK 的 dotnet.exe，`-Feed` 指定已有的离线包目录。测试构建使用 SDK 8.0.428。主程序在 bin，独立 WinUI 运行文件在 bin\Settings，两者一同使用。build.ps1 仅生成侧栏，build-ui.ps1 负责设置组件及资源索引校验。

- `.\tests\check.ps1` 引用侧栏程序集测试生产逻辑，`.\tests\measure.ps1` 通过 WPF FormattedText 测量真实字体与布局模型，不创建窗口。
- `.\tests\pipe.ps1 -DotNet dotnet` 编译纯控制台收发两端，使用生产代码读写临时配置。可指定本地 SDK、离线包目录。测试不启动产品。
- `.\tests\protocol.ps1 -DeckSource <DeckZ 1.0.2.4 Beta 8 源码根目录> -Compiler <支持 C# 9 的 .NET Framework Roslyn csc.exe> -Launcher <外层 DeckZ.exe>` 仅编译读取参数、检查启用状态和调度队列所需片段。外层程序只校验路径与标记。上述验证都可用 `-Product` 指定解压后的同版本主程序。
- `.\tests\idle.ps1` 在未显示的测试侧栏上验证状态文件和列表重建。`.\tests\replies.ps1` 使用临时命名管道检查回执、断开、超时及路径不匹配。`HotClient.cs` 仅用于指定的独立测试桌面和带有临时标记的目录。
- `.\tests\dock.ps1` 在未显示的测试窗口上反复改变托盘高度，核对右侧控件像素、点击位置、搜索选区、列表位置和托盘避让。
- `.\tests\paint.ps1` 用模拟窗口调用隐藏侧栏的实际绘制方法，核对局部像素和悬停范围并记录耗时与托管分配。`-Product` 也可指向 1.1.4 Beta 9 主程序，便于比对两个版本的 `paint.json`。
