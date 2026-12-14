namespace Corruption.Core;

/// One release's notes, as players read them.
public sealed record ChangelogEntry(string Version, IReadOnlyList<string> Notes);

/// What changed in each release, shown once after an update. Add the new release at the top of Entries, with the
/// version it ships as in Corruption.csproj.
public static class Changelog
{
    public static readonly IReadOnlyList<ChangelogEntry> Entries =
    [
        new("0.3.9.0",
        [
            "更安全的存档：进度现在会完整写入磁盘后才替换旧文件，所以保存途中崩溃或断电不会把它抹掉。",
            "每日备份：每天保留一份进度副本，存最近 7 天。若存档损坏或丢失，最新的可用备份会自动载入，并告知你它来自哪一天。",
            "导出与导入：设置里新增「备份」卡片。导出把本角色的进度存到你选的文件；导入会先显示将要变动的内容，再把它载入。当前进度会先备份。新角色可直接在初始设置界面导入。",
        ]),
        new("0.3.8.0",
        [
            "Sins：能买的东西更多了，价格也更贵。道具贵约四分之一，升级、目标和一起高潮的收益略降。每日签到和场景时长的收益与以前相同。",
            "商店称号：现在有十个，400 到 10,000 Sins。新增：罪人、异端（重掷半价）、名妓（场景时间 ×1.4 Sins）、亵渎者（物品更持久）和堕落天使（增益更便宜，需要一颗星）。不洁是 10,000 的顶级称号。已买到的称号永久归你。",
            "增益：在商店购买等级，每级 +2% 场景经验值。每级都比上一级更贵，转生会重置它们。",
            "目标：在目标页重掷一个未完成的每日目标。每天第一次重掷花 40 Sins，之后每次价格翻倍。",
            "赦免：要离开一阵？花 200 Sins 买 3 天不消退，最多 14 天，之后衰减仍按原定时间开始。仅在开启衰减时可用。",
            "「大手笔」现在需要花掉 3,000 Sins。已获得的人仍然保留。",
        ]),
        new("0.3.7.0",
        [
            "Cummy：伙伴的高潮现在能正确落在躺下或弯腰的身体上，不再只认站姿，所以仰躺时会落在正面。",
            "Cummy：正对你嘴部的高潮会优先落在嘴上，所以 69 会射在脸上而不是背上。",
            "Cummy：身体构造未设置、且阴茎已隐藏的伙伴，现在会从其阴道瞄准。",
        ]),
        new("0.3.6.9",
        [
            "欢迎：现在可以用 X 或「以后」关闭欢迎窗口。它会一直关着直到你下次登录，「完成设置」可再打开。",
        ]),
        new("0.3.6.8",
        [
            "怀孕：怀孕期间可在「设置 > 怀孕」里改「我能播种」。「我能携带」也会显示，但在怀孕结束前保持锁定。",
        ]),
        new("0.3.6.7",
        [
            "表演：伙伴通过 BypassEmote 播放表演时，现在会显示为正在表演，所以你这边也能获得场景收益。双方都需要这个版本。",
        ]),
        new("0.3.6.6",
        [
            "表演：当 BypassEmote 的副本放在其他种族回退使用的基础文件上时也能识别，例如通过 /mandervilledance。",
        ]),
        new("0.3.6.5",
        [
            "表演：通过 BypassEmote 播放的动画现在也计入。被复制到其他表情动作（如 /lean）里的所选 mod 动画，会被识别为原动画。",
        ]),
        new("0.3.6.4",
        [
            "表演：只要没有场景在产生收益，「复制详情」就会出现在场景卡片上，这样你总能把 Corruption 看到的内容发出来，即使它找不到原因。",
        ]),
        new("0.3.6.3",
        [
            "表演：所选 mod 的动画播放了却不计入时，场景卡片会说明原因，「复制详情」会复制写 bug 报告所需的内容。",
            "现在更新后一定会显示更新日志，即使某个测试版已把更新的版本标为已读。",
        ]),
        new("0.3.6.2",
        [
            "Moodles：任务结束或其他清空状态的情况之后，Corruption 的状态会在几秒内自动恢复。任务进行中则保持关闭。",
        ]),
        new("0.3.6.1",
        [
            "Moodles：「已怀孕」状态现在会写出父亲的名字，例如「怀着 Bob Smith 的孩子」。能看到你 Moodles 的人都能读到。",
            "孕肚：携带方可在「设置 > 怀孕」里选 Glamourer 设计或 Penumbra mod。确认怀孕后整个孕期都会挂着，分娩时卸下。不需要开启层级外观。",
            "开启层级外观时，层级外观里某个孕期的专属外观仍会在该孕期取代孕肚。",
            "这份更新日志：每次更新后显示一次，/corr changelog 可随时打开。",
        ]),
    ];

    /// The newest release with notes.
    public static string Latest => Entries[0].Version;

    /// The releases newer than the last one seen, newest first. With nothing seen yet, or a seen release newer than any
    /// here (left by a test build), just the newest.
    public static IReadOnlyList<ChangelogEntry> Unseen(string? lastSeen)
    {
        if (!System.Version.TryParse(lastSeen, out var seen) || seen > System.Version.Parse(Latest)) return [Entries[0]];
        return Entries.Where(e => System.Version.Parse(e.Version) > seen).ToList();
    }
}
