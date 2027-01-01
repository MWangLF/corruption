namespace Corruption.Core;

/// A child, as the family record keeps them. Traits are words only: nothing in the game reads them.
public sealed class ChildRecord
{
    /// What the player called them. Empty until they do.
    public string Name { get; set; } = "";

    /// One from each parent's side.
    public List<string> Traits { get; set; } = [];

    /// How many of the traits a check-up has revealed before the birth, counted from the first, the mother's side.
    public int Known { get; set; }

    public const int MaxNameLength = 20;
}

/// What children take after their parents: a few words for each personality and trait, and some for a parent nobody
/// can read.
public static class ChildTraits
{
    public const int TwinCount = 2;

    private static readonly Dictionary<string, string[]> Words = new()
    {
        [PersonaIds.Easygoing] = ["随和", "开朗", "沉稳"],
        [PersonaIds.Shy] = ["文静", "腼腆", "温柔"],
        [PersonaIds.Reserved] = ["深思", "认真", "有耐心"],
        [PersonaIds.Romantic] = ["柔情", "爱幻想", "温暖"],
        [PersonaIds.Loyal] = ["忠实", "坚定", "专一"],
        [PersonaIds.Lewd] = ["俏皮", "大胆", "淘气"],
        [PersonaIds.Exhibitionist] = ["爱表现", "自信", "戏剧化"],
        [PersonaIds.Dominant] = ["霸道", "倔强", "无畏"],
        [PersonaIds.Submissive] = ["乖巧", "甜美", "讨人喜欢"],
        [PersonaIds.Bratty] = ["固执", "顽皮", "精力充沛"],
        [PersonaIds.Playful] = ["爱笑", "爱玩", "活泼"],
        [PersonaIds.Curious] = ["好奇", "聪慧", "眼眸清亮"],
        [PersonaIds.Needy] = ["粘人", "爱撒娇", "亲昵"],

        [PersonaIds.Hypersexual] = ["好动", "活力十足", "不知疲倦"],
        [PersonaIds.Sensitive] = ["怕痒", "敏感", "心软"],
        [PersonaIds.Enduring] = ["皮实", "坚韧", "有毅力"],
        [PersonaIds.MultiOrgasmic] = ["易兴奋", "欢脱", "明快"],
        [PersonaIds.Edger] = ["沉得住气", "镇定", "谨慎"],
        [PersonaIds.Messy] = ["随性", "无忧无虑", "爱弄脏"],
        [PersonaIds.AttentionSeeker] = ["大嗓门", "迷人", "喜欢被关注"],
        [PersonaIds.Clingy] = ["爱粘人", "有爱心", "寸步不离"],
        [PersonaIds.QuickLearner] = ["机灵", "聪颖", "敏锐"],
        [PersonaIds.Fertile] = ["健康", "红润", "强壮"],
        [PersonaIds.Virile] = ["结实", "胆大", "有力"],
        [PersonaIds.Greedy] = ["贪心", "好胃口", "要求高"],
        [PersonaIds.Thrifty] = ["细心", "整洁", "懂事"],
        [PersonaIds.Lightweight] = ["贪睡", "娇小", "浅眠"],
    };

    /// For a parent whose personality can't be read.
    public static readonly IReadOnlyList<string> General = ["神秘", "野性", "深邃眼眸", "幸运", "任性", "心地善良"];

    /// The words for a personality or trait id; empty for one this version doesn't know.
    public static IReadOnlyList<string> Of(string? id) => id is not null && Words.TryGetValue(id, out var words) ? words : [];

    /// What one parent can pass on: their personality's words and each trait's, or the general ones.
    public static IReadOnlyList<string> Pool(string? personality, IEnumerable<string>? traits)
    {
        var pool = Of(personality).Concat((traits ?? []).SelectMany(Of)).Distinct().ToList();
        return pool.Count > 0 ? pool : General;
    }

    /// A third trait for a pregnancy that was doted on: one of the general ones the child doesn't have yet.
    public static void AddThird(Random random, ChildRecord child)
    {
        var free = General.Where(w => !child.Traits.Contains(w)).ToList();
        if (free.Count > 0) child.Traits.Add(free[random.Next(free.Count)]);
    }

    /// The children of one conception: one, or twins at the given chance, each with a word from each side.
    public static List<ChildRecord> Roll(Random random, double twinChance, IReadOnlyList<string> mother, IReadOnlyList<string> father)
    {
        var count = random.NextDouble() < twinChance ? TwinCount : 1;
        var children = new List<ChildRecord>();
        for (var i = 0; i < count; i++)
        {
            var hers = mother[random.Next(mother.Count)];
            // Two different words where the father's side has one to give.
            var others = father.Where(w => w != hers).ToList();
            var his = others.Count > 0 ? others[random.Next(others.Count)] : father[random.Next(father.Count)];
            children.Add(new ChildRecord { Traits = hers == his ? [hers] : [hers, his] });
        }
        return children;
    }
}
