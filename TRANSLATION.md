# Corruption 汉化与上游同步

[上游源码](https://github.com/RaylaPetal/corruption) · [英文说明](README.en.md) · [中文安装指南](README.md)

## 分支与版本

| 分支 | 卫月显示名称 | 内部名称 | 固定 Release | 附件 |
|---|---|---|---|---|
| `main` | Corruption（中文版） | `Corruption` | [latest](https://github.com/MWangLF/corruption/releases/tag/latest) | `latest.zip` |
| `compat` | Corruption（中文版 · 适配版） | `CorruptionCompat` | [compat](https://github.com/MWangLF/corruption/releases/tag/compat) | `latest.zip` |

纯汉化版跟随上游稳定版。当前上游基线为 **0.4.5.0**，`main` 中文版已同步至 0.4.5.0（内置原生 Slappy & Grabby / Cummy 联动、多人场景与边缘控制、孕期照料与分娩产程、防篡改存档密封 `SaveSeal`、API v3 等全部更新）。历史 0.3.9.1 包含字体和共享存档修复，作为历史修订保留。后续继续跟随上游稳定版。适配版 `compat` 当前仍停留在 **0.4.1.1**（基于上游 0.4.1.0 + Slappy 扩展），待后续单独同步；在 `compat` 同步至 0.4.5.x 前，请勿在两版间反复切回写同一角色的已密封 `progress.json`。

## 翻译范围

- 在 `Corruption/Windows/` 核对主窗口、首次引导、设置和悬停提示。同步检查悬浮窗、聊天通知、名牌和插件清单中的文字。
- 在 `Corruption.Core/` 核对目标、成就、物品、称号、性格及特质的显示名称和说明。保留英文标识符、配置键、格式占位符及富文本控制符。
- 保留 `/corr` 及其参数、原版 IPC 名称、返回值和 SimpleHeels 的同步标签格式（核心五种，以及新增的羁绊、信号与落点标签）。更新 `README.en.md` 时使用对应上游版本的原文，中文版安装链接始终指向本仓库。

## 同步与验证

1. 核对上游的最新正式标签和变更记录，分别比较 `main` 与 `compat`。先在纯汉化版同步上游玩法与中文文本，再将相同改动合入适配版。保留各自的程序集名称和扩展边界。
2. 按 [构建步骤](README.md#源码与构建) 更新子模块、编译并运行测试。用模拟角色在两个版本间交替读取、保存和恢复，检查 `Corruption.json`、`Corruption/progress.json`、`Corruption/acts.json` 和 `Corruption/backups/`。适配版的来源偏好与去重记录单独存在 `CorruptionCompat/`。
3. 验证 DLL、同名 JSON、程序集版本、卫月 API 等级及 ZIP 文件清单。把 `Corruption/bin/x64/Release/<内部名称>/latest.zip` 复制到对应分支根目录的 `latest.zip`，将 `version.txt` 写为同一四段版本号，随源码一起提交到对应分支。不要将两个包放在同一分支，也不要逐版本创建 Release。
4. 推送任一分支的安装包或版本文件会触发 **Publish Corruption**。工作流使用 `main` 上的 `.github/publish.py` 检查两个包，分别校验两个发布页。仅在摘要变化时替换该版本的 `latest.zip` 及更新对应标签，校验成功后更新 [main/repo.json](https://raw.githubusercontent.com/MWangLF/corruption/main/repo.json)。订阅地址保持不变。下载链接带版本号和摘要前缀，避免同号修订读到旧缓存。
5. 每个版本只维护自己的固定发布页。同名附件的下载地址由标签区分，分别为 `releases/download/latest/latest.zip` 和 `releases/download/compat/latest.zip`。`compat` 同时是分支名和标签名，操作 Git 时使用 `refs/heads/compat` 或 `refs/tags/compat` 指明目标。每页说明末尾的隐藏注释保存该版本的历史下载次数，请保留。工作流每六小时同步累计下载量，也可手动运行。发布失败时先核对两个分支的文件与工作流日志，再重新运行。历史文件可从对应的 Git 提交取回。

## 适配版接口

两版均保留 [Corruption API v2](README.en.md#plugin-api)。只有 `compat` 注册 `Corruption.ExposureApiVersion()` 和 `Corruption.ReportExposure(string json)`。扩展版本为 1，接收 `layer`、`creampie`、`drip-end`、`clean`、`reset`，单个 JSON 最大为 2048 个 UTF-8 字节。调用须在框架线程执行，遵守当前角色的授权、暂停及隐藏状态。

自动模式优先使用 Cummy。只有确认 Cummy 未运行时，才允许 Slappy 接管。扩展拒绝、超时或返回结果不明时，不重复调用 `Breed`。事件与同一伙伴的有效场景标签匹配后才结算对应场景奖励。插件名称本身无法验证调用者身份，请只使用可信插件。
