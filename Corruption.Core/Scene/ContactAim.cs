using System.Numerics;

namespace Corruption.Core;

/// One body entering another: which opening, how deep as a fraction of the shaft, and how far the opening sits from it.
public readonly record struct Entry(string Opening, float Depth, float Distance);

/// What two scene partners' bodies are doing now. Entering is true when the local character is the one entering.
/// Measured is false when only a Slappy link says so: who is in whom is known, but the bones can't tell how deep, and
/// the depth is 0.
public readonly record struct Contact(bool Entering, string Opening, double Depth, bool Measured = true);

/// Where a shaft goes in, from both skeletons' bones. The depth idea, a fraction of the shaft past the opening, is as in
/// Entwine; nothing here moves a bone.
public static class ContactAim
{
    /// The third opening, which Cummy has no name for.
    public const string Mouth = "mouth";

    /// How far the shaft's direction may be from straight into the body, so one lying across the outside doesn't count.
    public const float MaxAngleDegrees = 60;

    /// Less of the shaft than this past the opening is still outside it.
    public const float MinDepth = 0.03f;

    private static readonly string[] Hips = ["j_kosi"];
    private static readonly string[] Head = ["j_kao"];

    /// An opening measured against the shaft: how far it is from it, how much of the shaft is past it, and the angle
    /// between the shaft and the way in (null when the body has no bone to tell by).
    public readonly record struct Reading(string Opening, float Distance, float Depth, float? Angle)
    {
        public bool IsInside => Distance <= ShotAim.InsideRadius && Depth >= MinDepth && Angle is <= MaxAngleDegrees;
    }

    /// Every opening among <paramref name="openings"/> the receiver's bones have, against the giver's shaft. Empty without
    /// a shaft: both its tip and base, far enough apart not to be a collapsed, hidden one.
    public static List<Reading> Readings(ShotAim.BoneLookup giver, ShotAim.BoneLookup receiver, IEnumerable<string> openings)
    {
        var readings = new List<Reading>();
        if (ShotAim.PenisTipPoint(giver) is not { } tip || ShotAim.PenisBasePoint(giver) is not { } root) return readings;
        var shaft = tip - root;
        var length = shaft.Length();
        if (length < ShotAim.MinShaft) return readings;

        foreach (var opening in openings)
        {
            if (PointOf(receiver, opening) is not { } at) continue;
            var along = Math.Clamp(Vector3.Dot(at - root, shaft) / (length * length), 0, 1);
            float? angle = null;
            if (receiver(opening == Mouth ? Head : Hips) is { } inward && (inward - at).Length() is > 1e-4f and var reach)
                angle = MathF.Acos(Math.Clamp(Vector3.Dot(shaft, inward - at) / (length * reach), -1, 1)) * 180 / MathF.PI;
            readings.Add(new Reading(opening, Vector3.Distance(at, root + shaft * along), 1 - along, angle));
        }
        return readings;
    }

    /// The opening the shaft has gone into, the nearest when several qualify, or null.
    public static Entry? Find(ShotAim.BoneLookup giver, ShotAim.BoneLookup receiver, IEnumerable<string> openings)
    {
        Entry? best = null;
        foreach (var reading in Readings(giver, receiver, openings))
            if (reading.IsInside && (best is null || reading.Distance < best.Value.Distance))
                best = new Entry(reading.Opening, reading.Depth, reading.Distance);
        return best;
    }

    /// How deep a shaft is in an opening a Slappy link says it's in: its length less the way from its base to the
    /// opening, which is how Slappy itself measures. No distance or angle is asked, since Slappy bends the shaft into
    /// the opening whatever the pose. Null while it's out of reach, or a body lacks the bones.
    public static Entry? Linked(ShotAim.BoneLookup giver, ShotAim.BoneLookup receiver, string opening)
    {
        if (LinkShaft(giver) is not var (tip, root) || LinkPointOf(receiver, opening) is not { } at) return null;
        var length = (tip - root).Length();
        var depth = Math.Clamp((length - Vector3.Distance(at, root)) / length, 0, 1);
        return depth < MinDepth ? null : new Entry(opening, depth, 0);
    }

    /// How far a shaft's base may be from an opening, in shaft lengths, for a Slappy link there to be doing anything:
    /// past this Slappy doesn't bend the shaft toward it at all.
    public const float LinkReachShafts = 2.2f;

    /// How close two characters stand, in yalms, for a link to count when there are no bones to tell by.
    public const float LinkReachYalms = 0.8f;

    /// Whether a Slappy link into that opening is in reach. Slappy keeps a link listed until it's stopped, however far
    /// apart the two have walked. Null when the bones can't tell: no shaft, or no bone for the opening.
    public static bool? LinkInReach(ShotAim.BoneLookup giver, ShotAim.BoneLookup receiver, string opening)
    {
        if (LinkShaft(giver) is not var (tip, root) || LinkPointOf(receiver, opening) is not { } at) return null;
        var length = (tip - root).Length();
        return Vector3.Distance(at, root) < LinkReachShafts * length;
    }

    /// Contact by the Slappy links between the two, the deepest when there are several, or null when none of them is in.
    /// IntoOwn is true for a link into the local character.
    public static Contact? BetweenLinked(ShotAim.BoneLookup own, ShotAim.BoneLookup theirs, IEnumerable<(bool IntoOwn, string Opening)> links)
    {
        Contact? best = null;
        foreach (var (intoOwn, opening) in links)
            if ((intoOwn ? Linked(theirs, own, opening) : Linked(own, theirs, opening)) is { } e && (best is null || e.Depth > best.Value.Depth))
                best = new Contact(!intoOwn, e.Opening, e.Depth);
        return best;
    }

    /// Contact by the Slappy links between the two: measured from the bones where they can tell, and otherwise taken
    /// on the link's word, with no depth. Slappy says who is linked into what whatever the bodies are made of, and only
    /// links in reach get this far. Null with no link.
    public static Contact? LinkedOrKnown(ShotAim.BoneLookup? own, ShotAim.BoneLookup? theirs, IReadOnlyList<(bool IntoOwn, string Opening)> links)
    {
        if (links.Count == 0) return null;
        if (own is not null && theirs is not null && BetweenLinked(own, theirs, links) is { } measured) return measured;
        return new Contact(!links[0].IntoOwn, links[0].Opening, 0, Measured: false);
    }

    /// What a giver can enter on this receiver, by the creampie rules plus the mouth. Empty for a giver without a penis.
    /// With an anatomy left at Not set, the bones have to look like a shown penis: many bodies carry hidden ones.
    public static IReadOnlyList<string> Openings(Anatomy receiver, Anatomy giver, ShotAim.BoneLookup giverBones)
    {
        var shown = ShotAim.PenisTipPoint(giverBones) is not null && ShotAim.PenisLooksShown(giverBones);
        var holes = CreampieAim.Holes(receiver, giver, shown);
        return holes.Count == 0 ? [] : [.. holes, Mouth];
    }

    /// Contact between the local character and their partner, whichever way round. Readable is false when no contact could
    /// be seen at all, because neither body has what it takes to enter or the other has nothing to enter by its bones.
    public static (Contact? Contact, bool Readable) Between(ShotAim.BoneLookup own, Anatomy ownAnatomy, ShotAim.BoneLookup theirs, Anatomy theirAnatomy)
    {
        var out1 = Openings(theirAnatomy, ownAnatomy, own);
        var out2 = Openings(ownAnatomy, theirAnatomy, theirs);
        var readable = CanRead(own, theirs, out1) || CanRead(theirs, own, out2);
        if (!readable) return (null, false);

        var entering = Find(own, theirs, out1);
        var entered = Find(theirs, own, out2);
        if (entering is { } e && (entered is null || e.Distance <= entered.Value.Distance)) return (new Contact(true, e.Opening, e.Depth), true);
        return (entered is { } r ? new Contact(false, r.Opening, r.Depth) : null, true);
    }

    /// The mouth has vanilla bones, so it alone doesn't show that a body is made for this: a hole bone does.
    private static bool CanRead(ShotAim.BoneLookup giver, ShotAim.BoneLookup receiver, IReadOnlyList<string> openings)
        => openings.Any(o => o != Mouth && PointOf(receiver, o) is not null)
           && ShotAim.PenisTipPoint(giver) is not null && ShotAim.PenisBasePoint(giver) is not null;

    private static Vector3? PointOf(ShotAim.BoneLookup bones, string opening)
        => opening == Mouth ? ShotAim.LipsPoint(bones) : ShotAim.HolePoints(bones, [opening]).TryGetValue(opening, out var at) ? at : null;

    private static readonly string[] SoftTip = ["iv_funyachin_phy_d"];
    private static readonly string[] SoftBase = ["iv_funyachin_phy_a"];

    /// The shaft a link goes by, as Slappy picks it: the erect bones, or the soft ones when those are missing or shrunk
    /// away. Null when neither is long enough to be a shaft.
    private static (Vector3 Tip, Vector3 Root)? LinkShaft(ShotAim.BoneLookup giver)
    {
        if (ShotAim.PenisTipPoint(giver) is { } tip && ShotAim.PenisBasePoint(giver) is { } root && (tip - root).Length() >= ShotAim.MinShaft)
            return (tip, root);
        if (giver(SoftTip) is { } softTip && giver(SoftBase) is { } softRoot && (softTip - softRoot).Length() >= ShotAim.MinShaft)
            return (softTip, softRoot);
        return null;
    }

    /// An opening for a link: its own bone, or on a body without one the spot placed from its hips (<see cref="LinkSpot"/>).
    private static Vector3? LinkPointOf(ShotAim.BoneLookup bones, string opening)
        => PointOf(bones, opening) ?? (LinkSpot.NameOf(opening) is { } spot ? bones([spot]) : null);

    /// Every bone any of this reads, for a reader that fetches only these.
    public static readonly IReadOnlyList<string> Bones =
        ["iv_funyachin_phy_d", "iv_funyachin_phy_a", "iv_ochinko_f", "iv_ochinko_a", "iv_omanko", "iv_koumon", "j_kosi", "j_kao", "j_f_ulip_01_l", "j_f_ulip_01_r", "j_f_dlip_01_l", "j_f_dlip_01_r"];
}
