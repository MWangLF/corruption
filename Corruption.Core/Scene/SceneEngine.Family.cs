namespace Corruption.Core;

/// After the birth: lactation and milking, children, and the family tag.
public sealed partial class SceneEngine
{
    /// Milkings this session, for the family tag: partners count their own from it going up.
    private int sessionMilkings;
    private bool fullTold;
    private DateTime lastLactationSample = DateTime.MinValue;
    private string? lastKin;
    private bool kinPublished;
    private readonly Dictionary<string, KinTag> kins = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> milkCounts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> lastMilkCredit = new(StringComparer.OrdinalIgnoreCase);

    /// How close someone has to stand to milk, or be milked.
    public const double MilkReachYalms = 5;

    /// How long between asks to milk someone.
    public const double MilkAskSeconds = 5;

    /// How long after asking a rise in their milkings still counts as this character's doing.
    private const double MilkAskCreditSeconds = 15;

    private int milkAsks;
    private string? milkAskTarget;
    private DateTime lastMilkAsk = DateTime.MinValue;
    private string? lastMilkTag;
    private bool milkTagPublished;
    private readonly Dictionary<string, double> reach = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, int> milkAsksSeen = new(StringComparer.OrdinalIgnoreCase);

    /// The next conception is twins. From the Debug page.
    public bool ForceTwins { get; set; }

    /// A milking happened, with the milk taken from 0 to 100. For anything that wants to show it.
    public event Action<double>? Milked;

    public bool IsLactating(DateTime now) => Lactation.IsLactating(save.Pregnancy, now);

    public double MilkLevel(DateTime now) => Lactation.Level(save.Pregnancy, now);

    /// A nearby player's family tag, or null when they send none.
    public KinTag? KinOf(PeerRecord player) => kins.TryGetValue(player.Key, out var kin) ? kin : null;

    /// Once a second: the day turning over, being told about a full chest once, and milk not filling while paused.
    private void UpdateLactation(DateTime now)
    {
        var p = save.Pregnancy;
        var elapsed = lastLactationSample == DateTime.MinValue ? 0 : Math.Clamp((now - lastLactationSample).TotalSeconds, 0, 5);
        lastLactationSample = now;
        if (!Lactation.IsLactating(p, now))
        {
            fullTold = false;
            return;
        }
        if (save.Paused) Lactation.Hold(p, now, elapsed);
        if (Lactation.Rollover(p, now))
        {
            host.Notify("You went a day full of milk. You're aching until you're milked.");
            host.SaveProgress();
        }
        var full = Lactation.IsFull(p, now);
        if (full && !fullTold) host.Notify("You're full of milk. A climax in a scene, the Milk button or /corr milk will see to it.");
        fullTold = full;
    }

    /// The button and `/corr milk`. Null when it happened, otherwise why not.
    public string? MilkByHand(DateTime now)
    {
        if (IsExcluded) return SceneCheck.Describe(SceneFailure.Lalafell) + ".";
        if (!Lactation.IsLactating(save.Pregnancy, now)) return "You're not lactating.";
        if (save.Paused) return "You're paused.";
        if (save.Hidden) return "You're hidden.";
        var level = Lactation.Level(save.Pregnancy, now);
        if (level < Lactation.MilkFrom) return $"There isn't enough milk yet (it's at {Math.Floor(level):0}%).";
        // Anywhere, any time: with a partner in a scene it's theirs, otherwise nobody's.
        TakeMilk(now, verified && !solo ? Status.Partner : null);
        if (SlappyInUse && save.Pregnancy.GropeOnMilk) host.SlappyGrope(null);
        return null;
    }

    /// Whether this nearby player has milk to take and stands close enough. Whether they let it happen is theirs to say.
    public bool CanMilk(PeerRecord player)
        => !save.Paused && !save.Hidden && !IsExcluded && save.Setup is not null
            && kins.TryGetValue(player.Key, out var kin) && kin.Milk >= KinTag.MilkReady
            && reach.GetValueOrDefault(player.Key, double.MaxValue) <= MilkReachYalms;

    /// Asks to milk a nearby player. Null when the ask went out, otherwise why not. Their own Corruption decides
    /// whether it happens.
    public string? MilkOther(DateTime now, PeerRecord player)
    {
        if (IsExcluded) return SceneCheck.Describe(SceneFailure.Lalafell) + ".";
        if (save.Paused) return "You're paused.";
        if (save.Hidden) return "You're hidden.";
        if (!kins.TryGetValue(player.Key, out var kin) || kin.Milk == KinTag.MilkNone) return $"{player.Name} isn't lactating.";
        if (kin.Milk < KinTag.MilkReady) return $"{player.Name} doesn't have enough milk yet.";
        if (reach.GetValueOrDefault(player.Key, double.MaxValue) > MilkReachYalms) return $"{player.Name} is too far away.";
        if ((now - lastMilkAsk).TotalSeconds < MilkAskSeconds) return "Give it a moment.";
        milkAsks = milkAsks % MilkTag.MaxCount + 1;
        milkAskTarget = player.Key;
        lastMilkAsk = now;
        if (SlappyInUse && save.Pregnancy.GropeOnMilk) host.SlappyGrope(player);
        return null;
    }

    /// The ask stays up for half a minute, then goes.
    private void PublishMilk(DateTime now)
    {
        var asking = milkAskTarget is not null && !save.Paused && !save.Hidden && !IsExcluded
            && (now - lastMilkAsk).TotalSeconds < MilkTag.Seconds;
        var tag = asking ? new MilkTag(BondHashes.Of(milkAskTarget!), milkAsks).Format() : null;
        if (tag == lastMilkTag && milkTagPublished == tag is not null) return;
        if (tag is null && !milkTagPublished) return;
        if (!host.PublishMilkTag(tag)) return;
        lastMilkTag = tag;
        milkTagPublished = tag is not null;
    }

    /// Someone nearby asked to milk this character. It happens when they're allowed, close, and there's enough milk.
    private void BeMilkedBy(DateTime now, VisiblePlayer player)
    {
        var p = save.Pregnancy;
        if (!Lactation.IsLactating(p, now) || save.Paused || save.Hidden || IsExcluded) return;
        if (player.Distance > MilkReachYalms) return;
        var key = player.Player.Key;
        var allowed = p.MilkedBy switch
        {
            MilkConsent.Anyone => true,
            MilkConsent.Partners => Bonds.IsBondedWith(key)
                || (verified && !solo && string.Equals(Status.Partner?.Key, key, StringComparison.OrdinalIgnoreCase)),
            _ => false,
        };
        if (allowed) TakeMilk(now, player.Player);
    }

    /// Settings: who else may milk this character.
    public void SetMilkedBy(MilkConsent who)
    {
        if (save.Pregnancy.MilkedBy == who) return;
        save.Pregnancy.MilkedBy = who;
        host.SaveProgress();
    }

    /// Settings: whether milking by hand uses Slappy & Grabby's hands.
    public void SetGropeOnMilk(bool on)
    {
        if (save.Pregnancy.GropeOnMilk == on) return;
        save.Pregnancy.GropeOnMilk = on;
        host.SaveProgress();
    }

    /// Empties the milk when there's enough: Sins for it, the partner noted, and Slappy & Grabby asked to show it.
    private void TakeMilk(DateTime now, PeerRecord? partner)
    {
        if (save.Paused || save.Hidden) return;
        var amount = Lactation.Milk(save.Pregnancy, now);
        if (amount <= 0) return;
        var sins = Lactation.SinsFor(amount);
        Sins.Earn(save.Wallet, sins);
        sessionMilkings++;
        save.Pregnancy.LastMilkedBy = partner?.Key;
        fullTold = false;
        host.Notify(partner is null ? $"You were milked. +{sins} Sins." : $"{partner.Name} milked you. +{sins} Sins.");
        // Slappy & Grabby draws the milk. Nothing is drawn with Cummy chosen, or with Slappy & Grabby missing.
        if (SlappyInUse && save.Pregnancy.ShowMilk) host.SlappyMilk();
        Milked?.Invoke(amount);
        host.SaveProgress();
    }

    /// Settings: lactation after a birth. Off ends it at once.
    public void SetLactation(bool on)
    {
        var p = save.Pregnancy;
        if (p.LactationEnabled == on) return;
        p.LactationEnabled = on;
        if (!on) Lactation.Clear(p);
        host.SaveProgress();
    }

    /// Settings: whether a milking asks Slappy & Grabby to draw it.
    public void SetShowMilk(bool on)
    {
        if (save.Pregnancy.ShowMilk == on) return;
        save.Pregnancy.ShowMilk = on;
        host.SaveProgress();
    }

    /// The Family page: a child's name, up to twenty characters.
    public void NameChild(ChildRecord child, string name)
    {
        var trimmed = name.Trim();
        child.Name = trimmed.Length > ChildRecord.MaxNameLength ? trimmed[..ChildRecord.MaxNameLength] : trimmed;
        host.SaveProgress();
    }

    /// The Debug page: lactating from now, or full.
    public void DebugLactation(DateTime now, bool full)
    {
        var p = save.Pregnancy;
        if (!Lactation.IsLactating(p, now)) Lactation.Start(p, now);
        if (full) p.MilkEmptiedUtc = now.AddHours(-Lactation.HoursToFull);
        host.SaveProgress();
    }

    /// The children of a conception that just happened: one, or twins, each taking after both sides.
    private void ExpectChildren(PeerRecord father)
    {
        var mother = ChildTraits.Pool(PersonaBook.Personality(save).Id, PersonaBook.Traits(save).Select(t => t.Id));
        var his = PersonaOf(father) is { } persona ? ChildTraits.Pool(persona.Personality, persona.Traits) : ChildTraits.General;
        save.Pregnancy.Expecting = ChildTraits.Roll(random, ForceTwins ? 1 : balance.TwinChance, mother, his);
        ForceTwins = false;
    }

    /// Every nearby player's family tag, as of the last sample. For the Debug page.
    public IReadOnlyDictionary<string, KinTag> Kins => kins;

    /// The Debug page: a pregnancy from this father now, with its children rolled as a real one's are.
    public void DebugConceive(DateTime now, PeerRecord father)
    {
        PregnancyBook.Conceive(save.Pregnancy, now, father.Key);
        ExpectChildren(father);
        host.SaveProgress();
    }

    /// "child" or "twins", for what the carrier is told.
    private string ChildOrTwins() => PregnancyBook.ChildrenExpected(save.Pregnancy) >= ChildTraits.TwinCount ? "twins" : "child";

    /// What this character's family tag says now, or null for nothing to say.
    public KinTag? OwnKinAt(DateTime now)
    {
        var p = save.Pregnancy;
        if (!p.Enabled || save.Hidden || save.Setup is null || IsExcluded) return null;
        var expecting = PregnancyBook.IsConfirmed(p) ? PregnancyBook.ChildrenExpected(p) : 0;
        var born = p.ChildrenBorn;
        if (born == 0 && p.Fathered == 0 && expecting == 0 && !Lactation.IsLactating(p, now)) return null;
        var milk = !Lactation.IsLactating(p, now) ? KinTag.MilkNone
            : Lactation.IsFull(p, now) ? KinTag.MilkFull
            : Lactation.Level(p, now) >= Lactation.MilkFrom ? KinTag.MilkReady : KinTag.MilkLow;
        return KinTag.Of(born, p.Fathered, sessionMilkings, expecting, milk);
    }

    /// Written only when it changes, and gone when there's nothing to say.
    private void PublishKin(DateTime now)
    {
        var tag = OwnKinAt(now)?.Format();
        if (tag == lastKin && kinPublished == tag is not null) return;
        if (tag is null && !kinPublished) return;
        if (!host.PublishKinTag(tag)) return;
        lastKin = tag;
        kinPublished = tag is not null;
    }

    /// The partner's milking count going up during a scene with them, or just after this character asked to milk
    /// them, counts as one given. Someone just seen doesn't count, since the number could be from earlier. The same
    /// goes for an ask to milk this character: it has to appear while they're in view.
    private void ReadKin(DateTime now, IReadOnlyList<VisiblePlayer> visible)
    {
        kins.Clear();
        reach.Clear();
        var asks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var mine = selfKey is null ? null : BondHashes.Of(selfKey);
        foreach (var player in visible)
        {
            var key = player.Player.Key;
            reach[key] = player.Distance;
            var asked = player.Milk?.Count ?? 0;
            asks[key] = asked;
            if (milkAsksSeen.TryGetValue(key, out var before) && asked != before && asked > 0 && player.Milk!.Value.Target == mine)
                BeMilkedBy(now, player);
            if (player.Kin is not { } kin) continue;
            kins[key] = kin;
            var seen = milkCounts.TryGetValue(key, out var last);
            milkCounts[key] = kin.Milkings;
            if (!seen || kin.Milkings <= last || save.Paused) continue;
            var inScene = string.Equals(lastTickPartner, key, StringComparison.OrdinalIgnoreCase)
                && (now - lastTickUtc).TotalSeconds <= balance.PartnerClimaxRecencySeconds;
            var askedThem = string.Equals(milkAskTarget, key, StringComparison.OrdinalIgnoreCase)
                && (now - lastMilkAsk).TotalSeconds <= MilkAskCreditSeconds;
            if (!inScene && !askedThem) continue;
            if (lastMilkCredit.TryGetValue(key, out var credited) && (now - credited).TotalSeconds < balance.PartnerClimaxLimitSeconds) continue;
            lastMilkCredit[key] = now;
            save.Pregnancy.MilkingsGiven++;
            dirty = true;
        }
        milkAsksSeen = asks;
    }
}
