# 验证范围

## v1.1.2

Windows 11 x64 双屏环境下，正式构建通过 257 条断言，无跳过项。覆盖从磁盘恢复自定义分组、悬浮预览点击与独立滚动、左右布局、阅读模式、中英文设置、月历导航、本地待办存储及双屏移动。检查数量会随显示器配置变化。

在测试桌面的可写源码目录运行下列命令。它会在已连接的屏幕上打开临时窗口，测试数据保存在 `test-results`。此命令不会注册登录任务。

```powershell
.\build.ps1
$argsList = '--selftest test-results\selftest.json --settings-ui-test --theme-test --side-test --monitor-test --gesture-test --display-test'
$process = Start-Process -FilePath .\bin\WindowShelf.exe -ArgumentList $argsList -Wait -PassThru
$result = Get-Content -Raw -Encoding UTF8 .\test-results\selftest.json | ConvertFrom-Json
if ($process.ExitCode -ne 0 -or !$result.passed) { throw $result.error }
$result.tests
```

隔离测试不覆盖所有应用的前台激活、混合缩放、登录重启、休眠唤醒或真实系统弹窗层级。Snipaste 兼容逻辑有自动检查，实际截图体验在试用版核对。曾反馈切到月历时短暂变宽，复测未重现。

## v1.1.0

隔离桌面回归覆盖任务栏反复抬升、双屏移动、鼠标交互、主题选择与编辑、旧配色兼容、中英文设置、跨午夜边界和侧栏绘制。Windows 配色切换及错过休眠期间的时刻使用模拟输入验证。真实 Explorer 层级与窗口前台激活需要在交互桌面验收。

## v0.1.2.4

该构建通过了 69 项回归检查。使用临时窗口验证了窗口行和顶栏菜单的外部点击与自动收起。

## v0.1.2.1

使用 `--selftest` 并加上 `--monitor-test --gesture-test`，共通过 69 项检查。在已安装的 Shelf 上通过临时窗口验证了中键最大化、左键双击后保持最小化，以及单击还原。

## v0.1.2

x64 发行构建通过 62 项布局、层级和双屏检查。16 像素托盘图标和 32 像素程序图标均与设计稿逐像素一致。本机安装后实测一次展开和收起，1,255 次采样中，原生任务栏均未盖住 Shelf 的采样点。测量对象为窗口层级，逐帧显示效果仍取决于桌面环境。

## v0.1.1 回归验证

本机修复程序通过 51 项检查：原有 43 项交互/布局检查，加上 8 项原生窗口层级检查。使用不激活前台的小型临时窗口，复现“任务栏未获得焦点却抬到覆盖层上方”，验证恢复覆盖、保留更高浮层、焦点及尺寸不变、正确层级无需调整，以及再次抬高后的恢复。

本机窗口层级和合成桌面截图确认了原故障；部署后，用户确认悬停展开已能完整显示。桌面截图仅在本地诊断，未加入仓库或发行包。修复版尚未经历下一次完整注销/重启验收。下文的两屏移动验证来自 v0.1.0，本次补丁没有修改该功能。

这是经过本机测试的预览版，不表示兼容所有 Windows 应用。

- 内部回归覆盖行内别名、取消/重置、标题更新、应用/窗口排序、折叠、配置保存、悬停前后图标坐标与滚动位置稳定、固定行高及收起时关闭区域不可点击。
- 两屏临时窗口通过普通、最小化、最大化跨屏检查；最小化窗口在移动时保持最小化，定位到目标屏幕后才恢复。
- 在宽 92 像素的左侧竖向任务栏，以及上下排列的两块 2560×1440 显示器上检查过实际托盘边界与覆盖坐标。
- 实际 Windows 焦点测试可能受前台权限限制；内部分支测试不等于所有应用都能成功激活。
- 整体界面自动化未完成：外部自动化集成未获准访问新建应用。内部输入路径检查与本机实际使用是不同层次的证据。
- 混合 DPI、管理员窗口、特殊宿主程序、所有系统菜单、自动隐藏、全部全屏模式及超过两块屏幕仍未完整覆盖。

README 中的示例使用正式程序绘制虚构窗口。旧版示意图由 `tools/render_preview.py` 生成。

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /codepage:65001 /out:bin\RenderExamples.exe tools\RenderExamples.cs
.\bin\RenderExamples.exe .\bin\WindowShelf.exe .\docs\images
```
