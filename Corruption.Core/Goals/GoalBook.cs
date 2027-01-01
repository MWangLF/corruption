using System.Globalization;

namespace Corruption.Core;

/// What goals and achievements count. Stored by name, so never rename one.
public enum GoalKind
{
    SceneSeconds,
    WatchedSeconds,
    CrowdSeconds,
    EdgedSeconds,
    Climaxes,
    PartnerClimaxes,
    LayersGiven,
    LayersReceived,
    DistinctAnimations,
    DistinctPartners,
    ActiveDays,
    ItemsUsed,
    CravingsSatisfied,
    ClimaxesTogether,
    SoloSeconds,
    SoloClimaxes,
    Licks,
    FullBodyLayers,
    Creampies,
    ContactSeconds,
    MouthSeconds,
    FastSeconds,
    DeepSeconds,
    GroupSeconds,
}

/// <param name="Eligible">Whether a character can meet this goal now; null for anyone. Checked only when goals are picked.</param>
public sealed record GoalDef(string Id, string Text, GoalKind Kind, long Target, double Xp, Func<CharacterSave, bool>? Eligible = null);

public sealed class GoalState
{
    public string Id { get; set; } = "";
    public long Progress { get; set; }
    public bool Done { get; set; }
}

/// Goals and achievements for one character, stored in the save.
public sealed class GoalSave
{
    /// Picks each period's goals, so they differ between characters.
    public int Seed { get; set; }

    public Dictionary<string, long> Stats { get; set; } = [];
    public HashSet<string> Achievements { get; set; } = [];
    public Dictionary<string, int> PartnerScenes { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public string DailyKey { get; set; } = "";
    public string WeeklyKey { get; set; } = "";
    public List<GoalState> Daily { get; set; } = [];
    public List<GoalState> Weekly { get; set; } = [];

    /// What's already counted this period for the goals that only count something once.
    public HashSet<string> DaySeen { get; set; } = [];
    public HashSet<string> WeekSeen { get; set; } = [];

    /// The UTC day rerolls are counted for, how many there have been, and the goals rerolled away that day.
    public string RerollDayKey { get; set; } = "";
    public int RerollsToday { get; set; }
    public HashSet<string> RerolledAway { get; set; } = [];
}

/// <param name="Hidden">Shown as "???" until earned.</param>
/// <param name="Listed">Whether to list it before it's earned; null for always. An earned one is always listed.</param>
/// <param name="Series">The first tier's id, for tiers after the first: only the next unearned tier is shown.</param>
public sealed record AchievementDef(string Id, string Name, string Text, double Xp, long Target, Func<CharacterSave, long> Progress,
    bool Hidden = false, string? Series = null, Func<CharacterSave, bool>? Listed = null);

/// What a popup celebrates. Stored nowhere, so new kinds can go anywhere.
public enum RewardKind { Daily, Weekly, Achievement, Tier, Title, Scene }

/// Something just completed. Title is the bare name, for a popup; Message is the sentence for the chat log. Detail is
/// more for the popup, one line each: a title's bonus, or a scene's totals.
public sealed record GoalReward(RewardKind Kind, string Title, string Message, double Xp, string? Detail = null);

public static class GoalCatalog
{
    public const int DailyCount = 3;
    public const int WeeklyCount = 3;

    /// The first reroll of a day. Each further one that day costs twice the one before.
    public const int RerollBase = 40;

    private static bool Pregnant(CharacterSave s) => s.Pregnancy.Enabled && PregnancyBook.IsConfirmed(s.Pregnancy);

    private static bool TogetherBond(CharacterSave s) => BondBook.HighestLevel(s) >= BondLevels.TogetherLevel;

    /// Holding at 100 only works by hand: automatic climax fires the moment arousal reaches 100.
    private static bool ClimaxesByHand(CharacterSave s) => s.Setup?.AutoClimax == false;

    /// Licking needs Cummy's plugin API 5.
    private static bool HasCummyV5(CharacterSave s) => s.HadCummyV5;

    /// Creampies need Cummy's plugin API 6, or Slappy & Grabby as a climax effect.
    private static bool HasCummyV6(CharacterSave s) => s.HadCummyV6 || s.HadSlappy;

    /// Contact needs bodies with IVCS bones on both sides. Having had some shows this character can.
    private static bool HadContact(CharacterSave s) => Stat(s, GoalKind.ContactSeconds) > 0;

    /// Solo goals only for someone who has played alone, since they need a mod marked "Counts alone".
    private static bool HadSolo(CharacterSave s) => Stat(s, GoalKind.SoloSeconds) > 0;

    /// Lactation and family achievements stay out of sight while pregnancy is off.
    private static bool PregnancyOn(CharacterSave s) => s.Pregnancy.Enabled;

    /// Group goals only for someone who has been in a group, since they need more people than a partner.
    private static bool HadGroup(CharacterSave s) => Stat(s, GoalKind.GroupSeconds) > 0;

    /// Every goal can be met with just Corruption: layers need a Cummy pairing, so they're only achievements. Goals that
    /// need pregnancy or a bond are only picked for characters who have them.
    public static readonly IReadOnlyList<GoalDef> Daily =
    [
        new("d_scene15", "在场景里花 15 分钟", GoalKind.SceneSeconds, 15 * 60, 75),
        new("d_scene30", "在场景里花 30 分钟", GoalKind.SceneSeconds, 30 * 60, 150),
        new("d_climax1", "高潮一次", GoalKind.Climaxes, 1, 50),
        new("d_climax3", "高潮 3 次", GoalKind.Climaxes, 3, 125),
        new("d_partnerclimax", "在伙伴高潮时在场", GoalKind.PartnerClimaxes, 1, 50),
        new("d_watched", "被观看 5 分钟", GoalKind.WatchedSeconds, 5 * 60, 100),
        new("d_variety", "播放 3 种不同动画", GoalKind.DistinctAnimations, 3, 75),
        new("d_edge", "将兴奋度保持在 100 达 2 分钟", GoalKind.EdgedSeconds, 2 * 60, 100, ClimaxesByHand),
        new("d_item", "使用道具", GoalKind.ItemsUsed, 1, 50),
        new("d_crowd", "被 3 人或更多人观看 3 分钟", GoalKind.CrowdSeconds, 3 * 60, 125),
        new("d_craving", "满足今天的嘴馋", GoalKind.CravingsSatisfied, 1, 75, Pregnant),
        new("d_together", "与你的羁绊伙伴一起高潮", GoalKind.ClimaxesTogether, 1, 100, TogetherBond),
        new("d_solo_climax", "单人高潮", GoalKind.SoloClimaxes, 1, 75, HadSolo),
        new("d_solo15", "在单人场景中累计 15 分钟", GoalKind.SoloSeconds, 15 * 60, 50, HadSolo),
        new("d_lick", "把伙伴舔干净", GoalKind.Licks, 1, 75, HasCummyV5),
        new("d_creampie", "接受一次内射", GoalKind.Creampies, 1, 75, HasCummyV6),
        new("d_contact10", "在伙伴体内或让伙伴进入你体内累计 10 分钟", GoalKind.ContactSeconds, 10 * 60, 75, HadContact),
        new("d_mouth5", "进行 5 分钟口交", GoalKind.MouthSeconds, 5 * 60, 75, HadContact),
    ];

    public static readonly IReadOnlyList<GoalDef> Weekly =
    [
        new("w_scene120", "在场景里花 2 小时", GoalKind.SceneSeconds, 120 * 60, 750),
        new("w_climax15", "高潮 15 次", GoalKind.Climaxes, 15, 600),
        new("w_partnerclimax", "在 10 次伙伴高潮时在场", GoalKind.PartnerClimaxes, 10, 400),
        new("w_watched", "被观看 30 分钟", GoalKind.WatchedSeconds, 30 * 60, 500),
        new("w_variety", "播放 10 种不同动画", GoalKind.DistinctAnimations, 10, 400),
        new("w_partners", "与 2 个不同的伙伴进行场景", GoalKind.DistinctPartners, 2, 400),
        new("w_days", "在 4 个不同的日子里进行场景", GoalKind.ActiveDays, 4, 500),
        new("w_edge", "将兴奋度保持在 100 达 10 分钟", GoalKind.EdgedSeconds, 10 * 60, 500, ClimaxesByHand),
        new("w_items", "使用 5 件物品", GoalKind.ItemsUsed, 5, 400),
        new("w_crowd", "被 3 人或更多人观看 15 分钟", GoalKind.CrowdSeconds, 15 * 60, 600),
        new("w_cravings", "满足 4 次嘴馋", GoalKind.CravingsSatisfied, 4, 500, Pregnant),
        new("w_together", "一起高潮 3 次", GoalKind.ClimaxesTogether, 3, 600, TogetherBond),
        new("w_solo_climax", "单人高潮 5 次", GoalKind.SoloClimaxes, 5, 450, HadSolo),
        new("w_solo120", "在单人场景里花 2 小时", GoalKind.SoloSeconds, 120 * 60, 500, HadSolo),
        new("w_lick", "把伙伴舔干净 5 次", GoalKind.Licks, 5, 450, HasCummyV5),
        new("w_creampie", "接受 5 次内射", GoalKind.Creampies, 5, 450, HasCummyV6),
        new("w_contact60", "在伙伴体内或让伙伴进入你体内累计 1 小时", GoalKind.ContactSeconds, 60 * 60, 500, HadContact),
        new("w_fast20", "保持每分钟 60 次抽插达 20 分钟", GoalKind.FastSeconds, 20 * 60, 450, HadContact),
        new("w_group20", "在多人场景中累计 20 分钟", GoalKind.GroupSeconds, 20 * 60, 450, HadGroup),
    ];

    private static long Stat(CharacterSave save, GoalKind kind)
        => save.Goals.Stats.TryGetValue(kind.ToString(), out var value) ? value : 0;

    public static readonly IReadOnlyList<AchievementDef> Achievements =
    [
        new("first_taste", "初次品尝", "从第一个场景获得收益", 125, 1, s => Stat(s, GoalKind.SceneSeconds) > 0 ? 1 : 0),
        new("worked_up", "被撩起", "高潮 10 次", 250, 10, s => Stat(s, GoalKind.Climaxes)),
        new("insatiable", "欲求不满", "高潮 100 次", 1500, 100, s => Stat(s, GoalKind.Climaxes)),
        new("well_travelled", "见多识广", "与 10 个不同的伙伴进行场景", 750, 10, s => s.SeenPartners.Count),
        new("devoted", "忠诚", "与同一伙伴进行 50 次场景", 1500, 50, s => s.Goals.PartnerScenes.Count == 0 ? 0 : s.Goals.PartnerScenes.Values.Max()),
        new("collector", "收藏家", "播放 50 种不同动画", 750, 50, s => s.SeenActs.Count),
        new("shameless", "无耻", "在 3 人或更多人的观看下累计 1 小时", 1500, 3600, s => Stat(s, GoalKind.CrowdSeconds)),
        new("painted", "沾染", "被伙伴沾染 10 次", 250, 10, s => Stat(s, GoalKind.LayersReceived)),
        new("cum_dump", "精液桶", "被伙伴沾染 100 次", 1500, 100, s => Stat(s, GoalKind.LayersReceived)),
        // Was "give 50 layers": each client now layers itself, so the giver can't count layers. Same id, so anyone who
        // earned it keeps it.
        new("generous", "大方", "在 50 次伙伴高潮时在场", 750, 50, s => Stat(s, GoalKind.PartnerClimaxes)),
        new("edged", "临界", "在场景中将兴奋度保持在 100 达 10 分钟", 750, 600, s => Stat(s, GoalKind.EdgedSeconds)),
        new("habit", "习惯", "达到连续 7 天", 500, 7, s => s.StreakDays),
        new("fallen", "堕落", "到达堕落层级", 2500, 95, s => s.Level),
        new("fallen_star", "陨落之星", "转生 5 次", 5000, 5, s => s.Prestige),
        new("expecting", "待产", "第一次受孕", 500, 1, s => s.Pregnancy.Conceptions),
        new("labour_of_love", "爱的结晶", "分娩", 1000, 1, s => s.Pregnancy.Births),
        new("brood_mother", "育种之母", "生育 3 次", 2500, 3, s => s.Pregnancy.Births),
        new("sire", "播种之父", "当上父亲", 500, 1, s => s.Pregnancy.Fathered),
        new("soulmates", "灵魂伴侣", "达到羁绊 5 级", 1500, 5, s => BondBook.HighestLevel(s)),
        new("big_spender", "挥金如土", "在商店花掉 3,000 Sins", 500, 3000, s => s.Wallet.SpentTotal),
        new("devout", "虔诚", "连续签到 14 天", 750, 14, s => s.Wallet.CheckInStreak),

        // Higher tiers. Only the next one is shown until it's earned.
        new("insatiable_2", "欲求不满 II", "高潮 250 次", 2000, 250, s => Stat(s, GoalKind.Climaxes), Series: "insatiable"),
        new("insatiable_3", "欲求不满 III", "高潮 500 次", 2500, 500, s => Stat(s, GoalKind.Climaxes), Series: "insatiable"),
        new("well_travelled_2", "见多识广 II", "与 25 个不同的伙伴进行场景", 1000, 25, s => s.SeenPartners.Count, Series: "well_travelled"),
        new("well_travelled_3", "见多识广 III", "与 50 个不同的伙伴进行场景", 1500, 50, s => s.SeenPartners.Count, Series: "well_travelled"),
        new("shameless_2", "无耻 II", "在 3 人或更多人的观看下累计 5 小时", 2000, 5 * 3600, s => Stat(s, GoalKind.CrowdSeconds), Series: "shameless"),
        new("shameless_3", "无耻 III", "在 3 人或更多人的观看下累计 10 小时", 2500, 10 * 3600, s => Stat(s, GoalKind.CrowdSeconds), Series: "shameless"),

        // Hidden until earned.
        new("marathon", "马拉松", "进行一场 60 分钟的场景", 750, 3600, s => (long)s.LongestVerifiedSceneSeconds, Hidden: true),
        new("crowd_pleaser", "取悦大众", "被 6 人或更多人同时观看", 750, 6, s => s.PeakWatchers, Hidden: true),
        new("in_sync", "同频", "一起高潮 10 次", 1000, 10, s => Stat(s, GoalKind.ClimaxesTogether), Hidden: true),
        new("glutton", "贪嘴", "满足 10 次嘴馋", 500, 10, s => Stat(s, GoalKind.CravingsSatisfied), Hidden: true),

        new("moon_touched", "受月所触", "在 5 个不同的满月期间进行场景", 750, 5, s => s.FullMoonsSeen),

        // Alone.
        new("self_love", "自慰", "单人高潮", 250, 1, s => Stat(s, GoalKind.SoloClimaxes)),
        new("hands_on", "亲手", "单人高潮 25 次", 750, 25, s => Stat(s, GoalKind.SoloClimaxes)),
        new("self_sufficient", "自给自足", "单人高潮 100 次", 1500, 100, s => Stat(s, GoalKind.SoloClimaxes), Series: "hands_on"),
        new("me_time", "独处时光", "在单人场景里花 5 小时", 1000, 5 * 3600, s => Stat(s, GoalKind.SoloSeconds)),
        new("caught_in_the_act", "当场被抓", "在 3 人或更多人观看时独自高潮", 750, 1, s => s.CaughtInTheAct, Hidden: true),

        // Through Cummy's plugin API 5.
        new("cleanup_crew", "清理小队", "把伙伴舔干净 25 次", 750, 25, s => Stat(s, GoalKind.Licks)),
        new("drenched", "湿透", "被三次快速高潮叠满全身", 1000, 1, s => Stat(s, GoalKind.FullBodyLayers)),
        new("head_to_toe", "从头到脚", "同一时刻所有未屏蔽部位都被叠层", 750, 1, s => s.HeadToToe),
        new("glazed", "满面精光", "让你的面部达到最高阶段", 500, 1, s => s.Glazed),

        // Through Cummy's plugin API 6.
        new("filled", "灌满", "接受 25 次内射", 750, 25, s => Stat(s, GoalKind.Creampies)),
        new("both_ways", "双向", "让你的阴道和后穴同时滴落", 500, 1, s => s.BothWays),
        new("seconds", "余滴", "在还在滴落时再次被内射", 300, 1, s => s.CreampieRefreshes),
        new("well_bred", "良种", "被 5 个不同的伙伴内射", 750, 5, s => s.CreampiePartners.Count),

        // From contact, read from both bodies' bones. Both partners count it.
        new("mouthful", "满口", "进行 30 分钟口交", 500, 30 * 60, s => Stat(s, GoalKind.MouthSeconds)),
        new("balls_deep", "深入到底", "保持 80% 或以上深度累计 30 分钟", 500, 30 * 60, s => Stat(s, GoalKind.DeepSeconds)),
        new("jackhammer", "打桩机", "保持每分钟 60 次抽插达 1 小时", 750, 60 * 60, s => Stat(s, GoalKind.FastSeconds)),
        new("inseparable", "如胶似漆", "在伙伴体内或让伙伴进入你体内累计 10 小时", 1500, 10 * 3600, s => Stat(s, GoalKind.ContactSeconds)),
        new("full_service", "全套服务", "在一个场景中使用阴道、后穴和嘴部", 750, 1, s => s.FullService, Hidden: true),

        // After a birth: lactation, twins and the family.
        new("first_drop", "第一滴", "被挤奶 1 次", 250, 1, s => s.Pregnancy.Milkings, Listed: PregnancyOn),
        new("dairy", "乳牛", "被挤奶 25 次", 750, 25, s => s.Pregnancy.Milkings, Listed: PregnancyOn),
        new("wet_nurse", "乳母", "被挤奶 100 次", 1500, 100, s => s.Pregnancy.Milkings, Series: "dairy", Listed: PregnancyOn),
        new("milkmaid", "挤奶工", "作为伙伴参与 10 次挤奶", 500, 10, s => s.Pregnancy.MilkingsGiven, Listed: PregnancyOn),
        new("double_trouble", "双倍惊喜", "生下双胞胎", 1000, 1,
            s => s.Pregnancy.BirthLog.Any(b => b.ChildCount >= ChildTraits.TwinCount) ? 1 : 0, Listed: PregnancyOn),
        new("big_family", "大家庭", "生下 5 个孩子", 1500, 5, s => s.Pregnancy.ChildrenBorn, Listed: PregnancyOn),
        new("dynasty", "开枝散叶", "生育或播种共 10 个孩子", 2500, 10, s => s.Pregnancy.ChildrenBorn + s.Pregnancy.Fathered, Listed: PregnancyOn),

        // During a pregnancy: Nurture, labour, kicks and belly rubs.
        new("doting", "悉心呵护", "在照料度达到 100 时分娩", 1000, 1,
            s => s.Pregnancy.BirthLog.Any(b => b.Outcome == BirthOutcome.DotedOn) ? 1 : 0, Listed: PregnancyOn),
        new("deep_breaths", "深呼吸", "分娩时配合每一次宫缩用力且无一错过", 500, 1,
            s => s.Pregnancy.BirthLog.Any(b => b.PushedOut && b.Missed == 0) ? 1 : 0, Listed: PregnancyOn),
        new("a_hand_to_hold", "执手相伴", "在父亲或羁绊伙伴陪伴下分娩", 500, 1,
            s => s.Pregnancy.BirthLog.Any(b => b.Companion >= Labour.Close) ? 1 : 0, Listed: PregnancyOn),
        new("little_kicker", "小小胎动", "感受到宝宝胎动 25 次", 500, 25, s => s.Pregnancy.KicksTotal, Listed: PregnancyOn),
        new("felt_that", "感受到了", "感受到其他玩家的宝宝胎动 10 次", 250, 10, s => s.Pregnancy.KicksFelt, Listed: PregnancyOn),
        new("good_hands", "温柔之手", "抚摸其他玩家的孕肚 10 次", 250, 10, s => s.Pregnancy.RubsGiven, Listed: PregnancyOn),

        // Groups, the stage and shared moments.
        new("threes_company", "三人成行", "参与 3 人多人场景", 250, 3, s => s.PeakGroup),
        new("pile", "欢聚一堂", "参与 5 人多人场景", 750, 5, s => s.PeakGroup),
        new("regular", "常客", "在多人场景中累计 2 小时", 1000, 2 * 3600, s => Stat(s, GoalKind.GroupSeconds)),
        new("front_row", "前排观众", "在登台表演者的观众席观看累计 30 分钟", 500, 30 * 60, s => (long)s.AudienceSeconds),
        new("patron", "捧场常客", "观看 10 位不同的登台表演者", 750, 10, s => s.Performers.Count),
        new("in_chorus", "齐声共鸣", "共享时刻：在附近 2 位其他玩家高潮的 20 秒内一起高潮", 500, 1, s => s.SharedMoments),
        new("crescendo", "渐入高潮", "与 4 位其他玩家共享高潮时刻", 1000, 4, s => s.PeakShared),
        new("encore", "安可", "共享 25 次高潮时刻", 1500, 25, s => s.SharedMoments, Series: "in_chorus"),

        // Edging: holding at 90 arousal or more, with climax by hand, charges the next climax.
        new("worth_the_wait", "不负等待", "带着边缘蓄力高潮 1 次", 250, 1, s => s.ChargedClimaxes, Listed: ClimaxesByHand),
        new("slow_burn", "慢火煎熬", "带着满层边缘蓄力高潮 1 次", 500, 1, s => s.FullChargeClimaxes, Listed: ClimaxesByHand),
        new("patience", "耐心十足", "带着满层边缘蓄力高潮 10 次", 1000, 10, s => s.FullChargeClimaxes, Series: "slow_burn", Listed: ClimaxesByHand),
        new("iron_will", "钢铁意志", "带着满层边缘蓄力高潮 50 次", 2000, 50, s => s.FullChargeClimaxes, Series: "slow_burn", Listed: ClimaxesByHand),
    ];

    public static AchievementDef? FindAchievement(string id) => Achievements.FirstOrDefault(a => a.Id == id);

    /// What the Goals page lists: everything earned, plus the next unearned tier of each series. Higher tiers stay out of
    /// sight until the one before is earned.
    public static IEnumerable<AchievementDef> Shown(CharacterSave save)
    {
        var earned = save.Goals.Achievements;
        foreach (var achievement in Achievements)
        {
            if (earned.Contains(achievement.Id)) { yield return achievement; continue; }
            if (achievement.Listed?.Invoke(save) == false) continue;
            var series = achievement.Series ?? achievement.Id;
            var tiers = Achievements.Where(a => a.Id == series || a.Series == series).ToList();
            if (tiers.First(a => !earned.Contains(a.Id)) == achievement) yield return achievement;
        }
    }

    public static GoalDef? Find(string id) => Daily.Concat(Weekly).FirstOrDefault(g => g.Id == id);
}

/// Counts what happens, keeps the current goals, and reports what's been completed. Days and weeks are UTC.
public sealed class GoalBook(CharacterSave save)
{
    private readonly List<GoalReward> rewards = [];

    private GoalSave Data => save.Goals;

    /// Rolls over to new goals when the day or week has changed.
    public void Roll(DateTime now)
    {
        if (Data.Seed == 0) Data.Seed = Random.Shared.Next(1, int.MaxValue);

        var day = now.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (Data.DailyKey != day)
        {
            Data.DailyKey = day;
            Data.Daily = Pick(GoalCatalog.Daily, GoalCatalog.DailyCount, day);
            Data.DaySeen.Clear();
        }

        var week = StartOfWeek(now).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (Data.WeeklyKey != week)
        {
            Data.WeeklyKey = week;
            Data.Weekly = Pick(GoalCatalog.Weekly, GoalCatalog.WeeklyCount, week);
            Data.WeekSeen.Clear();
        }
    }

    private static string DayKey(DateTime now) => now.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// What rerolling a daily goal costs now: 40, doubling with each reroll today, times the title's price factor, rounded up.
    public long RerollPrice(DateTime now)
    {
        var count = Data.RerollDayKey == DayKey(now) ? Data.RerollsToday : 0;
        var price = GoalCatalog.RerollBase * Math.Pow(2, Math.Min(count, 40)) * ModifierBook.For(save).RerollPrice;
        return (long)Math.Min(1e15, Math.Ceiling(price - 1e-9));
    }

    /// Swaps today's daily goal at <paramref name="index"/> for another the character can meet, with no progress, for
    /// <see cref="RerollPrice"/>. Null when done, otherwise why not, with nothing taken.
    public string? Reroll(int index, DateTime now)
    {
        if (save.Setup is null) return "先完成你的档案设置。";
        Roll(now);
        if (index < 0 || index >= Data.Daily.Count) return "没有这个目标。";
        var goal = Data.Daily[index];
        if (goal.Done) return "已完成的目标无法重掷。";

        var day = DayKey(now);
        if (Data.RerollDayKey != day)
        {
            Data.RerollDayKey = day;
            Data.RerollsToday = 0;
            Data.RerolledAway.Clear();
        }
        var today = Data.Daily.Select(g => g.Id).ToHashSet();
        var candidates = GoalCatalog.Daily
            .Where(g => g.Eligible?.Invoke(save) != false && !today.Contains(g.Id) && !Data.RerolledAway.Contains(g.Id) && g.Id != goal.Id)
            .ToArray();
        if (candidates.Length == 0) return "今天没有其他可选的目标了。";

        var price = RerollPrice(now);
        if (!Sins.TrySpend(save.Wallet, price)) return $"重掷还需要 {price - save.Wallet.Sins} Sins。";

        Data.RerolledAway.Add(goal.Id);
        Data.RerollsToday++;
        var random = new Random(Data.Seed ^ StableHash($"{day}:reroll{Data.RerollsToday}"));
        Data.Daily[index] = new GoalState { Id = candidates[random.Next(candidates.Length)].Id };
        return null;
    }

    public static DateTime StartOfWeek(DateTime now)
    {
        var sinceMonday = ((int)now.DayOfWeek + 6) % 7;
        return now.Date.AddDays(-sinceMonday);
    }

    private List<GoalState> Pick(IReadOnlyList<GoalDef> pool, int count, string period)
    {
        var random = new Random(Data.Seed ^ StableHash(period));
        var shuffled = pool.Where(g => g.Eligible?.Invoke(save) != false).ToArray();
        random.Shuffle(shuffled);
        return shuffled.Take(count).Select(g => new GoalState { Id = g.Id }).ToList();
    }

    /// string.GetHashCode differs between runs, and a period's goals have to stay the same.
    private static int StableHash(string text)
    {
        var hash = 17;
        foreach (var c in text) hash = unchecked(hash * 31 + c);
        return hash;
    }

    /// Counts toward the lifetime total and the current goals.
    public void Record(GoalKind kind, long amount = 1)
    {
        AddStat(kind, amount);
        Advance(Data.Daily, kind, amount, RewardKind.Daily);
        Advance(Data.Weekly, kind, amount, RewardKind.Weekly);
    }

    /// For goals that count something once per period, such as different animations.
    public void RecordOnce(GoalKind kind, string key)
    {
        var id = $"{kind}:{key}";
        var isNewToday = Data.DaySeen.Add(id);
        var isNewThisWeek = Data.WeekSeen.Add(id);
        if (isNewToday) Advance(Data.Daily, kind, 1, RewardKind.Daily);
        if (isNewThisWeek)
        {
            Advance(Data.Weekly, kind, 1, RewardKind.Weekly);
            AddStat(kind, 1);
        }
    }

    public void RecordPartnerScene(string partner)
    {
        Data.PartnerScenes.TryGetValue(partner, out var count);
        Data.PartnerScenes[partner] = count + 1;
    }

    private void AddStat(GoalKind kind, long amount)
    {
        Data.Stats.TryGetValue(kind.ToString(), out var total);
        Data.Stats[kind.ToString()] = total + amount;
    }

    private void Advance(List<GoalState> goals, GoalKind kind, long amount, RewardKind rewardKind)
    {
        foreach (var goal in goals)
        {
            if (goal.Done || GoalCatalog.Find(goal.Id) is not { } def || def.Kind != kind) continue;
            goal.Progress = Math.Min(def.Target, goal.Progress + amount);
            if (goal.Progress < def.Target) continue;
            goal.Done = true;
            rewards.Add(new GoalReward(rewardKind, def.Text, $"{(rewardKind == RewardKind.Daily ? "每日" : "每周")}目标完成：{def.Text}。", def.Xp));
        }
    }

    /// Everything completed since the last call, including any achievements newly earned.
    public IReadOnlyList<GoalReward> TakeRewards()
    {
        foreach (var achievement in GoalCatalog.Achievements)
        {
            if (Data.Achievements.Contains(achievement.Id) || achievement.Progress(save) < achievement.Target) continue;
            Data.Achievements.Add(achievement.Id);
            rewards.Add(new GoalReward(RewardKind.Achievement, achievement.Name, $"成就解锁：{achievement.Name}。", achievement.Xp));
        }

        var taken = rewards.ToList();
        rewards.Clear();
        return taken;
    }
}
