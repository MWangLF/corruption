namespace Corruption.Core;

/// The plugin Corruption works with for climaxes: Slappy & Grabby, Cummy, or both together.
public enum ClimaxEffect
{
    Slappy,
    Cummy,

    /// Both at once: Slappy & Grabby plays the climax and its links count, Cummy layers and judges creampies, and
    /// Corruption judges them itself only while Cummy can't.
    Both,
}

/// What Slappy's heart says, as bits, and how long Corruption waits for it.
public static class SlappyRules
{
    /// The heart's climax can be pressed now.
    public const int CanClimax = 1;

    /// There's fluid on the player.
    public const int Dirty = 4;

    /// One of the player's holes is filled.
    public const int Filled = 8;

    /// Slappy's link spots that are holes.
    public const int SpotPussy = 0;
    public const int SpotAnus = 1;
    public const int SpotOral = 2;

    /// The opening a link is into, for reading contact: a hole, or the mouth. Null for hands and the rest.
    public static string? OpeningOf(int spot) => spot == SpotOral ? ContactAim.Mouth : HoleOf(spot);

    /// The hole of a link's spot, or null for a spot that isn't one (oral, hands and the rest).
    public static string? HoleOf(int spot) => spot switch
    {
        SpotPussy => CreampieAim.Pussy,
        SpotAnus => CreampieAim.Ass,
        _ => null,
    };

    /// The act a link scene counts as: one act, with its own fatigue, that is never a new animation.
    public static readonly ActEntry LinkAct = new() { ModDirectory = "slappy-link", ModName = "Slappy & Grabby link" };

    public static bool IsLinkAct(ActEntry act) => act.Key == LinkAct.Key;

    /// Seconds a partner must have been linked inside with the character not filled before being filled counts as their
    /// climax. Slappy answers nothing for the first second it's asked, so a fill already there when a link starts, or
    /// when Slappy loads, would otherwise read as one.
    public const int EmptySamplesBeforeClimax = 3;

    /// After the character's own climax, fluid appearing on them within this long is taken to be their own.
    public static readonly TimeSpan OwnFluidFor = TimeSpan.FromSeconds(15);

    /// Fluid appearing within this long of a partner's credited climax is theirs, whatever else happened.
    public static readonly TimeSpan PartnerFluidFor = TimeSpan.FromSeconds(30);

    /// A creampie Slappy hasn't shown as filled within this long was never shown.
    public static readonly TimeSpan ShownWithin = TimeSpan.FromSeconds(60);
}

/// The holes Corruption has counted a creampie in while Slappy is the judge's eyes: Slappy says whether the player is
/// filled, never which hole, so the holes are kept here. They're forgotten when Slappy stops reporting the player
/// filled (pushed out, cleaned up), or never started to.
public sealed class SlappyFill
{
    private readonly HashSet<string> holes = new(StringComparer.Ordinal);
    private DateTime since;
    private bool shown;

    public IReadOnlyCollection<string> Holes => holes;

    /// Counts a creampie in that hole: "creampied", or "refreshed" when it's still counted as filled.
    public string Creampie(DateTime now, string hole)
    {
        if (holes.Count == 0) shown = false;
        since = now;
        return holes.Add(hole) ? "creampied" : "refreshed";
    }

    /// Each second, with whether Slappy reports the player filled.
    public void Update(DateTime now, bool filled)
    {
        if (holes.Count == 0) return;
        if (filled) shown = true;
        else if (shown || now - since >= SlappyRules.ShownWithin) holes.Clear();
    }

    public void Clear() => holes.Clear();
}

/// One Slappy link between the local character and another player: who, which way, and Slappy's spot.
public readonly record struct SlappyLink(PeerRecord Other, bool IntoMe, int Spot)
{
    /// The hole on the receiving side, or null for a spot that isn't one.
    public string? Hole => SlappyRules.HoleOf(Spot);
}

public sealed partial class SceneEngine
{
    /// "Count Slappy links as scenes", from Settings.
    public bool CountSlappyLinks { get; set; } = true;

    /// The links from the last sample.
    private IReadOnlyList<SlappyLink> slappyLinks = [];

    /// Seconds in a row with someone linked inside this character and Slappy reporting them not filled.
    private int emptyLinkedSamples;

    /// The partner a link makes a scene with, or null. Whatever stops any scene stops this one too.
    private PeerRecord? LinkScenePartner(SceneFailure failure)
    {
        if (!CountSlappyLinks || slappyHeart is null || slappyLinks.Count == 0) return null;
        if (failure is SceneFailure.NeedsSetup or SceneFailure.Paused or SceneFailure.Hidden or SceneFailure.Lalafell) return null;
        var links = slappyLinks.Where(l => !host.IsExcluded(l.Other)).ToList();
        if (links.Count == 0) return null;
        // Whoever is inside this character first, then whoever they're inside, then anyone linked at all.
        var best = links.Where(l => l.IntoMe && l.Hole is not null).Cast<SlappyLink?>().FirstOrDefault()
                   ?? links.Where(l => !l.IntoMe).Cast<SlappyLink?>().FirstOrDefault()
                   ?? links[0];
        return best.Other;
    }

    /// The hole of the one link running from that player into this character. Null with none, or one into each hole.
    /// The Slappy links with this player that go into an opening, for reading contact the way Slappy does.
    public IReadOnlyList<(bool IntoOwn, string Opening)> LinkedOpenings(PeerRecord other)
        => [.. slappyLinks.Where(l => l.Other.Key == other.Key && SlappyRules.OpeningOf(l.Spot) is not null).Select(l => (l.IntoMe, SlappyRules.OpeningOf(l.Spot)!))];

    private string? LinkedHole(PeerRecord giver)
    {
        var holes = slappyLinks.Where(l => l.IntoMe && l.Hole is not null && l.Other.Key == giver.Key).Select(l => l.Hole!).Distinct().ToList();
        return holes.Count == 1 ? holes[0] : null;
    }

    /// Slappy never says a climax happened, only that this character is filled. Turning from not filled to filled
    /// while a partner is linked inside is their climax there, whether they fired it in Corruption, in Slappy, or
    /// don't have Corruption at all. A second load while still filled changes nothing, so it isn't seen.
    private void NoteSlappyClimax(DateTime now)
    {
        if (slappyHeart is not { } heart || !CountSlappyLinks)
        {
            emptyLinkedSamples = 0;
            return;
        }
        var inside = slappyLinks.Where(l => l.IntoMe && l.Hole is not null && !host.IsExcluded(l.Other)).ToList();
        if (inside.Count == 0)
        {
            emptyLinkedSamples = 0;
            return;
        }
        if ((heart & SlappyRules.Filled) == 0)
        {
            emptyLinkedSamples++;
            return;
        }
        var seenEmpty = emptyLinkedSamples >= SlappyRules.EmptySamplesBeforeClimax;
        emptyLinkedSamples = 0;
        if (!seenEmpty || WhoFilled(inside) is not var (giver, hole)) return;
        CreditPartnerClimax(now, giver, hole);
    }

    /// One link inside: that player and hole. Several: whichever of them the bones read inside a hole they're linked
    /// into, when that's exactly one. Otherwise nobody.
    private (PeerRecord Giver, string Hole)? WhoFilled(IReadOnlyList<SlappyLink> inside)
    {
        var pairs = inside.Select(l => (Giver: l.Other, Hole: l.Hole!)).DistinctBy(p => (p.Giver.Key, p.Hole)).ToList();
        if (pairs.Count == 1) return pairs[0];
        var read = pairs.Select(p => p.Giver).DistinctBy(g => g.Key)
            .Select(g => (Giver: g, Hole: host.InsideOf(g, BodyOf(g)?.Anatomy ?? Anatomy.NotSet, save.Anatomy)))
            .Where(r => r.Hole is not null && pairs.Any(p => p.Giver.Key == r.Giver.Key && p.Hole == r.Hole))
            .ToList();
        return read.Count == 1 ? (read[0].Giver, read[0].Hole!) : null;
    }

    /// Lands a climax read from Slappy in its hole, through the judge in use. A giver without a tag is taken to have a
    /// penis, since they filled this character; one with a tag follows the usual anatomy rules.
    private void LandFromSlappy(DateTime now, PeerRecord peer, string hole)
    {
        // "Get layered" is Cummy's setting: with Slappy the holes' own settings decide.
        if (!LayerOnPartnerClimax && !SlappyOnly) return;
        var anatomy = BodyOf(peer)?.Anatomy ?? Anatomy.NotSet;
        if (!LandingSpots.CanTake(hole, anatomy, save.Anatomy)) return;
        var parts = host.AimParts(peer, anatomy) is { Count: > 0 } aimed ? aimed : Shuffled();
        if (CreampieFor(now, peer, hole, parts)) return;
        LayerSelfFor(peer, parts);
    }

    /// "Integration", from Settings. A value that isn't one of the three counts as Slappy.
    public ClimaxEffect ClimaxEffect
    {
        get;
        set => field = value is ClimaxEffect.Cummy or ClimaxEffect.Both ? value : ClimaxEffect.Slappy;
    } = ClimaxEffect.Slappy;

    /// Slappy & Grabby is chosen, alone or with Cummy, whether or not it's there.
    public bool SlappyChosen => ClimaxEffect != ClimaxEffect.Cummy;

    /// "Start Slappy links in scenes", from Settings.
    public bool StartSlappyLinks { get; set; } = true;

    /// Creampies Corruption judges itself can land in the pussy, or the ass, from Settings.
    public bool TakePussyCreampies { get; set; } = true;
    public bool TakeAssCreampies { get; set; } = true;

    /// Slappy's heart bits from the last sample. Null while Slappy isn't available, or isn't the integration chosen.
    private int? slappyHeart;

    private readonly SlappyFill slappyFill = new();

    /// Slappy is chosen and available.
    public bool SlappyInUse => SlappyChosen && slappyHeart is not null;

    /// Cummy is chosen, alone or with Slappy. Alone, nothing of Slappy's is read or asked for.
    public bool CummyInUse => ClimaxEffect != ClimaxEffect.Slappy;

    /// Slappy is chosen, there or not, so Cummy is never asked: Corruption judges creampies itself, and nothing is
    /// layered. While Slappy is missing nothing shows a climax and no creampie is counted; Cummy doesn't stand in.
    public bool SlappyOnly => ClimaxEffect == ClimaxEffect.Slappy;

    /// The holes Corruption counts as filled while it judges creampies itself.
    public IReadOnlyCollection<string> SlappyFilledHoles => slappyFill.Holes;

    /// The least stages the marked factor counts: a flat step while Slappy reports fluid on or in the character.
    private int SlappyMarkedStages
        => SlappyInUse && (slappyHeart & (SlappyRules.Dirty | SlappyRules.Filled)) != 0 ? balance.SlappyMarkedStages : 0;

    /// Slappy reports fluid on the character.
    public bool IsMarked => SlappyInUse && (slappyHeart & SlappyRules.Dirty) is > 0;

    /// Each sample: what having Slappy in use unlocks, and whether the player is still filled.
    private void NoteSlappy(DateTime now)
    {
        if (SlappyInUse && !save.HadSlappy && save.Setup is not null)
        {
            save.HadSlappy = true;
            dirty = true;
        }
        if (slappyHeart is { } heart) slappyFill.Update(now, (heart & SlappyRules.Filled) != 0);
        else slappyFill.Clear();
        // Both Ways, as Cummy's creampies give it.
        if (save.Setup is not null && save.BothWays == 0 && slappyFill.Holes.Count >= 2)
        {
            save.BothWays = 1;
            dirty = true;
        }
        NotePainted(now);
    }

    /// Whether Slappy reported fluid on the character at the last sample. Null before the first one with Slappy there,
    /// so fluid already on them when Slappy loads isn't counted.
    private bool? wasMarked;

    /// Slappy only says whether there is fluid on the character, never where, how much or whose. Going from clean to
    /// marked in a scene with a partner is being painted by them, unless it follows the character's own climax and no
    /// climax of the partner's. A second load while still marked changes nothing, so it isn't seen.
    private void NotePainted(DateTime now)
    {
        // With both chosen and Cummy counting its own layers, a load is counted there and not a second time here.
        if (!SlappyInUse || (CummyInUse && stages is not null))
        {
            wasMarked = null;
            return;
        }
        var marked = IsMarked;
        var appeared = wasMarked == false && marked;
        wasMarked = marked;
        if (!appeared || save.Setup is null || save.Paused || Exclusion != Exclusion.None) return;
        if (lastTickPartner is not { } partner || (now - lastTickUtc).TotalSeconds > balance.PartnerClimaxRecencySeconds) return;
        var theirs = lastClimaxCredit.TryGetValue(partner, out var credited) && now - credited <= SlappyRules.PartnerFluidFor;
        var mine = lastOwnClimax is { } own && now - own <= SlappyRules.OwnFluidFor;
        if (mine && !theirs) return;
        goals.Record(GoalKind.LayersReceived);
        Crave(now, CravingKind.Layer);
        dirty = true;
    }

    private bool TakesCreampie(string hole) => hole == CreampieAim.Pussy ? TakePussyCreampies : TakeAssCreampies;

    // ── Links ──────────────────────────────────────────────────────────────────

    /// Partner and hole Slappy has been asked for in this scene, so a refusal or a declined prompt isn't asked again.
    private readonly HashSet<(string Partner, string Hole)> askedLinks = [];

    /// The links Corruption started, which are the only ones it ends.
    private readonly List<(PeerRecord Partner, string Hole)> ownLinks = [];

    /// Each verified second with a partner: a link from this character into the hole their penis is inside, by bones.
    /// Only the giver asks, so the partner is never prompted for something their own client started.
    private void UpdateLinks(PeerRecord partner)
    {
        if (!SlappyInUse || !StartSlappyLinks || save.Paused || host.IsExcluded(partner)) return;
        if (host.InsideOnto(partner, save.Anatomy, BodyOf(partner)?.Anatomy ?? Anatomy.NotSet) is not { } hole) return;
        // Moved to the other hole: the link Corruption started at the first one ends.
        foreach (var other in ownLinks.Where(l => l.Partner.Key == partner.Key && l.Hole != hole).ToList()) EndLink(other);
        if (!askedLinks.Add((partner.Key, hole))) return;
        // Null: that link was going already, by the player's own hand, and stays theirs.
        if (host.SlappyStartLink(partner, hole) is { Length: 0 }) ownLinks.Add((partner, hole));
    }

    /// A link that was really going can be asked for again in this scene; one that never started was refused.
    private void EndLink((PeerRecord Partner, string Hole) link)
    {
        ownLinks.Remove(link);
        if (host.SlappyEndLink(link.Partner, link.Hole)) askedLinks.Remove((link.Partner.Key, link.Hole));
    }

    /// The scene is over, or the safeword was used: every link Corruption started ends.
    private void EndLinks()
    {
        foreach (var link in ownLinks.ToList()) EndLink(link);
        askedLinks.Clear();
    }
}
