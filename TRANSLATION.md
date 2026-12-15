# Corruption 汉化与上游同步

[上游源码](https://github.com/RaylaPetal/corruption) · [英文说明](README.en.md) · [中文安装指南](README.md)

## 分支与版本

| 分支 | 卫月显示名称 | 内部名称 | 正式标签 |
|---|---|---|---|
| `main` | Corruption（中文版） | `Corruption` | `zh-v` 加四段版本号 |
| `compat` | Corruption（中文版 · 适配版） | `CorruptionCompat` | `compat-v` 加四段版本号 |

纯汉化版跟随上游稳定版。当前上游基线为 0.3.9.0，已发布的中文版 0.3.9.1 包含字体和共享存档修复，保留该版本以避免降级。后续在上游版本允许时恢复与上游同号。纯汉化版仅更新翻译或清单时，可在发布标签末尾增加 `-r2` 等修订标记，不覆盖旧附件，注明同号需要手动更新。适配版使用独立、递增的第四段修订号。

## 翻译范围

- 在 `Corruption/Windows/` 核对主窗口、首次引导、设置和悬停提示。同步检查悬浮窗、聊天通知、名牌和插件清单中的文字。
- 在 `Corruption.Core/` 核对目标、成就、物品、称号、性格及特质的显示名称和说明。保留英文标识符、配置键、格式占位符及富文本控制符。
- 保留 `/corr` 及其参数、原版 IPC 名称、返回值和 SimpleHeels 的五种标签。更新 `README.en.md` 时使用对应上游版本的原文，中文版安装链接始终指向本仓库。

## 同步与验证

1. 核对上游的最新正式标签和变更记录，分别比较 `main` 与 `compat`。先在纯汉化版同步上游玩法与中文文本，再将相同改动合入适配版。保留各自的程序集名称和扩展边界。
2. 按 [构建步骤](README.md#源码与构建) 更新子模块、编译并运行测试。用模拟角色在两个版本间交替读取、保存和恢复，检查 `Corruption.json`、`Corruption/progress.json`、`Corruption/acts.json` 和 `Corruption/backups/`。适配版的来源偏好与去重记录单独存在 `CorruptionCompat/`。
3. 检查发布包中的 DLL、同名 JSON、程序集版本与卫月 API 等级。使用独立标签分别上传 ZIP，验证公开下载、校验值和包内文件，再更新 [正式订阅索引](https://raw.githubusercontent.com/MWangLF/corruption/main/repo.json)。按 `InternalName` 区分条目，每个条目的安装和更新都指向自己的正式包。

## 适配版接口

两版均保留 [Corruption API v2](README.en.md#plugin-api)。只有 `compat` 注册 `Corruption.ExposureApiVersion()` 和 `Corruption.ReportExposure(string json)`。扩展版本为 1，接收 `layer`、`creampie`、`drip-end`、`clean`、`reset`，单个 JSON 最大为 2048 个 UTF-8 字节。调用须在框架线程执行，遵守当前角色的授权、暂停及隐藏状态。

自动模式优先使用 Cummy。只有确认 Cummy 未运行时，才允许 Slappy 接管。扩展拒绝、超时或返回结果不明时，不重复调用 `Breed`。事件与同一伙伴的有效场景标签匹配后才结算对应场景奖励。插件名称本身无法验证调用者身份，请只使用可信插件。
