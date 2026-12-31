using System.Numerics;

namespace Corruption.Core;

/// How a full-term belly is shaped. With a belly bone: how far out it goes (metres), how much of that it also drops, and
/// how much wider, taller and deeper it gets per metre out. Without one, the lower spine is widened instead: forward and
/// to the sides, as shares of its size. The belly-bone numbers start from Slappy & Grabby's belly bulge, which is a
/// small bump, at twice its reach: a full-term belly is a good deal more.
public readonly record struct BellyShape(float Out, float Drop, Vector3 Grow, float SpineForward, float SpineAcross)
{
    public static readonly BellyShape Default = new(0.26f, 0.07f, new Vector3(6.6f, 4.8f, 7f), 1.8f, 0.6f);
}

/// A pregnant belly that grows a little every day, by moving the body's belly bone as it is drawn. The idea and the bone
/// handling follow Slappy & Grabby's belly bulge (GPL-3.0). Everything here is plain numbers; the bones are written in
/// the plugin.
public static class BellyGrowth
{
    /// The bones a body may have for its belly, best first: Eve's, Rue's and the YAS one. All that are there are moved.
    public static readonly IReadOnlyList<string> BellyBones = ["nf_bulge_a", "iv_fukubu_phys", "ya_fukubu_phys"];

    public const string Hips = "j_kosi";
    public const string LowerSpine = "j_sebo_a";
    public const string UpperSpine = "j_sebo_b";

    /// Twins make the belly this much bigger at the same day.
    public const double TwinFactor = 1.25;

    /// How much shows the day a pregnancy would confirm by itself: just starting to show.
    public const double ShowingAmount = 0.25;

    /// How big the belly is that many days in, from 0 to 1 at full term: a slight rise up to the day it shows, then
    /// steadily to the due day.
    public static double AmountOf(double days)
    {
        if (days <= 0) return 0;
        if (days < PregnancyBook.RevealDay) return ShowingAmount * days / PregnancyBook.RevealDay;
        var through = Math.Clamp((days - PregnancyBook.RevealDay) / (PregnancyBook.DaysLong - PregnancyBook.RevealDay), 0, 1);
        return ShowingAmount + (1 - ShowingAmount) * through;
    }

    /// The belly to draw now, from 0 to 1: only during a confirmed pregnancy, with growth on, and not while paused when
    /// visuals come off then.
    public static double Wanted(CharacterSave save, DateTime now, bool growthOn, bool removeWhilePaused)
    {
        if (!growthOn || save.Setup is null || (save.Paused && removeWhilePaused)) return 0;
        if (!PregnancyBook.IsConfirmed(save.Pregnancy)) return 0;
        return AmountOf(PregnancyBook.DaysPregnant(save.Pregnancy, now)) * (PregnancyBook.ExpectsTwins(save.Pregnancy) ? TwinFactor : 1);
    }

    /// How far a belly bone moves, in the model's space: out the way the hips face and a little down.
    /// <param name="hipsFromRest">How the hips are turned now from how they stand at rest.</param>
    public static Vector3 Move(float amount, BellyShape shape, Quaternion hipsFromRest)
        => Vector3.Transform(new Vector3(0, -shape.Drop, 1) * (amount * shape.Out), hipsFromRest);

    /// How much a belly bone grows along each of its own axes. Its axes point differently on each body, so the growth
    /// asked for in the model's space is shared out by how the bone stands at rest.
    public static Vector3 GrowOf(float amount, BellyShape shape, Quaternion restTurn)
    {
        var by = amount * shape.Out;
        float Along(Vector3 axis)
        {
            var way = Vector3.Transform(axis, restTurn);
            return 1 + by * Vector3.Dot(way * way, shape.Grow);
        }
        return new Vector3(Along(Vector3.UnitX), Along(Vector3.UnitY), Along(Vector3.UnitZ));
    }

    /// For a body with no belly bone: how much the lower spine grows along each of its own axes, forward most, to the
    /// sides less, and not at all up the spine. Null when the bone's rest pose can't tell forward from up.
    /// <param name="restTurn">How the lower spine stands at rest, in the model's space.</param>
    /// <param name="restUp">From the lower spine to the one above it at rest, in the model's space.</param>
    public static Vector3? SpineGrow(float amount, BellyShape shape, Quaternion restTurn, Vector3 restUp)
    {
        var back = Quaternion.Inverse(restTurn);
        var forward = Vector3.Abs(Vector3.Transform(Vector3.UnitZ, back));
        var up = Vector3.Abs(Vector3.Transform(restUp.LengthSquared() > 1e-8f ? Vector3.Normalize(restUp) : Vector3.UnitY, back));
        var f = Largest(forward);
        var u = Largest(up);
        if (f == u) return null;
        Span<float> grow = [1 + amount * shape.SpineAcross, 1 + amount * shape.SpineAcross, 1 + amount * shape.SpineAcross];
        grow[f] = 1 + amount * shape.SpineForward;
        grow[u] = 1;
        return new Vector3(grow[0], grow[1], grow[2]);
    }

    private static int Largest(Vector3 v) => v.X >= v.Y && v.X >= v.Z ? 0 : v.Y >= v.Z ? 1 : 2;
}
