# Corruption（中文版）

一款《最终幻想 XIV》的 Dalamud（卫月）插件。仅限 18+ 用户。

> 本仓库是 [RaylaPetal/corruption](https://github.com/RaylaPetal/corruption) 的中文翻译分支（fork）。  
> 当前为 **`main` 纯汉化分支**，中文版 **0.4.5.0** 基于上游稳定版 **0.4.5.0**，内置简体中文及中文字体修复。  
> 界面、提示和插件说明已翻译为简体中文。如需使用旧版自定义 Slappy 痕迹与滴落同步扩展可查看 [适配版 `compat`](https://github.com/MWangLF/corruption/tree/compat)（当前仍停留在 0.4.1.1，暂未同步至 0.4.5.x）。  
> [英文原文](README.en.md) · [汉化与上游同步说明](TRANSLATION.md) · [AGPL-3.0 许可证](LICENSE.md)

## 安装

在游戏中输入 `/xlsettings`，进入 **Experimental（实验性功能）→ Custom Plugin Repositories（自定义插件仓库）**，添加以下地址。

```text
https://raw.githubusercontent.com/MWangLF/corruption/main/repo.json
```

保存并刷新仓库，在 `/xlplugins` 搜索 `Corruption`。同一个订阅地址提供两个正式下载项目，**只启用其中一个**，无需开启测试版。

| 卫月中的名称 | 分支 | 适合谁 | 正式下载 |
|---|---|---|---|
| **Corruption（中文版）** | [main](https://github.com/MWangLF/corruption/tree/main) | 跟随上游最新稳定版（0.4.5.0），原生支持 Slappy & Grabby 与 Cummy 联动 | [纯汉化版 ZIP](https://github.com/MWangLF/corruption/releases/download/latest/latest.zip) |
| **Corruption（中文版 · 适配版）** | [compat](https://github.com/MWangLF/corruption/tree/compat) | 当前维持 0.4.1.1，保留自定义 Slappy 痕迹、滴落和清理同步扩展 | [适配版 ZIP](https://github.com/MWangLF/corruption/releases/download/compat/latest.zip) |

> 纯汉化版沿用英文原版的内部名称 `Corruption`，适配版使用 `CorruptionCompat`。两版共用设置、角色等级、经验、表演选择和备份。切换前请先停用当前版本，包括开发插件。首次升级前建议备份 `Corruption.json` 和 `Corruption/` 目录。  
> **跨版切换提示**：`0.4.5.0` 引入了上游防篡改存档密封（`SaveSeal`）。在适配版 `compat` 同步至 `0.4.5.x` 之前，请勿在 `0.4.5.0` 纯汉化版与 `0.4.1.1` 适配版之间来回切换同一角色的 `progress.json`（旧版写回未更新密封的存档会被 `0.4.5.0` 视为外部修改并触发备份恢复）。

[纯汉化版发布页](https://github.com/MWangLF/corruption/releases/tag/latest) 和 [适配版发布页](https://github.com/MWangLF/corruption/releases/tag/compat) 各自更新一个 `latest.zip`。请按发布页标题选择版本。每个分支的根目录也保留对应的 [latest.zip](latest.zip) 和 [version.txt](version.txt)。卫月按版本号检查更新。同号修订如需手动重装，请先备份并保留配置。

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

## Cummy 与 Slappy 联动

两版都支持 [Cummy](https://github.com/RaylaPetal/cummy) 和原有插件 API v2。只需要同步本人高潮、互动兴奋度或受孕判定时，纯汉化版即可使用。要同步 Slappy 的体表痕迹、内射、滴落和清理，请安装 **Corruption（中文版 · 适配版）**。

1. 安装 [Slappy & Grabby（中文版 · UI重做版）](https://github.com/MWangLF/SlappyGrabby/tree/ui-purple) 0.1.1275 或更新版本。下文简称 Slappy。
2. 在 `/corr` 的 **设置 → 其他插件** 中为当前角色开启「允许其他插件控制 Corruption」。此授权适用于其他插件的写入请求，默认关闭。
3. 在适配版的 **设置 → 痕迹与滴落来源** 中选择「自动」，保持「伙伴高潮时获得叠层」开启。
4. 输入 `/slappy settings`，在 **通用 → Corruption 联动** 中开启「向兼容版同步痕迹和滴落」。如需受孕判定，还需单独开启对应选项并完成角色的生育设置。

自动模式优先使用 Cummy。Cummy 未运行且 Slappy 接收条件满足时，底部显示绿色 **Slappy**，悬停可查看接管提示。Cummy 状态不明时不会补判。Slappy 的清理只移除表面记录，滴落按部位单独计时。舔舐等 Cummy 专属功能仍需 Cummy。

本版本还支持：
- Cummy API 6 的滴落、内射及「选择高潮落点」（设置 → Cummy）；
- 「一起结束」、接触状态显示、快捷按键及服务器信息栏；
- 所有原有玩法、目标、商店、称号、怀孕、Moodles、Glamourer 和玩具联动。

## 关于汉化

- 主窗口、首次引导、悬浮窗、名牌、目标、成就、道具、称号及特质说明均内置简体中文，无需额外汉化补丁。
- 插件命令、配置键、IPC 名称和同步标签保持原样，方便与英文原版互通。代码注释、调试窗口和部分开发日志保留英文。
- 两版的差异、翻译维护流程和接口说明见 [TRANSLATION.md](TRANSLATION.md)。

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
