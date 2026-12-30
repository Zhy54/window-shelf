# Versioning

## 1.1.4 · 2026-12-30

Stable build based on Beta 11. Restores the stable profile, executable names and DeckZ activation channel.

## 1.1.4 Beta 11 · 2026-12-30

Local trial based on Beta 10. The close button on a folded or expanded group requests normal closure of its member windows.

## 1.1.4 Beta 10 · 2026-12-28

Published as a GitHub prerelease tagged `v1.1.4-beta.10`. This does not occupy the stable `1.1.4` version or tag.

Use the latest published stable release as the baseline. Increment only its last numeric component unless a different release number has been chosen. For example, after 1.1.2 the next local build is **1.1.3 Beta 1**.

- Keep the base number for the whole development cycle. Iterations are Beta 2, Beta 3 and so on. Check existing builds before assigning the next number.
- Use a suffix such as `1.1.3-beta.1` in `AssemblyInformationalVersion`, which is also shown in About, and in the package and folder names. Numeric assembly and file versions alone cannot identify a release.
- Reserve the unsuffixed product version, tag, release assets and stable changelog entry for the approved release. Rebuild it, verify the version and packages, and check for an existing tag before publishing. A local build does not create a public prerelease.

## 版本编号

## 1.1.4 · 2026-12-30

以 Beta 11 收尾，恢复正式版目录、程序名及与 DeckZ 的联动。

## 1.1.4 Beta 11 · 2026-12-30

基于 Beta 10 的本地试用构建。折叠和展开的组头均可点击 × 关闭组内窗口。

## 1.1.4 Beta 10 · 2026-12-28

已作为 GitHub 预发行版发布，标签为 `v1.1.4-beta.10`。正式版 `1.1.4` 及其标签仍单独保留。

以最近发布的正式版为基准，默认只递增最后一段。以 1.1.2 为例，下一轮从 **1.1.3 Beta 1** 开始。继续修改时沿用 1.1.3，依次使用 Beta 2、Beta 3。先查已有试用构建，避免重号或覆盖。

本地构建的产品版本、关于页、包名和目录名都须保留测试标识。机器可读版本使用 `1.1.3-beta.1`。关于页读取 `AssemblyInformationalVersion`。只接受数字的程序集版本和文件版本不能单独作为正式版依据。

正式发行获准后才使用无后缀的产品版本、标签、正式包和更新记录。重新构建，核对版本、包内容和远端标签后再发布。本地测试不自动创建公开预发行版。
