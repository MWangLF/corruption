# Corruption（中文版 · 适配版）

一款《最终幻想 XIV》的 Dalamud（卫月）插件。仅限 18+ 用户。

> 本仓库是 [RaylaPetal/corruption](https://github.com/RaylaPetal/corruption) 的中文翻译分支（fork）。
> 当前为 **`compat` 适配分支**，适配版 **0.3.9.3** 基于上游稳定版 **0.3.9.0**，保留 Cummy 联动并支持 Slappy 的痕迹、滴落和清理同步。
> 界面、提示和插件说明已翻译为简体中文。仅需上游玩法的玩家可以选择 [纯汉化版 `main`](https://github.com/MWangLF/corruption/tree/main)。
> [英文原文](README.en.md) · [汉化与上游同步说明](TRANSLATION.md) · [AGPL-3.0 许可证](LICENSE.md)

## 安装

在游戏中输入 `/xlsettings`，进入 **Experimental（实验性功能）→ Custom Plugin Repositories（自定义插件仓库）**，添加以下地址。

```text
https://raw.githubusercontent.com/MWangLF/corruption/main/repo.json
```

保存并刷新仓库，在 `/xlplugins` 搜索 `Corruption`。同一个订阅地址提供两个正式下载项目，**只启用其中一个**，无需开启测试版。

| 卫月中的名称 | 分支 | 适合谁 | 正式下载 |
|---|---|---|---|
| **Corruption（中文版）** | [main](https://github.com/MWangLF/corruption/tree/main) | 希望保留上游玩法，或使用原有 Cummy 联动 | [纯汉化版 ZIP](https://github.com/MWangLF/corruption/releases/download/latest/latest.zip) |
| **Corruption（中文版 · 适配版）** | [compat](https://github.com/MWangLF/corruption/tree/compat) | 还需要 Slappy 的痕迹、滴落和清理同步 | [适配版 ZIP](https://github.com/MWangLF/corruption/releases/download/compat/latest.zip) |

> 纯汉化版沿用英文原版的内部名称 `Corruption`，适配版使用 `CorruptionCompat`。两版共用设置、角色等级、经验、表演选择和备份。切换前请先停用当前版本，包括开发插件。首次升级前建议备份 `Corruption.json` 和 `Corruption/` 目录。

[纯汉化版发布页](https://github.com/MWangLF/corruption/releases/tag/latest) 和 [适配版发布页](https://github.com/MWangLF/corruption/releases/tag/compat) 各自更新一个 `latest.zip`。请按发布页标题选择版本。每个分支的根目录也保留对应的 [latest.zip](latest.zip) 和 [version.txt](version.txt)。卫月按版本号检查更新。同号修订如需手动重装，请先备份并保留配置。

## 使用

先安装 **Penumbra** 和 **SimpleHeels**，通过 **Lightless** 等同步服务与伙伴同步。Corruption 通过 SimpleHeels 标签识别伙伴，无需另外配对。角色进度保存在本机。

1. 输入 `/corr`，按首次引导完成角色设置。难度、衰减、性格和特质等选项会在确认后锁定。
2. 进入 **表演**，先勾选 Penumbra 文件夹，再选择要计入场景的动画模组。可以单独排除不想计入的动作。
3. 与同样安装了 Corruption 的伙伴保持在 3 米内，分别循环播放各自选中的动作。双方看到对方的动作并持续满足条件 10 秒后，开始获得经验和兴奋度。两人可以使用不同的动作。
4. 如果没有获得经验，输入 `/corr hud` 查看尚未满足的条件。也可以在 **表演** 中指定允许单人计入的模组，单人场景按一半经验结算，每天有时长限制。

### 常用功能

- **档案**显示当前等级、称号和最近一次场景总结。达到 100 级后可以转生，获得永久经验加成。
- **目标与商店**提供每日目标、每周目标和成就。签到及参与场景可获得货币，用于兑换道具、称号和加成。
- **附近**列出已同步的伙伴和共同记录。双方互相选择建立羁绊后，可以随相处时间解锁加成。
- **名牌**可以调整显示文字、字号和高度。`{title}` 显示称号，`{prestige}` 显示转生星数，`{personality}` 显示性格。
- **设置**可以调整安全词、窗口和提醒，按需启用怀孕、Glamourer 外观、Moodles 状态和 Intiface Central 玩具联动。可在备份区导出或导入当前角色的进度。

### 常用命令

| 命令 | 作用 |
|---|---|
| `/corr` | 打开或关闭主窗口 |
| `/corr hud` | 显示或隐藏场景悬浮窗 |
| `/corr plate` | 显示或隐藏名牌文字 |
| `/corr hide` | 切换隐藏状态，隐藏时不结算场景收益 |
| `/corr pause` | 立即暂停场景经验和兴奋度增长，默认安全词快捷键为 `Ctrl + Shift + End` |
| `/corr resume` | 解除暂停 |
| `/corr climax` | 在满足场景、兴奋度和冷却条件时手动高潮 |
| `/corr prestige` | 查看转生条件和确认提示 |
| `/corr changelog` | 查看更新记录 |

## Cummy 与 Slappy 联动

两版都支持 [Cummy](https://github.com/RaylaPetal/cummy) 和原有插件 API v2。只需要同步本人高潮、互动兴奋度或受孕判定时，纯汉化版即可使用。要同步 Slappy 的体表痕迹、内射、滴落和清理，请安装 **Corruption（中文版 · 适配版）**。

1. 安装 [Slappy & Grabby（中文版 · UI重做版）](https://github.com/MWangLF/SlappyGrabby/tree/ui-purple) 0.1.1275 或更新版本。下文简称 Slappy。
2. 在 `/corr` 的 **设置 → 其他插件** 中为当前角色开启「允许其他插件控制 Corruption」。此授权适用于其他插件的写入请求，默认关闭。
3. 在适配版的 **设置 → 痕迹与滴落来源** 中选择「自动」，保持「伙伴高潮时获得叠层」开启。
4. 输入 `/slappy settings`，在 **通用 → Corruption 联动** 中开启「向兼容版同步痕迹和滴落」。如需受孕判定，还需单独开启对应选项并完成角色的生育设置。

自动模式优先使用 Cummy。Cummy 未运行且 Slappy 接收条件满足时，底部显示绿色 **Slappy**，悬停可查看接管提示。Cummy 状态不明时不会补判。Slappy 的清理只移除表面记录，滴落按部位单独计时。舔舐等 Cummy 专属功能仍需 Cummy。

## 关于汉化

- 主窗口、首次引导、悬浮窗、名牌、目标、成就、道具、称号及特质说明均内置简体中文，无需额外汉化补丁。
- 插件命令、配置键、IPC 名称和同步标签保持原样，方便与英文原版互通。代码注释和部分开发日志保留英文。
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

感谢原作者 Rayla Petal 和上游项目 [Corruption](https://github.com/RaylaPetal/corruption)，以及 PoseKit、CoPose、Oathbound、KamiToolKit、Penumbra 和各联动插件的开发者。中文翻译与适配由 [MWangLF](https://github.com/MWangLF) 维护。完整致谢见 [英文原文](README.en.md#credits-and-licence)。
