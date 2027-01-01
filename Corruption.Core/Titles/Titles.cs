using System.Text.RegularExpressions;

namespace Corruption.Core;

/// Where a title comes from. Also how the picker groups it and what colour it shows in.
public enum TitleSource { Level, Prestige, Achievement, Hidden, Moon, Shop }

/// <param name="Id">Stored in saves and sent in the title tag: never rename one.</param>
/// <param name="HowTo">How to get it, for the picker.</param>
/// <param name="Effect">What it does, for the picker and popups. Empty for a cosmetic title.</param>
/// <param name="Achievement">The achievement that unlocks it, for achievement, hidden and moon titles.</param>
public sealed record TitleDef(string Id, string Name, TitleSource Source, string HowTo, string Effect, Modifiers Bonus,
    int Level = 0, int Stars = 0, string? Achievement = null, int Price = 0)
{
    public bool IsCosmetic => Effect.Length == 0;
}

/// One character's titles. Stored in the save.
public sealed class TitleSave
{
    public HashSet<string> Unlocked { get; set; } = [];

    /// The equipped title's id, or null for none.
    public string? Equipped { get; set; }

    /// True once titles already earned before this version have been unlocked, which happens once and silently.
    public bool Initialized { get; set; }
}

public static partial class TitleCatalog
{
    private static TitleDef Level(string id, string name, int level, double xp)
        => new(id, name, TitleSource.Level, $"达到 {level}", $"场景经验 ×{xp:0.##}", new Modifiers { TickXp = xp }, Level: level);

    private static TitleDef Earned(string achievement, string name, string effect, Modifiers bonus, TitleSource source = TitleSource.Achievement)
        => new(achievement, name, source, "", effect, bonus, Achievement: achievement);

    /// <paramref name="stars"/>: stars needed before it can be bought.
    private static TitleDef Shop(string id, string name, int price, string effect, Modifiers bonus, int stars = 0)
        => new(id, name, TitleSource.Shop,
            stars > 0 ? $"商店售价：{price} Sins，需 {StarText(stars)}" : $"商店售价：{price} Sins",
            effect, bonus, Stars: stars, Price: price);

    public static string StarText(int stars) => stars == 1 ? "1 颗星" : $"{stars} 颗星";

    public static readonly IReadOnlyList<TitleDef> All =
    [
        Level("lv_10", "轻佻", 10, 1.01),
        Level("lv_25", "浪荡子", 25, 1.02),
        Level("lv_50", "享乐者", 50, 1.03),
        Level("lv_75", "放荡者", 75, 1.04),
        Level("lv_100", "不知悔改", 100, 1.05),

        new("star_1", "重生", TitleSource.Prestige, "转生一次", "场景经验 ×1.02", new Modifiers { TickXp = 1.02 }, Stars: 1),
        new("star_10", "星陨", TitleSource.Prestige, "达到 10 星", "场景经验 ×1.06", new Modifiers { TickXp = 1.06 }, Stars: 10),
        new("star_11", "永恒", TitleSource.Prestige, "达到 11 星", "", Modifiers.None, Stars: 11),

        Earned("first_taste", "初次品尝", "", Modifiers.None),
        Earned("expecting", "待产", "", Modifiers.None),
        Earned("worked_up", "被撩起", "兴奋度累积 ×1.05", new Modifiers { Arousal = 1.05 }),
        Earned("edged", "临界", "从 80 起兴奋度累积 ×0.9", new Modifiers { HighArousal = 0.9 }),
        Earned("well_travelled", "见多识广", "与陌生人的首次场景经验 ×2", new Modifiers { FirstPartnerXp = 2 }),
        Earned("well_travelled_2", "见多识广 II", "与陌生人的首次场景经验 ×2.5", new Modifiers { FirstPartnerXp = 2.5 }),
        Earned("well_travelled_3", "见多识广 III", "与陌生人的首次场景经验 ×3", new Modifiers { FirstPartnerXp = 3 }),
        Earned("collector", "收藏家", "新动画经验值 ×2", new Modifiers { FirstActXp = 2 }),
        Earned("shameless", "无耻", "观看者加成最高 ×1.6", new Modifiers { WatcherCap = 1.6 }),
        Earned("shameless_2", "无耻 II", "观看者加成最高 ×1.7", new Modifiers { WatcherCap = 1.7 }),
        Earned("shameless_3", "无耻 III", "观看者加成最高 ×1.8", new Modifiers { WatcherCap = 1.8 }),
        Earned("habit", "习惯", "连续加成最高 ×1.35", new Modifiers { StreakCap = 1.35 }),
        Earned("fallen", "堕落", "场景经验 ×1.03", new Modifiers { TickXp = 1.03 }),
        Earned("fallen_star", "陨落之星", "场景经验 ×1.05", new Modifiers { TickXp = 1.05 }),
        Earned("insatiable", "欲求不满", "不应期 ×0.75", new Modifiers { Refractory = 0.75 }),
        Earned("insatiable_2", "欲求不满 II", "不应期 ×0.65", new Modifiers { Refractory = 0.65 }),
        Earned("insatiable_3", "欲求不满 III", "不应期 ×0.55", new Modifiers { Refractory = 0.55 }),
        Earned("painted", "沾染", "标记加成最高 ×1.35", new Modifiers { MarkedCap = 1.35 }),
        Earned("cum_dump", "精液桶", "标记加成最高 ×1.4", new Modifiers { MarkedCap = 1.4 }),
        Earned("generous", "大方", "伙伴的高潮会按 75% 给你经验值", new Modifiers { PartnerClimaxShare = 0.75 }),
        Earned("devoted", "忠诚", "与羁绊共处时间 ×1.2", new Modifiers { BondTime = 1.2 }),
        Earned("soulmates", "灵魂伴侣", "一起高潮经验值和 Sins ×2", new Modifiers { TogetherPay = 2 }),
        Earned("brood_mother", "育种之母", "你的受孕几率 ×1.25", new Modifiers { ConceptionOwn = 1.25 }),
        Earned("sire", "播种之父", "伙伴与你受孕几率 ×1.15", new Modifiers { ConceptionPartner = 1.15 }),
        Earned("labour_of_love", "爱的结晶", "生育 Sins ×1.5", new Modifiers { BirthSins = 1.5 }),
        Earned("big_spender", "挥金如土", "商店物品便宜 5%", new Modifiers { ItemPrice = 0.95 }),
        Earned("devout", "虔诚", "每日签到 +10 Sins", new Modifiers { CheckInBonus = 10 }),

        Earned("marathon", "马拉松", "疲劳推迟 5 分钟开始", new Modifiers { FatigueGraceMinutes = 5 }, TitleSource.Hidden),
        Earned("crowd_pleaser", "取悦大众", "每个观看者 ×1.25", new Modifiers { WatcherCount = 1.25 }, TitleSource.Hidden),
        Earned("in_sync", "同频", "一起高潮在 60 秒内都算数", new Modifiers { TogetherSeconds = 60 }, TitleSource.Hidden),
        Earned("glutton", "贪嘴", "嘴馋 Sins ×2", new Modifiers { CravingSins = 2 }, TitleSource.Hidden),

        Earned("moon_touched", "受月所触", "满月期间场景经验 ×1.08", new Modifiers { FullMoonTickXp = 1.08 }, TitleSource.Moon),

        Earned("self_love", "自慰", "每天多 5 分钟单人时长", new Modifiers { SoloBudgetMinutes = 5 }),
        Earned("hands_on", "亲手", "单人高潮经验 ×1.5", new Modifiers { SoloClimaxXp = 1.5 }),
        Earned("self_sufficient", "自给自足", "单人场景经验 ×1.2", new Modifiers { SoloTickXp = 1.2 }),
        Earned("me_time", "独处时光", "每天多 15 分钟单人时长", new Modifiers { SoloBudgetMinutes = 15 }),
        Earned("cleanup_crew", "清理小队", "舔干净伙伴经验值 ×2", new Modifiers { LickXp = 2 }),
        Earned("drenched", "湿透", "标记加成最高 ×1.45", new Modifiers { MarkedCap = 1.45 }),
        Earned("head_to_toe", "从头到脚", "每层佩戴加 4% 而非 3%", new Modifiers { MarkedPerLayer = 0.04 }),
        Earned("glazed", "满面精光", "面部叠层按三倍计算，而非两倍", new Modifiers { FaceWeight = 3 }),
        Earned("filled", "灌满", "内射经验 ×1.5", new Modifiers { CreampieXp = 1.5 }),
        Earned("both_ways", "双向", "每个正在滴落的洞按 4 层计算，而非 3 层", new Modifiers { HoleStages = 4 }),
        Earned("seconds", "余滴", "在还在滴落时再次被内射会获得 10 兴奋度", new Modifiers { RefreshArousal = 10 }),
        Earned("well_bred", "良种", "你的受孕几率 ×1.1", new Modifiers { ConceptionOwn = 1.1 }),
        Earned("mouthful", "满口", "舔干净伙伴经验值 ×1.5", new Modifiers { LickXp = 1.5 }),
        Earned("balls_deep", "深入到底", "内射经验 ×1.25", new Modifiers { CreampieXp = 1.25 }),
        Earned("jackhammer", "打桩机", "不应期 ×0.9", new Modifiers { Refractory = 0.9 }),
        Earned("inseparable", "如胶似漆", "与羁绊伙伴共处时间按 ×1.1 计入羁绊", new Modifiers { BondTime = 1.1 }),
        Earned("full_service", "全套服务", "你的高潮经验 ×1.1", new Modifiers { ClimaxXp = 1.1 }, TitleSource.Hidden),
        Earned("caught_in_the_act", "当场被抓", "单人场景观看者 ×1.5", new Modifiers { SoloWatcherCount = 1.5 }, TitleSource.Hidden),

        // After a birth. Just for show.
        Earned("first_drop", "第一滴", "", Modifiers.None),
        Earned("dairy", "乳牛", "", Modifiers.None),
        Earned("wet_nurse", "乳母", "", Modifiers.None),
        Earned("milkmaid", "挤奶工", "", Modifiers.None),
        Earned("double_trouble", "双倍惊喜", "", Modifiers.None),
        Earned("big_family", "大家庭", "", Modifiers.None),
        Earned("dynasty", "开枝散叶", "", Modifiers.None),
        Earned("doting", "悉心呵护", "", Modifiers.None),
        Earned("deep_breaths", "深呼吸", "", Modifiers.None),
        Earned("a_hand_to_hold", "执手相伴", "", Modifiers.None),
        Earned("little_kicker", "小小胎动", "", Modifiers.None),
        Earned("felt_that", "感受到了", "", Modifiers.None),
        Earned("good_hands", "温柔之手", "", Modifiers.None),

        // Groups, the stage and shared moments. Just for show.
        Earned("threes_company", "三人成行", "", Modifiers.None),
        Earned("pile", "欢聚一堂", "", Modifiers.None),
        Earned("regular", "常客", "", Modifiers.None),
        Earned("front_row", "前排观众", "", Modifiers.None),
        Earned("patron", "捧场常客", "", Modifiers.None),
        Earned("in_chorus", "齐声共鸣", "", Modifiers.None),
        Earned("crescendo", "渐入高潮", "", Modifiers.None),
        Earned("encore", "安可", "", Modifiers.None),

        // Edging. Just for show: the charge is its own reward.
        Earned("worth_the_wait", "不负等待", "", Modifiers.None),
        Earned("slow_burn", "慢火煎熬", "", Modifiers.None),
        Earned("patience", "耐心十足", "", Modifiers.None),
        Earned("iron_will", "钢铁意志", "", Modifiers.None),

        Shop("shop_tease", "挑逗", 400, "/corr climax 从 60 兴奋度即可触发", new Modifiers { ManualClimaxMinimum = 60 }),
        Shop("shop_harlot", "名妓", 1200, "场景时间 Sins ×1.25", new Modifiers { SceneSins = 1.25 }),
        Shop("shop_tireless", "不倦", 800, "疲劳推迟 3 分钟开始", new Modifiers { FatigueGraceMinutes = 3 }),
        Shop("shop_unholy", "不洁", 10000, "", Modifiers.None),
        Shop("shop_lone_wolf", "独狼", 1000, "单人场景兴奋度累积 ×1.15", new Modifiers { SoloArousal = 1.15 }),
        Shop("shop_sinner", "罪人", 1500, "", Modifiers.None),
        Shop("shop_heretic", "异端", 2500, "目标重掷费用减半", new Modifiers { RerollPrice = 0.5 }),
        Shop("shop_courtesan", "花魁", 3000, "场景时间 Sins ×1.4", new Modifiers { SceneSins = 1.4 }),
        Shop("shop_profane", "亵渎者", 4000, "限时物品持续 ×1.15", new Modifiers { ItemDuration = 1.15 }),
        Shop("shop_fallen_angel", "堕落天使", 6000, "增益等级花费降低 20%", new Modifiers { IndulgencePrice = 0.8 }, stars: 1),
    ];

    public const string Unholy = "shop_unholy";
    public const string Sinner = "shop_sinner";

    public static TitleDef? Find(string? id) => id is null ? null : All.FirstOrDefault(t => t.Id == id);

    [GeneratedRegex("^[a-z0-9_]{1,24}$")]
    private static partial Regex IdPattern();

    /// Ids are sent in a tag, so they're kept short and plain.
    public static bool IsValidId(string? id) => id is not null && IdPattern().IsMatch(id);

    /// How to get a title. Achievement titles take their achievement's own condition.
    public static string HowTo(TitleDef title)
        => title.Achievement is { } id && GoalCatalog.FindAchievement(id) is { } achievement ? achievement.Text : title.HowTo;
}

public static class TitleRules
{
    /// Where Edged's slower arousal starts.
    public const double HighArousal = 80;
}

/// Unlocking, buying and equipping titles, and the equipped one's bonus, for one character.
public static class TitleBook
{
    public static bool IsUnlocked(CharacterSave save, string id) => save.Titles.Unlocked.Contains(id);

    public static TitleDef? Equipped(CharacterSave save)
        => save.Titles.Equipped is { } id && IsUnlocked(save, id) ? TitleCatalog.Find(id) : null;

    public static Modifiers Bonus(CharacterSave save) => Equipped(save)?.Bonus ?? Modifiers.None;

    /// Whether the character has earned a title that isn't bought. Prestige means level 100 was reached once.
    private static bool Earned(CharacterSave save, TitleDef title) => title.Source switch
    {
        TitleSource.Level => save.Level >= title.Level || save.Prestige > 0,
        TitleSource.Prestige => save.Prestige >= title.Stars,
        TitleSource.Shop => false,
        _ => title.Achievement is { } id && save.Goals.Achievements.Contains(id),
    };

    /// Unlocks everything newly earned and returns it. The first time, it unlocks what was earned before titles existed
    /// and returns nothing, so there are no popups for it.
    public static IReadOnlyList<TitleDef> Sync(CharacterSave save)
    {
        var unlocked = new List<TitleDef>();
        foreach (var title in TitleCatalog.All)
            if (!IsUnlocked(save, title.Id) && Earned(save, title) && save.Titles.Unlocked.Add(title.Id))
                unlocked.Add(title);

        if (save.Titles.Initialized) return unlocked;
        save.Titles.Initialized = true;
        return [];
    }

    /// Why a shop title can't be bought right now, or null when it can.
    public static string? BuyRefusal(CharacterSave save, TitleDef title)
        => title.Source != TitleSource.Shop ? "那个称号不卖。"
            : IsUnlocked(save, title.Id) ? "你已经拥有它。"
            : save.Prestige < title.Stars ? $"「{title.Name}」需要 {TitleCatalog.StarText(title.Stars)}才能购买。"
            : save.Wallet.Sins < title.Price ? $"购买该称号还需要 {title.Price - save.Wallet.Sins} Sins。"
            : null;

    /// Buys a shop title for good. False, with nothing taken, when refused.
    public static bool Buy(CharacterSave save, TitleDef title)
    {
        if (BuyRefusal(save, title) is not null || !Sins.TrySpend(save.Wallet, title.Price)) return false;
        save.Titles.Unlocked.Add(title.Id);
        return true;
    }

    /// Why this title can't be equipped, apart from the scene lock, or null when it can. Null id means none.
    public static string? EquipRefusal(CharacterSave save, string? id)
        => id is null ? null
            : TitleCatalog.Find(id) is null ? "没有这个称号。"
            : !IsUnlocked(save, id) ? "你还没有解锁那个称号。"
            : null;
}
