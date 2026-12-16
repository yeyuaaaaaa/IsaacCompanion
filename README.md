# 以撒随身面板 · Isaac Companion v4.7

**[下载便携版 / Download ZIP](https://github.com/yeyuaaaaaa/IsaacCompanion/releases/download/v4.7/IsaacCompanion_v4.7_Portable.zip)** · [简体中文](#中文) · [English](#english) · [更新记录 / Changelog](CHANGELOG.md) · [Release](https://github.com/yeyuaaaaaa/IsaacCompanion/releases/tag/v4.7)

Windows x64 · .NET Framework 4.8 · Repentance+ · 单人局 / Single-player · 中文界面 / Chinese UI

## 中文

**直接使用**　下载上方 ZIP，完整解压后运行 `IsaacCompanion.exe`。首次使用请先看下方安装说明。

| 功能 | 用法 |
| --- | --- |
| 路线与印记 | 按存档解锁状态选择路线，完成后自动推荐下一目标 |
| 置顶小窗 | 查看套装、倒计时和热键，用 Ctrl+Shift+L 切换鼠标穿透 |
| 道具与搭配 | 查看协同和冲突，主动栏满时在附近生成底座 |
| Mod 管理 | 搜索工坊，导入本地 ZIP 或文件夹，检查安装状态 |

**新存档先关闭所有 Mod，击败一次妈腿后再启用桥接，以免禁用成就。** 建议先备份存档。

### 安装与升级

旧桥接可以继续连接。要获取完整实时追踪，请按下列步骤更新至桥接 4.7 并重启游戏。

1. 退出旧面板。打开游戏和新版面板，点击主窗口顶部的「连接 / 安装桥接」。桥接版本为 4.7。
2. 看到等待重启时，完整退出并重新打开游戏。确认 Mods 菜单中启用了 `isaac_panel_19710`，进入单人局后再点击连接。
3. 在顶部状态栏选择档 1～3。图鉴、快照、挑战和路线推荐共用这个档位。


更多操作见 [使用指南](docs/quick_guide.txt) 和 [更新记录](CHANGELOG.md)。可选 AI 功能需自行配置服务，请勿提交个人设置或密钥。

### 从源码构建（可选）

在仓库根目录用 Windows PowerShell 执行 `.\build.ps1`，生成 `IsaacPanel.exe`。执行 `.\pack_release.ps1` 可在 `Release/` 生成便携包。无需 NuGet。

### 数据来源

本项目为非官方同人辅助工具。参考数据来源见 [上游声明](third_party/zh-ref-THIRD_PARTY_NOTICES.md)，相关许可文本见 [Zamiell](third_party/ZAMIELL-LICENSE) 与 [中文参考项目](third_party/zh-ref-LICENSE)。上游声明中的目录和图片描述针对原项目，并非本仓库文件清单。

---

## English

Isaac Companion is an unofficial Windows companion for single-player runs in **The Binding of Isaac: Repentance+**. The app’s interface is in Chinese. This source tree does not include the game, original game icon packs, or a prebuilt executable.

**Quick start** — Download the portable ZIP above, extract all files and run `IsaacCompanion.exe`. Skip step 1 if you downloaded the ZIP.

### Build and connect

1. On 64-bit Windows with .NET Framework 4.8, open Windows PowerShell in the repository root and run `.\build.ps1`. No NuGet packages are required. The executable embeds the Lua bridge and core reference data.
2. **Back up your save. On a fresh save, defeat Mom once with all mods disabled before enabling the bridge.** Otherwise, achievements may be disabled.
3. Close any older copy of the panel. Start the game and `IsaacPanel.exe`, then click **连接 / 安装桥接** (Connect / Install Bridge). If upgrading, reinstall the bridge to get all v4.7 features.
4. Restart the game completely. Enable `isaac_panel_19710` in the Mods menu, enter a single-player run, and reconnect. Select save slot 1, 2, or 3 in the top bar to match your game.

### Find your way around

- **路线与标记 · Routes & marks** — Check character unlocks, missing marks, and route prerequisites. When your save updates, completed goals give way to the next recommendation.
- **房间与追踪 · Room tracker** — Inspect pedestal items, transformation progress, and route hints. Press **Ctrl+Shift+L** to toggle click-through on the overlay.
- **给予与搭配 · Items & builds** — Active items go into an empty slot. If both available slots are occupied or your only slot is full, the item appears on a nearby pedestal for an optional swap.
- **Mod 加装 · Mod manager** — Search the Workshop or import local ZIP files and folders. Install only trusted mods and check compatibility one at a time.

See the [bilingual changelog](CHANGELOG.md#english) and [Chinese quick guide](docs/quick_guide.txt). Optional AI features require a separately configured service. Keep personal settings and API keys out of commits.

### Credits

See the [upstream notices](third_party/zh-ref-THIRD_PARTY_NOTICES.md) and license texts for [Zamiell](third_party/ZAMIELL-LICENSE) and the [Chinese reference project](third_party/zh-ref-LICENSE). Paths and artwork described in the upstream notices refer to the original projects, not this repository’s contents.

## 仓库导航 / Repository map

[面板源码 / C#](src/) · [Lua 桥接 / Bridge](bridge/) · [图鉴 / Data](data/) · [测试 / Tests](tests/) · [文档 / Docs](docs/) · [许可声明 / Notices](third_party/)

Run `.\pack_release.ps1` from the repository root to build the portable ZIP in `Release/`.
