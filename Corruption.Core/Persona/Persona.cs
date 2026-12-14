using System.Text.RegularExpressions;

namespace Corruption.Core;

public enum PersonaKind { Personality, Trait }

/// <param name="Id">Stored in saves and sent in the persona tag: never rename one.</param>
/// <param name="Upside">What it gives, for the welcome and Profile. Empty for Easygoing.</param>
/// <param name="Downside">What it costs. Empty for Easygoing.</param>
/// <param name="Role">A pregnancy role it needs to do anything.</param>
public sealed record PersonaDef(string Id, string Name, PersonaKind Kind, string Upside, string Downside, Modifiers Effects,
    ItemRole Role = ItemRole.Anyone);

public static class PersonaIds
{
    public const string Easygoing = "easygoing";
    public const string Shy = "shy";
    public const string Reserved = "reserved";
    public const string Romantic = "romantic";
    public const string Loyal = "loyal";
    public const string Lewd = "lewd";
    public const string Exhibitionist = "exhibitionist";
    public const string Dominant = "dominant";
    public const string Submissive = "submissive";
    public const string Bratty = "bratty";
    public const string Playful = "playful";
    public const string Curious = "curious";
    public const string Needy = "needy";

    public const string Hypersexual = "hypersexual";
    public const string Sensitive = "sensitive";
    public const string Enduring = "enduring";
    public const string MultiOrgasmic = "multi_orgasmic";
    public const string Edger = "edger";
    public const string Messy = "messy";
    public const string AttentionSeeker = "attention_seeker";
    public const string Clingy = "clingy";
    public const string QuickLearner = "quick_learner";
    public const string Fertile = "fertile";
    public const string Virile = "virile";
    public const string Greedy = "greedy";
    public const string Thrifty = "thrifty";
    public const string Lightweight = "lightweight";
}

public static partial class PersonaCatalog
{
    public const int MaxTraits = 2;

    /// Chemistry pays this on ticks with a partner whose personality suits this one.
    public const double ChemistryXp = 1.05;

    /// Pent Up pays this on ticks until it wears off.
    public const double PentUpXp = 0.8;
    public static readonly TimeSpan PentUpAfter = TimeSpan.FromHours(24);
    public const double PentUpSeconds = 15 * 60;

    private static PersonaDef P(string id, string name, string up, string down, Modifiers effects)
        => new(id, name, PersonaKind.Personality, up, down, effects);

    private static PersonaDef T(string id, string name, string up, string down, Modifiers effects, ItemRole role = ItemRole.Anyone)
        => new(id, name, PersonaKind.Trait, up, down, effects, role);

    public static readonly IReadOnlyList<PersonaDef> Personalities =
    [
        P(PersonaIds.Easygoing, "随和", "", "", Modifiers.None),
        P(PersonaIds.Shy, "害羞", "无人观看的场景经验 ×1.1", "每个观看者算一半",
            new Modifiers { QuietTickXp = 1.1, WatcherCount = 0.5 }),
        P(PersonaIds.Reserved, "内敛", "疲劳推迟 5 分钟开始", "兴奋度累积 ×0.9",
            new Modifiers { FatigueGraceMinutes = 5, Arousal = 0.9 }),
        P(PersonaIds.Romantic, "浪漫", "羁绊加成额外 +0.1", "新对象只给首次场景经验值的一半",
            new Modifiers { BondedExtra = 0.1, FirstPartnerXp = 0.5 }),
        P(PersonaIds.Loyal, "忠诚", "连续加成最高 ×1.4", "漏掉一天会中断连续天数",
            new Modifiers { StreakCap = 1.4, StreakEndsOnMiss = true }),
        P(PersonaIds.Lewd, "好色", "兴奋度累积 ×1.15", "你的高潮经验 ×0.85",
            new Modifiers { Arousal = 1.15, ClimaxXp = 0.85 }),
        P(PersonaIds.Exhibitionist, "露出狂", "每个观看者 ×1.5", "无人观看时兴奋度累积 ×0.85",
            new Modifiers { WatcherCount = 1.5, QuietArousal = 0.85 }),
        P(PersonaIds.Dominant, "支配", "伙伴的高潮会按 75% 给你经验值", "你的高潮经验 ×0.8",
            new Modifiers { PartnerClimaxShare = 0.75, ClimaxXp = 0.8 }),
        P(PersonaIds.Submissive, "顺从", "你的高潮经验 ×1.25", "/corr climax 所需兴奋度提高 10",
            new Modifiers { ClimaxXp = 1.25, ManualClimaxShift = 10 }),
        P(PersonaIds.Bratty, "任性", "你的高潮经验 ×1.3", "兴奋度累积 ×0.85",
            new Modifiers { ClimaxXp = 1.3, Arousal = 0.85 }),
        P(PersonaIds.Playful, "爱玩", "新动画经验值 ×2", "疲劳提前 3 分钟开始",
            new Modifiers { FirstActXp = 2, FatigueGraceMinutes = -3 }),
        P(PersonaIds.Curious, "好奇", "陌生人或新动画经验值 ×1.5", "与羁绊共处时间 ×0.8",
            new Modifiers { FirstPartnerXp = 1.5, FirstActXp = 1.5, BondTime = 0.8 }),
        P(PersonaIds.Needy, "粘人", "兴奋度累积 ×1.1", "场景外兴奋度消退速度翻倍",
            new Modifiers { Arousal = 1.1, ArousalDecay = 2 }),
    ];

    public static readonly IReadOnlyList<PersonaDef> Traits =
    [
        T(PersonaIds.Hypersexual, "性欲旺盛", "兴奋度累积 ×1.25，不应期 ×0.75",
            "一天没有场景后会「积压」：接下来 15 分钟的场景经验值 ×0.8",
            new Modifiers { Arousal = 1.25, Refractory = 0.75, PentUp = true }),
        T(PersonaIds.Sensitive, "敏感", "兴奋度累积 ×1.2", "你的高潮经验 ×0.8",
            new Modifiers { Arousal = 1.2, ClimaxXp = 0.8 }),
        T(PersonaIds.Enduring, "持久", "不应期减半", "兴奋度累积 ×0.85",
            new Modifiers { Refractory = 0.5, Arousal = 0.85 }),
        T(PersonaIds.MultiOrgasmic, "多次高潮", "高潮后兴奋度停在 40", "不应期 ×1.5",
            new Modifiers { ArousalAfterClimax = 40, Refractory = 1.5 }),
        T(PersonaIds.Edger, "临界", "兴奋度 100 的时长对目标按双倍计入", "兴奋度累积 ×0.9",
            new Modifiers { EdgedCount = 2, Arousal = 0.9 }),
        T(PersonaIds.Messy, "凌乱", "每层佩戴加 4.5% 而非 3%", "你的高潮经验 ×0.9",
            new Modifiers { MarkedPerLayer = 0.045, ClimaxXp = 0.9 }),
        T(PersonaIds.AttentionSeeker, "求关注", "每个观看者 ×1.25", "无人观看的场景经验 ×0.9",
            new Modifiers { WatcherCount = 1.25, QuietTickXp = 0.9 }),
        T(PersonaIds.Clingy, "依赖", "与羁绊共处时间 ×1.5", "羁绊状态下与他人场景经验 ×0.9",
            new Modifiers { BondTime = 1.5, AwayFromBondTickXp = 0.9 }),
        T(PersonaIds.QuickLearner, "快速学习", "陌生人或新动画经验值 ×2", "疲劳提前 3 分钟开始",
            new Modifiers { FirstPartnerXp = 2, FirstActXp = 2, FatigueGraceMinutes = -3 }),
        T(PersonaIds.Fertile, "易孕", "你的受孕几率 ×1.5", "避孕药和事后药价格翻倍",
            new Modifiers
            {
                ConceptionOwn = 1.5,
                ItemPriceFor = new Dictionary<string, double> { [ItemIds.Contraceptive] = 2, [ItemIds.MorningAfter] = 2 },
            }, ItemRole.Carry),
        T(PersonaIds.Virile, "雄风", "伙伴与你受孕几率 ×1.25", "不应期 ×1.25",
            new Modifiers { ConceptionPartner = 1.25, Refractory = 1.25 }, ItemRole.Breed),
        T(PersonaIds.Greedy, "贪婪", "场景时间 Sins ×1.25", "场景经验 ×0.95",
            new Modifiers { SceneSins = 1.25, PersonaTickXp = 0.95 }),
        T(PersonaIds.Thrifty, "节俭", "商店物品便宜 15%", "限时物品持续 ×0.8",
            new Modifiers { ItemPrice = 0.85, ItemDuration = 0.8 }),
        T(PersonaIds.Lightweight, "轻盈", "限时物品持续 ×1.5", "商店物品贵 15%",
            new Modifiers { ItemDuration = 1.5, ItemPrice = 1.15 }),
    ];

    /// Personalities that suit each other. Order doesn't matter.
    public static readonly IReadOnlyList<(string A, string B)> Chemistry =
    [
        (PersonaIds.Dominant, PersonaIds.Submissive),
        (PersonaIds.Dominant, PersonaIds.Bratty),
        (PersonaIds.Romantic, PersonaIds.Romantic),
        (PersonaIds.Shy, PersonaIds.Exhibitionist),
        (PersonaIds.Playful, PersonaIds.Curious),
        (PersonaIds.Lewd, PersonaIds.Lewd),
    ];

    public static PersonaDef? FindPersonality(string? id) => id is null ? null : Personalities.FirstOrDefault(p => p.Id == id);

    public static PersonaDef? FindTrait(string? id) => id is null ? null : Traits.FirstOrDefault(t => t.Id == id);

    public static bool HaveChemistry(string? a, string? b)
        => a is not null && b is not null && Chemistry.Any(c => (c.A == a && c.B == b) || (c.A == b && c.B == a));

    [GeneratedRegex("^[a-z0-9_]{1,24}$")]
    private static partial Regex IdPattern();

    /// Ids are sent in a tag, so they're kept short and plain.
    public static bool IsValidId(string? id) => id is not null && IdPattern().IsMatch(id);
}

/// One character's persona: validating a choice, and what's active now.
public static class PersonaBook
{
    /// Why this choice can't be locked in, or null when it can.
    public static string? Refusal(string? personality, IReadOnlyCollection<string> traits)
        => PersonaCatalog.FindPersonality(personality) is null ? "选一个性格。"
            : traits.Count > PersonaCatalog.MaxTraits ? $"最多选 {PersonaCatalog.MaxTraits} 特质。"
            : traits.Distinct().Count() != traits.Count ? "每个特质只能选一次。"
            : traits.Any(t => PersonaCatalog.FindTrait(t) is null) ? "那个特质不存在。"
            : null;

    /// The personality, or Easygoing when none was chosen yet.
    public static PersonaDef Personality(CharacterSave save)
        => PersonaCatalog.FindPersonality(save.Setup?.Personality) ?? PersonaCatalog.Personalities[0];

    public static IEnumerable<PersonaDef> Traits(CharacterSave save)
        => (save.Setup?.Traits ?? []).Select(PersonaCatalog.FindTrait).OfType<PersonaDef>();

    /// A trait that needs a pregnancy role works only with it.
    public static bool IsActive(CharacterSave save, PersonaDef trait) => trait.Role switch
    {
        ItemRole.Carry => save.Pregnancy.Enabled && save.Pregnancy.CanCarry,
        ItemRole.Breed => save.Pregnancy.Enabled && save.Pregnancy.CanBreed,
        _ => true,
    };

    /// The personality's and active traits' effects together.
    public static Modifiers Effects(CharacterSave save)
        => Modifiers.Combine(Traits(save).Where(t => IsActive(save, t)).Select(t => t.Effects).Prepend(Personality(save).Effects));
}
