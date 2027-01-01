# Corruption 汉化与上游同步

[上游源码](https://github.com/RaylaPetal/corruption) · [英文说明](README.en.md) · [中文安装指南](README.md)

## 分支与版本

| 分支 | 状态 | 卫月显示名称 | 内部名称 | 固定 Release | 附件 |
|---|---|---|---|---|---|
| `main` | **持续维护** | Corruption（中文版） | `Corruption` | [latest](https://github.com/MWangLF/corruption/releases/tag/latest) | `latest.zip` |
| `compat` | 已停用归档 | Corruption（中文版 · 适配版） | `CorruptionCompat` | [compat](https://github.com/MWangLF/corruption/releases/tag/compat) | `latest.zip`（归档） |

中文版（`main`）版本号完整跟随上游稳定版。当前上游基线为 **0.4.5.0**，`main` 中文版已同步至 0.4.5.0（内置原生 Slappy & Grabby / Cummy 联动、多人场景与边缘控制、孕期照料与分娩产程、防篡改存档密封 `SaveSeal`、API v3 等全部更新）。历史 0.3.9.1 包含字体和共享存档修复，作为历史修订保留。

由于上游 0.4.5.0 起已原生支持 Slappy & Grabby，旧适配版 `compat`（停留在 `0.4.1.1`）已正式停用并从 `main/repo.json` 移除，原分支与发布页仅保留历史归档。`main` 中保留了与 `CorruptionCompat` 的双启保护，防止旧适配版玩家迁移时误同时启用。

## 翻译范围

- 在 `Corruption/Windows/` 核对主窗口、首次引导、设置和悬停提示。同步检查悬浮窗、聊天通知、名牌和插件清单中的文字。
- 在 `Corruption.Core/` 核对目标、成就、物品、称号、性格及特质的显示名称和说明。保留英文标识符、配置键、格式占位符及富文本控制符。
- 保留 `/corr` 及其参数、原版 IPC 名称、返回值和 SimpleHeels 的同步标签格式（核心五种，以及新增的羁绊、信号与落点标签）。更新 `README.en.md` 时使用对应上游版本的原文，中文版安装链接始终指向本仓库。

## 同步与验证

1. 核对上游的最新正式标签和变更记录，在 `main` 分支合并上游改动并补齐简体中文翻译，保持本地中文字体修复、共享存档与双启保护、IPC 失败回滚及滚动发布配置。
2. 按 [构建步骤](README.md#源码与构建) 更新子模块、编译 Release 并运行全部单元测试。
3. 验证 DLL、同名 JSON、程序集版本、卫月 API 等级及 ZIP 文件清单（包括 `sounds/*.wav` 与 `sounds/CREDITS.txt`）。把 `Corruption/bin/x64/Release/Corruption/latest.zip` 复制到仓库根目录的 `latest.zip`，将 `version.txt` 写为同一四段版本号，随源码一起提交到 `main`。不要逐版本新建 Release。
4. 推送 `main` 会触发 **Publish Corruption**（也可手动触发）。工作流使用 `.github/publish.py` 校验 `main` 的包与版本号，仅在摘要变化时替换 `latest` 发布页的 `latest.zip` 及更新 `latest` 标签，校验成功后更新 [main/repo.json](https://raw.githubusercontent.com/MWangLF/corruption/main/repo.json)。订阅地址保持不变，下载链接带版本号和摘要前缀以避免同号修订读到旧缓存。
5. 发布页说明末尾的隐藏注释 `<!-- downloads-before: ... -->` 保存历史下载次数，请保留。工作流每六小时同步累计下载量，也可手动运行。发布失败时先核对 `version.txt`、`latest.zip` 与工作流日志，再重新运行。

## 历史适配版接口（已停用归档）

当前 `main` 提供标准 [Corruption API v3](README.en.md#plugin-api)（含向后兼容 v2 能力）。已停用归档的 `compat`（`0.4.1.1`）曾额外注册 `Corruption.ExposureApiVersion()` 与 `Corruption.ReportExposure(string json)` 用于接收定制 `GrabbySlappyUI` 的痕迹/内射/滴落事件推送，现已由上游原生 Slappy & Grabby 联动取代。
