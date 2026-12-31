using System.Numerics;
using Corruption.Core;

namespace Corruption.Tests;

public class ContactAimTests
{
    // A receiver standing upright, facing +Z.
    private static readonly Vector3 PussyAt = new(0, 0.85f, 0.02f);
    private static readonly Vector3 AssAt = new(0, 0.88f, -0.06f);
    private static readonly Vector3 HipsAt = new(0, 1.0f, 0);
    private static readonly Vector3 LipsAt = new(0, 1.5f, 0.1f);
    private static readonly Vector3 HeadAt = new(0, 1.5f, 0);

    private static ShotAim.BoneLookup Lookup(Dictionary<string, Vector3> bones) => names =>
    {
        var found = names.Where(bones.ContainsKey).Select(n => bones[n]).ToList();
        return found.Count == 0 ? null : found.Aggregate(Vector3.Zero, (a, b) => a + b) / found.Count;
    };

    private static readonly ShotAim.BoneLookup Receiver = Lookup(new()
    {
        ["iv_omanko"] = PussyAt, ["iv_koumon"] = AssAt, ["j_kosi"] = HipsAt, ["j_f_ulip_01_l"] = LipsAt, ["j_kao"] = HeadAt,
    });

    private static readonly ShotAim.BoneLookup Vanilla = Lookup(new() { ["j_kosi"] = HipsAt, ["j_f_ulip_01_l"] = LipsAt, ["j_kao"] = HeadAt });

    /// A 20 cm shaft that has gone <paramref name="depth"/> of itself through <paramref name="at"/> toward <paramref name="inward"/>.
    private static ShotAim.BoneLookup Into(Vector3 at, Vector3 inward, float depth, float length = 0.2f)
    {
        var way = Vector3.Normalize(inward - at);
        return Lookup(new() { ["iv_ochinko_f"] = at + way * length * depth, ["iv_ochinko_a"] = at - way * length * (1 - depth) });
    }

    private static readonly IReadOnlyList<string> All = [CreampieAim.Pussy, CreampieAim.Ass, ContactAim.Mouth];

    /// A 20 cm shaft with its base this far from the opening, pointing sideways: nowhere near straight in.
    private static ShotAim.BoneLookup Sideways(Vector3 at, float far)
    {
        var root = at + new Vector3(0, 0, far);
        return Lookup(new() { ["iv_ochinko_a"] = root, ["iv_ochinko_f"] = root + new Vector3(0.2f, 0, 0) });
    }

    [Fact]
    public void ALinkedShaftIsMeasuredFromItsBaseWhateverItsAngle()
    {
        Assert.Null(ContactAim.Find(Sideways(PussyAt, 0.05f), Receiver, All));
        var entry = ContactAim.Linked(Sideways(PussyAt, 0.05f), Receiver, CreampieAim.Pussy);
        Assert.Equal(0.75f, entry!.Value.Depth, 3);
    }

    [Fact] public void ALinkedShaftOutOfReachIsNotIn() => Assert.Null(ContactAim.Linked(Sideways(PussyAt, 0.3f), Receiver, CreampieAim.Pussy));

    [Fact]
    public void ALinkIsInReachWithinSlappysBend()
    {
        Assert.True(ContactAim.LinkInReach(Sideways(PussyAt, 0.4f), Receiver, CreampieAim.Pussy));
        Assert.False(ContactAim.LinkInReach(Sideways(PussyAt, 0.5f), Receiver, CreampieAim.Pussy));
        Assert.Null(ContactAim.LinkInReach(Sideways(PussyAt, 0.1f), Vanilla, CreampieAim.Pussy));
        Assert.Null(ContactAim.LinkInReach(Vanilla, Receiver, CreampieAim.Pussy));
    }

    [Fact] public void ALinkNeedsTheOpeningsBone() => Assert.Null(ContactAim.Linked(Sideways(PussyAt, 0.05f), Vanilla, CreampieAim.Pussy));

    [Fact]
    public void ALinkMeasuresFromTheHipsOnABodyWithNoHoleBones()
    {
        // The spot the reader places from the hips stands in for the bone, for a link only.
        var body = Lookup(new() { ["j_kosi"] = HipsAt, [LinkSpot.Pussy] = PussyAt, [LinkSpot.Ass] = AssAt });
        Assert.Equal(ContactAim.Linked(Sideways(PussyAt, 0.05f), Receiver, CreampieAim.Pussy), ContactAim.Linked(Sideways(PussyAt, 0.05f), body, CreampieAim.Pussy));
        Assert.NotNull(ContactAim.Linked(Sideways(AssAt, 0.05f), body, CreampieAim.Ass));
        Assert.True(ContactAim.LinkInReach(Sideways(PussyAt, 0.4f), body, CreampieAim.Pussy));
        // Without a link it's no opening at all.
        Assert.Null(ContactAim.Find(Into(PussyAt, HipsAt, 0.5f), body, All));
        // A bone of its own wins over the spot.
        var both = Lookup(new() { ["iv_omanko"] = PussyAt, [LinkSpot.Pussy] = PussyAt + new Vector3(0, 0, 1) });
        Assert.NotNull(ContactAim.Linked(Sideways(PussyAt, 0.05f), both, CreampieAim.Pussy));
    }

    [Fact]
    public void ALinkGoesByTheSoftShaftWhenTheErectOneIsGoneOrShrunkAway()
    {
        var root = PussyAt + new Vector3(0, 0, 0.05f);
        var soft = new Dictionary<string, Vector3> { ["iv_funyachin_phy_a"] = root, ["iv_funyachin_phy_d"] = root + new Vector3(0.1f, 0, 0) };
        var entry = ContactAim.Linked(Lookup(soft), Receiver, CreampieAim.Pussy);
        Assert.Equal(0.5, entry!.Value.Depth, 3);

        // Erect bones collapsed to a point: still the soft one.
        var shrunk = new Dictionary<string, Vector3>(soft) { ["iv_ochinko_a"] = root, ["iv_ochinko_f"] = root };
        Assert.Equal(0.5, ContactAim.Linked(Lookup(shrunk), Receiver, CreampieAim.Pussy)!.Value.Depth, 3);

        // A shown erect one wins.
        var erect = new Dictionary<string, Vector3>(soft) { ["iv_ochinko_a"] = root, ["iv_ochinko_f"] = root + new Vector3(0.2f, 0, 0) };
        Assert.Equal(0.75, ContactAim.Linked(Lookup(erect), Receiver, CreampieAim.Pussy)!.Value.Depth, 3);
    }

    [Fact]
    public void HipSpotsFollowTheBodyAsItTurns()
    {
        var hips = new Vector3(0, 1, 0);
        var rest = Quaternion.CreateFromYawPitchRoll(0.3f, 1.2f, -0.4f);
        var standing = LinkSpot.Of(hips, rest, rest).ToDictionary(s => s.Name, s => s.At);
        Assert.Equal(2, standing.Count);
        // About 19 cm from the hips, and the two a few centimetres apart.
        Assert.InRange(Vector3.Distance(standing[LinkSpot.Pussy], hips), 0.15f, 0.22f);
        Assert.InRange(Vector3.Distance(standing[LinkSpot.Pussy], standing[LinkSpot.Ass]), 0.03f, 0.09f);

        // Lay the body down: every spot turns about the hips with it.
        var lay = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2);
        var lying = LinkSpot.Of(hips, lay * rest, rest).ToDictionary(s => s.Name, s => s.At);
        foreach (var (name, at) in standing)
            Assert.True(Vector3.Distance(hips + Vector3.Transform(at - hips, lay), lying[name]) < 1e-4f);

        Assert.Null(LinkSpot.NameOf(ContactAim.Mouth));
    }

    [Fact]
    public void ALinkBetweenBodiesWithNoBonesIsStillContact()
    {
        // Measured where the bones can tell.
        var measured = ContactAim.LinkedOrKnown(Receiver, Sideways(PussyAt, 0.05f), [(true, CreampieAim.Pussy)]);
        Assert.True(measured!.Value.Measured);
        Assert.True(measured.Value.Depth > 0);

        // No penis bones on the giver, or no bones read at all: the link's word, with no depth.
        foreach (var known in new[]
                 {
                     ContactAim.LinkedOrKnown(Receiver, Vanilla, [(true, CreampieAim.Pussy)]),
                     ContactAim.LinkedOrKnown(null, null, [(true, CreampieAim.Pussy)]),
                 })
        {
            Assert.Equal(new Contact(false, CreampieAim.Pussy, 0, Measured: false), known);
        }
        Assert.True(ContactAim.LinkedOrKnown(Vanilla, Vanilla, [(false, ContactAim.Mouth)])!.Value.Entering);
        Assert.Null(ContactAim.LinkedOrKnown(Receiver, Vanilla, []));
    }

    [Fact]
    public void AContactWithNoDepthCountsTimeButNotDepthOrPace()
    {
        var tally = new ContactTally();
        for (var i = 0; i < 10; i++) tally.Add(new ContactState(new Contact(false, CreampieAim.Pussy, 0, Measured: false), 0, 0, true));
        var tick = tally.Take();
        Assert.True(tick.Counted);
        Assert.Equal(CreampieAim.Pussy, tick.Opening);
        Assert.False(tick.IsDeep);
        Assert.False(tick.IsFast);
        Assert.Equal(1, Rhythm.ArousalFactor(tick, new Balance()));
    }

    [Fact]
    public void TheLineLeavesOutWhatWasNotMeasured()
    {
        var known = new ContactState(new Contact(false, CreampieAim.Pussy, 0, Measured: false), 0, 0, true);
        Assert.Equal("Bob is in your pussy", ContactText.Line(known, "Bob B"));
        var measured = new ContactState(new Contact(false, CreampieAim.Pussy, 0.5), 40, 0, true);
        Assert.Equal("Bob is in your pussy, 40 strokes a minute", ContactText.Line(measured, "Bob B"));
        Assert.Equal("Bob is in your pussy, holding still", ContactText.Line(measured with { Strokes = 0 }, "Bob B"));
        Assert.Equal("", ContactText.Line(ContactState.None, "Bob B"));
    }

    [Fact]
    public void AMomentKnownOnlyByTheLinkDoesNotDropTheMeasure()
    {
        var t = new ContactTracker();
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        t.Update(start, new Contact(false, CreampieAim.Pussy, 0.5));
        var blink = t.Update(start.AddSeconds(0.2), new Contact(false, CreampieAim.Pussy, 0, Measured: false));
        Assert.True(blink.Contact!.Value.Measured);
        Assert.Equal(0.5, blink.Contact.Value.Depth);
        // Past the gap it's the link's word alone.
        var later = t.Update(start.AddSeconds(1), new Contact(false, CreampieAim.Pussy, 0, Measured: false));
        Assert.False(later.Contact!.Value.Measured);
    }

    [Fact]
    public void LinkedContactSaysWhoIsEntering()
    {
        var into = ContactAim.BetweenLinked(Receiver, Sideways(PussyAt, 0.05f), [(true, CreampieAim.Pussy)]);
        Assert.False(into!.Value.Entering);
        var from = ContactAim.BetweenLinked(Sideways(LipsAt, 0.1f), Receiver, [(false, ContactAim.Mouth)]);
        Assert.True(from!.Value.Entering);
        Assert.Equal(ContactAim.Mouth, from.Value.Opening);
        Assert.Null(ContactAim.BetweenLinked(Receiver, Sideways(PussyAt, 0.05f), []));
    }

    [Theory]
    [InlineData(0.2f)]
    [InlineData(0.5f)]
    [InlineData(1f)]
    public void DepthIsTheShaftPastTheOpening(float depth)
    {
        var entry = ContactAim.Find(Into(PussyAt, HipsAt, depth), Receiver, All);
        Assert.Equal(CreampieAim.Pussy, entry?.Opening);
        Assert.Equal(depth, entry!.Value.Depth, 3);
    }

    [Fact] public void Ass() => Assert.Equal(CreampieAim.Ass, ContactAim.Find(Into(AssAt, HipsAt, 0.5f), Receiver, All)?.Opening);

    [Fact] public void Mouth() => Assert.Equal(ContactAim.Mouth, ContactAim.Find(Into(LipsAt, HeadAt, 0.5f), Receiver, All)?.Opening);

    [Fact] public void TipOnlyTouchingIsNotIn() => Assert.Null(ContactAim.Find(Into(PussyAt, HipsAt, 0), Receiver, All));

    [Fact]
    public void AcrossTheOutsideIsNotIn()
    {
        // Lying along the crotch, right against both openings.
        var grinding = Lookup(new() { ["iv_ochinko_f"] = PussyAt + new Vector3(0, -0.02f, 0.1f), ["iv_ochinko_a"] = PussyAt + new Vector3(0, -0.02f, -0.1f) });
        Assert.Null(ContactAim.Find(grinding, Receiver, All));
    }

    [Fact]
    public void NoBaseOrACollapsedShaftIsNoContact()
    {
        Assert.Null(ContactAim.Find(Lookup(new() { ["iv_ochinko_f"] = PussyAt }), Receiver, All));
        Assert.Null(ContactAim.Find(Into(PussyAt, HipsAt, 0.5f, length: 0.01f), Receiver, All));
    }

    [Fact]
    public void BothWaysRound()
    {
        var shaft = Into(PussyAt, HipsAt, 0.5f);
        var (entered, _) = ContactAim.Between(Receiver, Anatomy.Vagina, shaft, Anatomy.Penis);
        Assert.Equal(new Contact(false, CreampieAim.Pussy, entered!.Value.Depth), entered);
        var (entering, _) = ContactAim.Between(shaft, Anatomy.Penis, Receiver, Anatomy.Vagina);
        Assert.True(entering!.Value.Entering);
    }

    [Fact]
    public void AnatomyDecidesWhatCanBeEntered()
    {
        Assert.Equal([CreampieAim.Ass, ContactAim.Mouth], ContactAim.Openings(Anatomy.Penis, Anatomy.Penis, Into(PussyAt, HipsAt, 0.5f)));
        Assert.Empty(ContactAim.Openings(Anatomy.Vagina, Anatomy.Vagina, Into(PussyAt, HipsAt, 0.5f)));
        // Not set with a collapsed penis is a body that hides it.
        Assert.Empty(ContactAim.Openings(Anatomy.Vagina, Anatomy.NotSet, Into(PussyAt, HipsAt, 0.5f, length: 0.01f)));
        Assert.NotEmpty(ContactAim.Openings(Anatomy.Vagina, Anatomy.NotSet, Into(PussyAt, HipsAt, 0.5f)));
    }

    [Fact]
    public void BodiesWithoutHoleBonesCantBeRead()
    {
        Assert.Equal((null, false), ContactAim.Between(Vanilla, Anatomy.Vagina, Into(PussyAt, HipsAt, 0.5f), Anatomy.Penis));
        Assert.Equal((null, false), ContactAim.Between(Receiver, Anatomy.Vagina, Vanilla, Anatomy.Penis));
        // Apart, but readable.
        Assert.Equal((null, true), ContactAim.Between(Receiver, Anatomy.Vagina, Into(new(5, 1, 5), new(5, 2, 5), 0.5f), Anatomy.Penis));
    }

    [Fact]
    public void EveryBoneReadIsListed()
    {
        var asked = new HashSet<string>();
        ShotAim.BoneLookup Spy(ShotAim.BoneLookup inner) => names => { asked.UnionWith(names); return inner(names); };
        ContactAim.Between(Spy(Receiver), Anatomy.Both, Spy(Into(PussyAt, HipsAt, 0.5f)), Anatomy.NotSet);
        Assert.Subset(ContactAim.Bones.ToHashSet(), asked);
    }

    [Fact]
    public void ADeepThrustIsACreampie()
    {
        // The tip is 12 cm past the hole, out of the tip's own reach.
        var deep = Into(PussyAt, HipsAt, 0.6f);
        Assert.True(Vector3.Distance(ShotAim.PenisTipPoint(deep)!.Value, PussyAt) > ShotAim.InsideRadius);
        Assert.Equal(CreampieAim.Pussy, CreampieAim.Inside(deep, Receiver, Anatomy.Penis, Anatomy.Vagina));
    }
}

public class ContactTextTests
{
    [Fact] public void Entering() => Assert.Equal("You're in Bob's ass", ContactText.Describe(new(true, "ass", 1), "Bob B"));
    [Fact] public void Entered() => Assert.Equal("Bob is in your mouth", ContactText.Describe(new(false, "mouth", 1), "Bob B"));
    [Fact] public void Unnamed() => Assert.Equal("Your partner is in your pussy", ContactText.Describe(new(false, "pussy", 1), null));
}

public class ContactTrackerTests
{
    private static readonly DateTime T0 = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// Feeds 20 readings a second of <paramref name="depth"/> by time.
    private static ContactState Feed(ContactTracker t, double from, double to, Func<double, double?> depth, string opening = "pussy")
    {
        for (var i = (int)Math.Round(from * 20); i < (int)Math.Round(to * 20); i++)
            t.Update(T0.AddSeconds(i / 20.0), depth(i / 20.0) is { } d ? new Contact(false, opening, d) : null);
        return t.State;
    }

    private static Func<double, double?> Swing(double perMinute, double low = 0.2, double high = 0.8)
        => s => low + (high - low) * (1 - Math.Cos(s * perMinute / 60 * 2 * Math.PI)) / 2;

    [Theory]
    [InlineData(10)]
    [InlineData(60)]
    [InlineData(120)]
    [InlineData(180)]
    public void SteadyPace(double perMinute) => Assert.InRange(Feed(new(), 0, 15, Swing(perMinute)).Strokes, perMinute * 0.9, perMinute * 1.1);

    [Fact]
    public void HoldingStillIsZero()
    {
        var t = new ContactTracker();
        Feed(t, 0, 10, Swing(60));
        var state = Feed(t, 10, 16, _ => 0.2);
        Assert.Equal(0, state.Strokes);
        Assert.NotNull(state.Contact);
        Assert.True(state.Speed < 0.01);
    }

    [Fact] public void IdleSwayIsZero() => Assert.Equal(0, Feed(new(), 0, 10, Swing(30, 0.5, 0.6)).Strokes);

    [Fact] public void SpeedFollowsTheMovement() => Assert.InRange(Feed(new(), 0, 3.25, Swing(60)).Speed, 1, 2);

    [Fact]
    public void AShortGapChangesNothing()
    {
        var t = new ContactTracker();
        Feed(t, 0, 10, Swing(60));
        Assert.NotNull(Feed(t, 10, 10.4, _ => null).Contact);
        Assert.InRange(Feed(t, 10.4, 12, Swing(60)).Strokes, 50, 70);
    }

    [Fact]
    public void ALongGapEndsIt()
    {
        var t = new ContactTracker();
        Feed(t, 0, 10, Swing(60));
        Assert.Equal(ContactState.None, Feed(t, 10, 11, _ => null));
        Assert.Equal(0, Feed(t, 11, 11.1, Swing(60)).Strokes);
    }

    [Fact]
    public void AnotherOpeningStartsOver()
    {
        var t = new ContactTracker();
        Feed(t, 0, 10, Swing(60));
        var state = Feed(t, 10, 10.1, Swing(60), "ass");
        Assert.Equal("ass", state.Contact?.Opening);
        Assert.Equal(0, state.Strokes);
    }

    [Fact]
    public void UnreadableIsNotTheSameAsNone()
    {
        var t = new ContactTracker();
        Assert.False(t.Update(T0, null, readable: false).Readable);
        Assert.True(t.Update(T0.AddSeconds(1), null).Readable);
    }
}
