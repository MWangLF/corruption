using System.Numerics;
using Corruption.Core;
using Xunit;

namespace Corruption.Tests;

public class BellyGrowthTests
{
    private static readonly DateTime T0 = EngineRig.T0;
    private static readonly BellyShape Shape = BellyShape.Default;

    private static CharacterSave Pregnant(bool confirmed = true)
    {
        var save = new CharacterSave { Setup = new ProfileSetup(), Level = 30 };
        PregnancyBook.Enable(save.Pregnancy, true, false, 4, T0);
        if (confirmed) KnownPregnancy.Conceive(save.Pregnancy, T0, "Bob B@W");
        else PregnancyBook.Conceive(save.Pregnancy, T0, "Bob B@W");
        return save;
    }

    [Fact]
    public void GrowsALittleEveryDay()
    {
        var sizes = Enumerable.Range(0, 15).Select(d => BellyGrowth.AmountOf(d)).ToList();
        Assert.Equal(0, sizes[0]);
        Assert.Equal(1, sizes[14], 6);
        for (var d = 1; d < sizes.Count; d++) Assert.True(sizes[d] > sizes[d - 1], $"day {d}");
    }

    [Fact]
    public void JustShowsOnTheDayItConfirmsByItself()
        => Assert.Equal(BellyGrowth.ShowingAmount, BellyGrowth.AmountOf(PregnancyBook.RevealDay), 6);

    [Fact]
    public void NeverPastFullTerm() => Assert.Equal(1, BellyGrowth.AmountOf(30), 6);

    [Fact]
    public void AConfirmedPregnancyShows()
    {
        var save = Pregnant();
        Assert.Equal(BellyGrowth.AmountOf(7), BellyGrowth.Wanted(save, T0.AddDays(7), true, false), 6);
    }

    [Fact]
    public void ConfirmedEarlyByATestShowsALittleAtOnce()
    {
        var early = BellyGrowth.Wanted(Pregnant(), T0.AddDays(2), true, false);
        Assert.InRange(early, 0.01, BellyGrowth.ShowingAmount);
    }

    [Fact]
    public void ASecretPregnancyShowsNothing() => Assert.Equal(0, BellyGrowth.Wanted(Pregnant(confirmed: false), T0.AddDays(3), true, false));

    [Fact]
    public void NothingAfterBirthOrWithPregnancyOff()
    {
        var born = Pregnant();
        PregnancyBook.Update(born.Pregnancy, T0.AddDays(15));
        Assert.Equal(0, BellyGrowth.Wanted(born, T0.AddDays(15), true, false));

        var off = Pregnant();
        PregnancyBook.Disable(off.Pregnancy);
        Assert.Equal(0, BellyGrowth.Wanted(off, T0.AddDays(7), true, false));
    }

    [Fact]
    public void NothingWithTheSettingOffOrWhilePausedWhenChosen()
    {
        var save = Pregnant();
        Assert.Equal(0, BellyGrowth.Wanted(save, T0.AddDays(7), false, false));
        save.Paused = true;
        Assert.True(BellyGrowth.Wanted(save, T0.AddDays(7), true, false) > 0);
        Assert.Equal(0, BellyGrowth.Wanted(save, T0.AddDays(7), true, true));
    }

    [Fact]
    public void AShortenedPregnancyIsFurtherAlong()
    {
        var save = Pregnant();
        var before = BellyGrowth.Wanted(save, T0.AddDays(8), true, false);
        save.Pregnancy.DueUtc = save.Pregnancy.DueUtc!.Value.AddDays(-3);
        Assert.True(BellyGrowth.Wanted(save, T0.AddDays(8), true, false) > before);
    }

    [Fact]
    public void TheBellyMovesOutTheWayTheHipsFaceAndALittleDown()
    {
        var standing = BellyGrowth.Move(1, Shape, Quaternion.Identity);
        Assert.Equal(Shape.Out, standing.Z, 5);
        Assert.True(standing.Y < 0);
        Assert.Equal(0, standing.X, 5);

        // Turned a quarter to the left, forward is +X.
        var turned = BellyGrowth.Move(1, Shape, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2));
        Assert.Equal(Shape.Out, turned.X, 5);
        Assert.Equal(0, turned.Z, 5);
    }

    [Fact]
    public void NothingMovesOrGrowsAtZero()
    {
        Assert.Equal(Vector3.Zero, BellyGrowth.Move(0, Shape, Quaternion.Identity));
        Assert.Equal(Vector3.One, BellyGrowth.GrowOf(0, Shape, Quaternion.Identity));
    }

    [Fact]
    public void GrowthFollowsHowTheBoneStandsAtRest()
    {
        var straight = BellyGrowth.GrowOf(1, Shape, Quaternion.Identity);
        Assert.Equal(1 + Shape.Out * Shape.Grow.X, straight.X, 4);
        Assert.Equal(1 + Shape.Out * Shape.Grow.Z, straight.Z, 4);

        // A bone whose own X points forward at rest gets the forward growth on X.
        var turned = BellyGrowth.GrowOf(1, Shape, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2));
        Assert.Equal(straight.Z, turned.X, 4);
        Assert.Equal(straight.X, turned.Z, 4);
        Assert.Equal(straight.Y, turned.Y, 4);
    }

    [Fact]
    public void BiggerLaterOnEveryAxis()
    {
        var half = BellyGrowth.GrowOf(0.5f, Shape, Quaternion.Identity);
        var full = BellyGrowth.GrowOf(1, Shape, Quaternion.Identity);
        Assert.True(full.X > half.X && full.Y > half.Y && full.Z > half.Z && half.X > 1);
    }

    [Fact]
    public void WithoutABellyBoneTheSpineGrowsForwardMostAndNotUp()
    {
        var grow = BellyGrowth.SpineGrow(1, Shape, Quaternion.Identity, Vector3.UnitY)!.Value;
        Assert.Equal(1 + Shape.SpineForward, grow.Z, 5);
        Assert.Equal(1, grow.Y, 5);
        Assert.Equal(1 + Shape.SpineAcross, grow.X, 5);
    }

    [Fact]
    public void TheSpinesOwnAxesAreFoundFromItsRestPose()
    {
        // A spine bone whose own X runs up the spine, as the game's do: forward is then another axis, and X stays 1.
        var rest = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
        var grow = BellyGrowth.SpineGrow(1, Shape, rest, Vector3.UnitY)!.Value;
        Assert.Equal(1, grow.X, 5);
        Assert.Equal(1 + Shape.SpineForward, grow.Z, 5);
    }

    [Fact]
    public void ASpineThatCantTellForwardFromUpIsLeftAlone()
        => Assert.Null(BellyGrowth.SpineGrow(1, Shape, Quaternion.Identity, Vector3.UnitZ));
}

public class BellyTagTests
{
    [Theory]
    [InlineData(0.5f, "G1|50")]
    [InlineData(1f, "G1|100")]
    [InlineData(2.25f, "G1|225")]
    [InlineData(9f, "G1|300")]
    public void ABellyIsToldAsAPercentage(float amount, string text) => Assert.Equal(text, BellyTag.Of(amount)?.Format());

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void NoBellyIsNoTag(float amount) => Assert.Null(BellyTag.Of(amount));

    [Fact]
    public void ATagReadsBackAsTheSameSize()
        => Assert.Equal(1.5f, BellyTag.Parse(BellyTag.Of(1.5f)!.Value.Format())!.Value.Amount, 3);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("G1|0")]
    [InlineData("G1|301")]
    [InlineData("G1|-5")]
    [InlineData("G1|big")]
    [InlineData("G2|50")]
    [InlineData("G1|50|extra")]
    public void AnythingElseIsNoBelly(string? text) => Assert.Null(BellyTag.Parse(text));
}
