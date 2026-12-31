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
        [PersonaIds.Easygoing] = ["Easygoing", "Cheerful", "Calm"],
        [PersonaIds.Shy] = ["Quiet", "Bashful", "Gentle"],
        [PersonaIds.Reserved] = ["Thoughtful", "Serious", "Patient"],
        [PersonaIds.Romantic] = ["Tender", "Dreamy", "Warm"],
        [PersonaIds.Loyal] = ["Faithful", "Steadfast", "Devoted"],
        [PersonaIds.Lewd] = ["Cheeky", "Shameless", "Mischievous"],
        [PersonaIds.Exhibitionist] = ["Showy", "Confident", "Dramatic"],
        [PersonaIds.Dominant] = ["Bossy", "Headstrong", "Fearless"],
        [PersonaIds.Submissive] = ["Obedient", "Sweet", "Eager to please"],
        [PersonaIds.Bratty] = ["Stubborn", "Cheeky", "Spirited"],
        [PersonaIds.Playful] = ["Giggly", "Playful", "Lively"],
        [PersonaIds.Curious] = ["Curious", "Clever", "Wide-eyed"],
        [PersonaIds.Needy] = ["Clingy", "Cuddly", "Affectionate"],

        [PersonaIds.Hypersexual] = ["Restless", "Energetic", "Tireless"],
        [PersonaIds.Sensitive] = ["Ticklish", "Sensitive", "Soft-hearted"],
        [PersonaIds.Enduring] = ["Hardy", "Tough", "Determined"],
        [PersonaIds.MultiOrgasmic] = ["Excitable", "Bubbly", "Bright"],
        [PersonaIds.Edger] = ["Patient", "Composed", "Careful"],
        [PersonaIds.Messy] = ["Messy", "Carefree", "Grubby"],
        [PersonaIds.AttentionSeeker] = ["Loud", "Charming", "Attention-loving"],
        [PersonaIds.Clingy] = ["Clingy", "Loving", "Never far away"],
        [PersonaIds.QuickLearner] = ["Quick", "Bright", "Sharp"],
        [PersonaIds.Fertile] = ["Healthy", "Rosy", "Strong"],
        [PersonaIds.Virile] = ["Sturdy", "Bold", "Strong"],
        [PersonaIds.Greedy] = ["Greedy", "Hungry", "Demanding"],
        [PersonaIds.Thrifty] = ["Careful", "Tidy", "Sensible"],
        [PersonaIds.Lightweight] = ["Sleepy", "Dainty", "Light sleeper"],
    };

    /// For a parent whose personality can't be read.
    public static readonly IReadOnlyList<string> General = ["Mysterious", "Wild", "Dark-eyed", "Lucky", "Wilful", "Sweet-natured"];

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
