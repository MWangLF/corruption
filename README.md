# Corruption（中文版）

一款《最终幻想 XIV》的 Dalamud（卫月）插件。仅限 18+ 用户。

> 本仓库是 [RaylaPetal/corruption](https://github.com/RaylaPetal/corruption) 的中文翻译分支（fork）。  
> 当前中文版 **0.4.5.0** 基于上游稳定版 **0.4.5.0**，原生支持 Slappy & Grabby 与 Cummy 联动，内置简体中文及中文字体修复。  
> 由于上游 0.4.5.0 起已原生支持 Slappy & Grabby，旧适配版 `compat` 已停用并从卫月订阅中移除（历史分支与归档页保留）。  
> [英文原文](README.en.md) · [汉化与上游同步说明](TRANSLATION.md) · [AGPL-3.0 许可证](LICENSE.md)

## 安装

在游戏中输入 `/xlsettings`，进入 **Experimental（实验性功能）→ Custom Plugin Repositories（自定义插件仓库）**，添加以下地址。

```text
https://raw.githubusercontent.com/MWangLF/corruption/main/repo.json
```

保存并刷新仓库，在 `/xlplugins` 搜索并安装 **Corruption（中文版）**，无需开启测试版。

- **卫月名称**：`Corruption（中文版）`（内部名称 `Corruption`，沿用原版配置与存档目录）
- **正式发布页**：[latest](https://github.com/MWangLF/corruption/releases/tag/latest) · [直接下载 latest.zip](https://github.com/MWangLF/corruption/releases/download/latest/latest.zip)

> **旧适配版（`CorruptionCompat`）迁移提示**：本版与旧适配版共用 `Corruption.json` 和 `Corruption/`（设置、角色等级、经验、表演选择和备份）。如曾安装旧适配版，请先在 `/xlplugins` 中停用并卸载旧版，再启用本版；首次升级前建议先备份 `Corruption.json` 和 `Corruption/`。由于 `0.4.5.0` 启用了上游防篡改存档密封（`SaveSeal`），升级至 `0.4.5.0` 后请勿再切回旧适配版 `0.4.1.1`。

[发布页](https://github.com/MWangLF/corruption/releases/tag/latest) 持续滚动更新同一个 `latest.zip`，分支根目录也保留对应的 [latest.zip](latest.zip) 和 [version.txt](version.txt)。卫月按版本号检查更新；同号修订如需手动重装，请先备份并保留配置。

## 使用

先安装 **Penumbra** 和 **SimpleHeels**，通过 **Lightless** 等同步服务与伙伴同步。Corruption 通过 SimpleHeels 标签识别伙伴，无需另外配对。角色进度保存在本机。

1. 输入 `/corr`，按首次引导完成角色设置。难度、衰减、性格和特质等选项会在确认后锁定。
2. 进入 **表演**，先勾选 Penumbra 文件夹，再选择要计入场景的动画模组。可以单独排除不想计入的动作。
3. 与同样安装了 Corruption 的伙伴保持在 3 米内，分别循环播放各自选中的动作。双方看到对方的动作并持续满足条件 10 秒后，开始获得经验和兴奋度。两人可以使用不同的动作。
4. 如果没有获得经验，输入 `/corr hud` 查看尚未满足的条件。也可以在 **表演** 中指定允许单人计入的模组，单人场景按一半经验结算，每天有时长限制。

### 新增与常用功能

- **原生 Slappy & Grabby 与 Cummy 联动**：可在「设置 → 联动」中选择 Slappy & Grabby、Cummy 或两者并用；支持将 Slappy 链接直接计入场景、自动发起/结束链接、按部位开关内射接受与后穴/非 Corruption 伙伴受孕选项。
- **多人场景、登台与共享时刻**：身旁其他正在表演的 Corruption 玩家自动加入多人场景；`/corr stage` 登台后可让观众获得少量收益；短时间内多人先后高潮触发共享高潮时刻与奖励。
- **边缘控制与自动衰减**：手动高潮模式下保持 90+ 兴奋度积累边缘蓄力（最高双倍高潮经验 + 额外 Sins），达到 100 兴奋度时显示「高潮」按钮；无操作满 1 分钟后兴奋度衰减速度加快 5 倍。
- **孕期互动、分娩与产后**：孕肚实时成长（他人可见、支持衣物跟随）、0–100 照料度、摸肚子（`/corr rub`）、胎动、商店「产检」、孩子特质与命名、双胞胎、可开关的分娩产程（`/corr labour`、`/corr push`、仰躺姿态、新生儿与音效）以及泌乳与互相挤奶（`/corr milk`）。
- **表演与外观增强**：支持「自动计入此文件夹下的所有模组」以及全选/取消全选；层级、孕期与孕肚外观均支持同时组合 1 个 Glamourer 设计与任意数量的 Penumbra 模组。
- **防篡改密封与等级核查**：存档与导出文件自动附带防篡改密封（旧版导出兼容至 2027-04-01）；默认名牌展示转生星标，若他人等级异常跃升会在名牌显示 `?`。
- **新手导览与常用玩法**：内置 `/corr tour` 交互式界面导览，保留多羁绊、高潮落点、一起结束、接触状态与节奏、玩具动作跟随、快捷按键、服务器信息栏、清除屏幕、安全词与拉拉菲尔族限制。

### 常用命令

| 命令 | 作用 |
|---|---|
| `/corr` | 打开或关闭主窗口 |
| `/corr hud` | 显示或隐藏场景悬浮窗 |
| `/corr plate` | 显示或隐藏名牌文字 |
| `/corr hide` | 切换隐藏状态，隐藏时不结算场景收益 |
| `/corr clear` | 隐藏本机屏幕上的 Corruption 绘制内容，再次使用恢复 |
| `/corr close` | 告诉伙伴你快到了，再次使用撤回 |
| `/corr together` | 请求与伙伴一起结束（默认 10、20 或 30 秒，可附带秒数）；再次使用取消或接受请求 |
| `/corr stage` | 登台表演或离开舞台，让周围观看的 Corruption 玩家获得观众收益 |
| `/corr milk` | 泌乳期为自己挤奶；选中附近可挤奶的玩家时为对方挤奶 |
| `/corr labour` | 到达预产期后主动开始分娩（也可输入 `/corr labor`） |
| `/corr push` | 分娩期间配合宫缩用力 |
| `/corr rub` | 孕期抚摸自己的肚子；选中附近已怀孕的玩家时请求抚摸对方肚子 |
| `/corr pause` | 立即暂停场景经验和兴奋度增长，默认安全词快捷键为 `Ctrl + Shift + End` |
| `/corr resume` | 解除暂停 |
| `/corr climax` | 在满足场景、兴奋度和冷却条件时手动高潮 |
| `/corr prestige` | 查看转生条件和确认提示 |
| `/corr changelog` | 查看更新记录 |
| `/corr tour` | 开始主窗口与悬浮窗新手导览 |

## Slappy & Grabby 与 Cummy 联动

本版本原生支持 [Slappy & Grabby](https://github.com/CandyAppleUwU/SlappyGrabby)（插件 API v2 及以上）与 [Cummy](https://github.com/RaylaPetal/cummy)，以及 [Corruption API v3](README.en.md#plugin-api)。可在 `/corr` 的 **设置 → 联动** 中三选一：

1. **Slappy & Grabby（默认）**：直接联动上游原版 Slappy & Grabby。Corruption 触发高潮时会自动驱动 Slappy 的高潮/射出效果；支持将 Slappy 链接直接计入场景（无需勾选特定模组，对方未安装 Corruption 也可计入）、插入时自动发起/结束链接、按部位开关内射接收，以及泌乳/分娩动作联动。
2. **Cummy**：联动 Cummy 负责体表叠层、滴落、内射、舔舐清理与「选择高潮落点」。
3. **两者并用**：由 Slappy & Grabby 表现高潮并将链接计入场景，由 Cummy 负责叠层与内射判定。

本版本同时支持：
- 高潮落点选择、一起结束、接触状态显示、快捷按键与服务器信息栏；
- 多人场景、登台表演、共享高潮时刻与边缘蓄力；
- 怀孕、孕肚成长、照料度、产检、分娩产程、新生儿、双胞胎与泌乳系统；
- 目标、成就、商店、称号、Moodles、Glamourer、Penumbra 组合外观与玩具动作跟随。

## 关于汉化

- 主窗口、首次引导、悬浮窗、名牌、目标、成就、道具、称号及特质说明均内置简体中文，无需额外汉化补丁。
- 插件命令、配置键、IPC 名称和同步标签保持原样，方便与英文原版互通。代码注释、调试窗口和部分开发日志保留英文。
- 翻译维护流程与发布说明见 [TRANSLATION.md](TRANSLATION.md)。

## 源码与构建

需要 .NET 10 SDK、Dalamud API 15 开发库和 Git 子模块。在所选分支的仓库根目录执行以下命令。下面以国服启动器和 Windows 命令提示符为例。

```bat
git submodule update --init --recursive
set "DALAMUD_HOME=%APPDATA%\XIVLauncherCN\addon\Hooks\dev"
dotnet build Corruption.slnx -c Release
dotnet test --project Corruption.Tests/Corruption.Tests.csproj -c Release
```

[插件界面与联动](Corruption/) · [核心规则](Corruption.Core/) · [插件 API](Corruption.Api/CorruptionIpc.cs) · [测试](Corruption.Tests/)

## 致谢

感谢原作者 Rayla Petal 和上游项目 [Corruption](https://github.com/RaylaPetal/corruption)，以及 PoseKit、CoPose、Oathbound、Entwine、KamiToolKit、Penumbra 和各联动插件的开发者。中文翻译与适配由 [MWangLF](https://github.com/MWangLF) 维护。完整致谢见 [英文原文](README.en.md#credits-and-licence)。
