using System.Text.Json;
using Corruption.Core;

namespace Corruption.Tests;

public class ChildTraitTests
{
    [Fact]
    public void EveryPersonalityAndTraitHasWords()
    {
        foreach (var def in PersonaCatalog.Personalities.Concat(PersonaCatalog.Traits))
            Assert.True(ChildTraits.Of(def.Id).Count >= 3, def.Id);
        Assert.Empty(ChildTraits.Of("from_a_later_version"));
        Assert.Empty(ChildTraits.Of(null));
    }

    [Fact]
    public void AParentNobodyCanReadGivesTheGeneralWords()
    {
        Assert.Same(ChildTraits.General, ChildTraits.Pool(null, null));
        Assert.Same(ChildTraits.General, ChildTraits.Pool("from_a_later_version", []));
        var pool = ChildTraits.Pool(PersonaIds.Shy, [PersonaIds.Messy]);
        Assert.Contains("Bashful", pool);
        Assert.Contains("Grubby", pool);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(0, 1)]
    public void EachChildTakesAfterBothSides(double twinChance, int count)
    {
        var mother = ChildTraits.Pool(PersonaIds.Shy, null);
        var father = ChildTraits.Pool(PersonaIds.Dominant, null);
        for (var seed = 0; seed < 50; seed++)
        {
            var children = ChildTraits.Roll(new Random(seed), twinChance, mother, father);
            Assert.Equal(count, children.Count);
            Assert.All(children, child =>
            {
                Assert.Equal(2, child.Traits.Count);
                Assert.Contains(child.Traits[0], mother);
                Assert.Contains(child.Traits[1], father);
                Assert.Equal("", child.Name);
            });
        }
    }

    [Fact]
    public void TwoParentsAlikeStillGiveTwoWords()
    {
        var pool = ChildTraits.Pool(PersonaIds.Shy, null);
        for (var seed = 0; seed < 50; seed++)
            Assert.All(ChildTraits.Roll(new Random(seed), 0, pool, pool), c => Assert.Equal(2, c.Traits.Distinct().Count()));
    }
}

public class TwinTests
{
    private static readonly DateTime T0 = EngineRig.T0;

    private static CharacterSave Pregnant(int children)
    {
        var save = new CharacterSave { Setup = new ProfileSetup(), Level = 30 };
        PregnancyBook.Enable(save.Pregnancy, true, false, 5, T0);
        PregnancyBook.Conceive(save.Pregnancy, T0, "Bob B@W");
        save.Pregnancy.Expecting = Enumerable.Range(0, children).Select(_ => new ChildRecord { Traits = ["Quiet", "Bossy"] }).ToList();
        return save;
    }

    [Fact]
    public void AnOlderSaveReadsEachBirthAsOneChild()
    {
        var p = JsonSerializer.Deserialize<PregnancyState>(
            """{"Enabled":true,"Births":2,"BirthLog":[{"BornUtc":"2026-01-01T00:00:00Z","ConceivedUtc":"2025-12-18T00:00:00Z","FatherKey":"Bob B@W"},{"BornUtc":"2026-02-01T00:00:00Z","ConceivedUtc":"2026-01-18T00:00:00Z","FatherKey":""}]}""")!;
        Assert.Equal(2, p.BirthLog.Count);
        Assert.All(p.BirthLog, b => { Assert.Equal(1, b.ChildCount); Assert.Empty(b.Children); });
        Assert.Equal(2, p.ChildrenBorn);
        Assert.True(p.LactationEnabled);
        Assert.True(p.ShowMilk);
        Assert.Null(p.Expecting);
    }

    [Fact]
    public void APregnancyFromBeforeChildrenIsOneChild()
    {
        var save = Pregnant(1);
        save.Pregnancy.Expecting = null;
        Assert.Equal(1, PregnancyBook.ChildrenExpected(save.Pregnancy));
        Assert.False(PregnancyBook.ExpectsTwins(save.Pregnancy));
        Assert.Equal(PregnancyEvent.Birth, PregnancyBook.Update(save.Pregnancy, T0.AddDays(14)));
        var birth = Assert.Single(save.Pregnancy.BirthLog);
        Assert.Single(birth.Children);
        Assert.Empty(birth.Children[0].Traits);
    }

    [Fact]
    public void TwinsAreOneBirthWithTwoChildren()
    {
        var save = Pregnant(2);
        var p = save.Pregnancy;
        Assert.True(PregnancyBook.ExpectsTwins(p));
        Assert.Equal(T0.AddDays(PregnancyBook.DaysLong), p.DueUtc);
        Assert.Equal(PregnancyEvent.Birth, PregnancyBook.Update(p, T0.AddDays(14)));
        Assert.Equal(1, p.Births);
        Assert.Equal(2, p.ChildrenBorn);
        var birth = Assert.Single(p.BirthLog);
        Assert.Equal(2, birth.ChildCount);
        Assert.All(birth.Children, c => Assert.Equal(["Quiet", "Bossy"], c.Traits));
        Assert.Null(p.Expecting);
        Assert.Equal(T0.AddDays(14 + PregnancyBook.RecoveryDays), p.RecoveryUntilUtc);
    }

    [Fact]
    public void EndingThePregnancyDiscardsTheChildren()
    {
        var off = Pregnant(2);
        PregnancyBook.Disable(off.Pregnancy);
        Assert.Null(off.Pregnancy.Expecting);
        Assert.Empty(off.Pregnancy.BirthLog);

        var pill = Pregnant(2);
        Assert.Null(PregnancyBook.MorningAfter(pill.Pregnancy, T0.AddHours(2)));
        Assert.Null(pill.Pregnancy.Expecting);
    }

    [Fact]
    public void ATwinBellyIsAQuarterBigger()
    {
        var single = Pregnant(1);
        var twins = Pregnant(2);
        foreach (var save in new[] { single, twins }) PregnancyBook.Confirm(save.Pregnancy, T0.AddDays(1));
        var day = T0.AddDays(9);
        var one = BellyGrowth.Wanted(single, day, true, false);
        Assert.True(one > 0);
        Assert.Equal(one * 1.25, BellyGrowth.Wanted(twins, day, true, false), 9);
        Assert.Equal(0, BellyGrowth.Wanted(twins, day, false, false));
    }

    private static EngineRig Carrier(double roll)
    {
        var r = new EngineRig(new FixedRandom(roll), new Balance().WithoutMoon());
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        r.Save.Setup!.Personality = PersonaIds.Shy;
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 5, r.Now);
        r.Save.PluginConsent.Allowed = true;
        r.BobBody = new BodyTag(BodyFlags.CanBreed, PregnancyStage.None, null);
        r.BobPersona = new PersonaTag(PersonaIds.Dominant, []);
        r.Playing = false;
        r.Run(2);
        return r;
    }

    [Theory]
    [InlineData(0.05, 2)]
    [InlineData(0.1, 1)]
    public void ConceptionRollsTwinsOneTimeInTen(double roll, int children)
    {
        var r = Carrier(roll);
        var notes = r.Host.Notes.Count;
        Assert.Equal(ApiOutcomes.Bred, r.Engine.BreedFromPlugin(r.Now, r.Bob, "Milkers", 5));
        var expecting = r.Save.Pregnancy.Expecting!;
        Assert.Equal(children, expecting.Count);
        Assert.All(expecting, c =>
        {
            Assert.Contains(c.Traits[0], ChildTraits.Of(PersonaIds.Shy));
            Assert.Contains(c.Traits[1], ChildTraits.Of(PersonaIds.Dominant));
        });
        // The carrier is told nothing, and nothing goes out about it.
        Assert.Equal(notes, r.Host.Notes.Count);
        r.Run(2);
        Assert.DoesNotContain(r.Host.KinTags, t => t is not null);
    }

    [Fact]
    public void AFatherNobodyCanReadGivesGeneralWords()
    {
        var r = Carrier(0.1);
        r.BobPersona = null;
        r.Run(1);
        Assert.Equal(ApiOutcomes.Bred, r.Engine.BreedFromPlugin(r.Now, r.Bob, "Milkers", 5));
        Assert.Contains(r.Save.Pregnancy.Expecting![0].Traits[1], ChildTraits.General);
    }

    [Fact]
    public void TheDebugSwitchForcesTwinsOnce()
    {
        var r = Carrier(0.9);
        r.Save.Pregnancy.ChanceFactor = 5;
        r.Engine.ForceTwins = true;
        // A roll this high only conceives at a certain chance, which day 5 with the factor is.
        Assert.Equal(ApiOutcomes.Bred, r.Engine.BreedFromPlugin(r.Now, r.Bob, "Milkers", 5));
        Assert.Equal(2, r.Save.Pregnancy.Expecting!.Count);
        Assert.False(r.Engine.ForceTwins);
    }

    [Fact]
    public void TwinsAreSaidOnceConfirmedAndAtTheBirth()
    {
        var r = Carrier(0.05);
        r.Engine.BreedFromPlugin(r.Now, r.Bob, "Milkers", 5);
        r.Save.Inventory[ItemIds.PregnancyTest] = 1;
        Assert.Null(r.Engine.UseItem(ItemIds.PregnancyTest, r.Now));
        Assert.Contains("Positive. You're pregnant with Bob B's twins.", r.Host.Notes);
        r.Run(2);
        Assert.Equal("K1|0|0|0|2|0", r.Host.KinTags[^1]);

        var sins = r.Save.Wallet.Sins;
        // Labour has its own tests: here the birth comes at once.
        r.Balance.LabourSeconds = 0;
        r.Now = r.Now.AddDays(14);
        r.Run(1);
        Assert.Contains(r.Host.Notes, n => n.StartsWith("You gave birth to Bob B's twins. +150 Sins.") && n.EndsWith("You're lactating."));
        Assert.Equal(1, r.Save.Pregnancy.Births);
        Assert.Equal(2, r.Save.Pregnancy.ChildrenBorn);
        Assert.Equal(150, r.Save.Wallet.Sins - sins - CheckInOn(r));
        Assert.Equal("K1|2|0|0|0|2", r.Host.KinTags[^1]);
    }

    /// The daily check-in the new day paid, which isn't the birth's.
    private static long CheckInOn(EngineRig r)
        => r.Host.Notes.Where(n => n.StartsWith("Daily check-in: +")).Select(n => long.Parse(n.Split('+')[1].Split(' ')[0])).LastOrDefault();

    [Fact]
    public void ASecretPregnancyRevealsItselfAsTwins()
    {
        var r = Carrier(0.05);
        r.Engine.BreedFromPlugin(r.Now, r.Bob, "Milkers", 5);
        r.Now = r.Now.AddDays(5);
        r.Run(1);
        Assert.Contains("Your belly is starting to show. You're pregnant with Bob B's twins.", r.Host.Notes);
    }
}

public class LactationTests
{
    private static readonly DateTime T0 = EngineRig.T0;

    private static PregnancyState Lactating(DateTime? at = null)
    {
        var p = new PregnancyState { Enabled = true, CanCarry = true };
        Lactation.Start(p, at ?? T0);
        return p;
    }

    [Fact]
    public void ABirthStartsSevenDaysWithNothingToGive()
    {
        var p = Lactating();
        Assert.True(Lactation.IsLactating(p, T0));
        Assert.Equal(0, Lactation.Level(p, T0));
        Assert.True(Lactation.IsLactating(p, T0.AddDays(7).AddSeconds(-1)));
        Assert.False(Lactation.IsLactating(p, T0.AddDays(7)));
        Assert.Equal(0, Lactation.Level(p, T0.AddDays(8)));
    }

    [Fact]
    public void NotWithTheSettingOff()
    {
        var p = new PregnancyState { Enabled = true, CanCarry = true, LactationEnabled = false };
        Lactation.Start(p, T0);
        Assert.False(Lactation.IsLactating(p, T0.AddHours(1)));
        Assert.Equal(1, Lactation.ArousalFactor(p, T0.AddHours(1)));
    }

    [Fact]
    public void TheBirthItselfStartsIt()
    {
        var save = new CharacterSave { Setup = new ProfileSetup() };
        PregnancyBook.Enable(save.Pregnancy, true, false, 5, T0);
        PregnancyBook.Conceive(save.Pregnancy, T0, "Bob B@W");
        var r = new EngineRig();
        r.Save.Pregnancy = save.Pregnancy;
        r.Playing = false;
        r.Now = T0.AddDays(14);
        r.Run(1);
        Assert.True(r.Engine.IsLactating(r.Now));
        Assert.Equal(r.Now.AddSeconds(-1).AddDays(7), r.Save.Pregnancy.LactatingUntilUtc);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 25)]
    [InlineData(4, 50)]
    [InlineData(8, 100)]
    [InlineData(12, 100)]
    public void MilkFillsOverEightHours(double hours, double level)
        => Assert.Equal(level, Lactation.Level(Lactating(), T0.AddHours(hours)), 9);

    [Fact]
    public void AMilkingEmptiesIt()
    {
        var p = Lactating();
        Assert.Equal(80, Lactation.Milk(p, T0.AddHours(6.4)), 6);
        Assert.Equal(0, Lactation.Level(p, T0.AddHours(6.4)));
        Assert.Equal(1, p.Milkings);
        Assert.Equal(50, Lactation.Level(p, T0.AddHours(10.4)), 6);
    }

    [Fact]
    public void TooLittleIsNoMilking()
    {
        var p = Lactating();
        Assert.Equal(0, Lactation.Milk(p, T0.AddHours(1)));
        Assert.Equal(0, p.Milkings);
        Assert.Equal(12.5, Lactation.Level(p, T0.AddHours(1)), 9);
        Assert.Equal(25, Lactation.Milk(p, T0.AddHours(2)), 9);
    }

    [Theory]
    [InlineData(100, 5)]
    [InlineData(80, 4)]
    [InlineData(50, 3)]
    [InlineData(40, 2)]
    [InlineData(25, 1)]
    public void AFullMilkingPaysFiveAndLessPaysItsShare(double amount, int sins) => Assert.Equal(sins, Lactation.SinsFor(amount));

    [Fact]
    public void NeverMilkedItEndsAfterSevenDays()
        => Assert.Equal(T0.AddDays(7), Lactating().LactatingUntilUtc);

    [Fact]
    public void EachMilkedDayAddsOneUpToFourteen()
    {
        var p = Lactating();
        Assert.True(Lactation.Milk(p, T0.AddHours(8)) > 0);
        Assert.Equal(T0.AddDays(8), p.LactatingUntilUtc);
        // A second milking the same day adds nothing more.
        Assert.True(Lactation.Milk(p, T0.AddHours(16)) > 0);
        Assert.Equal(T0.AddDays(8), p.LactatingUntilUtc);
        for (var day = 1; day < 14; day++)
            if (Lactation.IsLactating(p, T0.AddDays(day).AddHours(8))) Lactation.Milk(p, T0.AddDays(day).AddHours(8));
        Assert.Equal(T0.AddDays(14), p.LactatingUntilUtc);
        Assert.False(Lactation.IsLactating(p, T0.AddDays(14)));
    }

    [Fact]
    public void ANewBirthStartsTheCountAgain()
    {
        var p = Lactating();
        Lactation.Milk(p, T0.AddHours(8));
        p.Aching = true;
        Lactation.Start(p, T0.AddDays(5));
        Assert.Equal(T0.AddDays(12), p.LactatingUntilUtc);
        Assert.Equal(0, Lactation.Level(p, T0.AddDays(5)));
        Assert.False(p.Aching);
    }

    [Fact]
    public void ArousalBuildsFasterAndSlowerWhileAching()
    {
        var p = Lactating();
        Assert.Equal(1.1, Lactation.ArousalFactor(p, T0.AddHours(1)));
        p.Aching = true;
        Assert.Equal(0.9, Lactation.ArousalFactor(p, T0.AddHours(1)));
        Assert.True(Lactation.IsAching(p, T0.AddHours(1)));
        Assert.Equal(1, Lactation.ArousalFactor(p, T0.AddDays(8)));
        Assert.False(Lactation.IsAching(p, T0.AddDays(8)));
    }

    [Fact]
    public void ADayThatEndsFullAndUnmilkedLeavesThemAching()
    {
        var p = Lactating();
        Assert.False(Lactation.Rollover(p, T0.AddHours(20)));
        Assert.True(Lactation.Rollover(p, T0.AddDays(1).AddMinutes(1)));
        Assert.True(p.Aching);
        Assert.False(Lactation.Rollover(p, T0.AddDays(1).AddMinutes(2)));
        Assert.True(Lactation.Milk(p, T0.AddDays(1).AddHours(1)) > 0);
        Assert.False(p.Aching);
        Assert.Equal(1.1, Lactation.ArousalFactor(p, T0.AddDays(1).AddHours(1)));
    }

    [Fact]
    public void MilkedThatDayOrNotFullIsNoAche()
    {
        var milked = Lactating();
        Lactation.Milk(milked, T0.AddHours(9));
        Assert.False(Lactation.Rollover(milked, T0.AddDays(1).AddMinutes(1)));

        var late = Lactating(T0.AddHours(20));
        Assert.False(Lactation.Rollover(late, T0.AddDays(1).AddMinutes(1)));
        Assert.False(late.Aching);
    }

    [Fact]
    public void HeldTimeDoesNotFill()
    {
        var p = Lactating();
        var now = T0.AddHours(4);
        for (var i = 0; i < 3600; i++)
        {
            now = now.AddSeconds(1);
            Lactation.Hold(p, now, 1);
        }
        Assert.Equal(50, Lactation.Level(p, now), 6);
    }

    [Fact]
    public void TurningPregnancyOffEndsIt()
    {
        var p = Lactating();
        p.Aching = true;
        PregnancyBook.Disable(p);
        p.Enabled = true;
        Assert.False(Lactation.IsLactating(p, T0.AddHours(1)));
        Assert.False(p.Aching);
        Assert.Equal(default, p.MilkEmptiedUtc);
    }

    [Fact]
    public void TheStatusFollowsIt()
    {
        var p = Lactating();
        MoodlesInput Input(DateTime at) => MoodlesPlan.WithPregnancy(new MoodlesInput(true, 0, 0, false, 0, false, false, false), p, at);
        Assert.Equal(MoodlesPlan.MilkLactating, MoodlesPlan.Plan(Input(T0.AddHours(3)))[MoodleKind.Lactating]);
        Assert.Equal(MoodlesPlan.MilkFull, MoodlesPlan.Plan(Input(T0.AddHours(9)))[MoodleKind.Lactating]);
        Assert.False(MoodlesPlan.Plan(Input(T0.AddDays(8))).ContainsKey(MoodleKind.Lactating));
        Assert.False(MoodlesPlan.Plan(Input(T0.AddHours(3)) with { Visible = false }).ContainsKey(MoodleKind.Lactating));
    }
}

public class MilkingTests
{
    /// In a scene with Bob, lactating, with this much milk.
    private static EngineRig Rig(double milk, bool slappy = false)
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        r.Save.SeenPartners.Add(r.Bob.Key);
        r.Save.SeenActs.Add(r.Act.Key);
        r.Save.Level = 40;
        r.Save.Setup!.AutoClimax = false;
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 3, r.Now);
        Lactation.Start(r.Save.Pregnancy, r.Now);
        Fill(r, milk);
        if (slappy)
        {
            r.SlappyHeart = 0;
            r.Effect = ClimaxEffect.Slappy;
        }
        r.Run(11);
        Fill(r, milk);
        return r;
    }

    private static void Fill(EngineRig r, double milk)
        => r.Save.Pregnancy.MilkEmptiedUtc = r.Now.AddHours(-Lactation.HoursToFull * milk / 100);

    private static long Paid(EngineRig r, Action act)
    {
        var before = r.Save.Wallet.Sins;
        act();
        return r.Save.Wallet.Sins - before;
    }

    [Fact]
    public void AClimaxWithMilkIsAMilking()
    {
        var r = Rig(80);
        r.Save.Arousal = 100;
        Assert.Equal(4, Paid(r, () => Assert.Null(r.Engine.TryManualClimax(r.Now))));
        Assert.Equal(0, r.Engine.MilkLevel(r.Now));
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
        Assert.Equal(r.Bob.Key, r.Save.Pregnancy.LastMilkedBy);
        Assert.Contains("Bob B milked you. +4 Sins.", r.Host.Notes);
    }

    [Fact]
    public void AClimaxWithTooLittleIsNot()
    {
        var r = Rig(10);
        r.Save.Arousal = 100;
        Assert.Equal(0, Paid(r, () => Assert.Null(r.Engine.TryManualClimax(r.Now))));
        Assert.Equal(0, r.Save.Pregnancy.Milkings);
        Assert.True(r.Engine.MilkLevel(r.Now) > 9);
    }

    [Fact]
    public void ByHandInAScene()
    {
        var r = Rig(40);
        var xp = r.Save.Xp;
        double? taken = null;
        r.Engine.Milked += amount => taken = amount;
        Assert.Equal(2, Paid(r, () => Assert.Null(r.Engine.MilkByHand(r.Now))));
        Assert.Equal(40, taken!.Value, 6);
        Assert.Equal(0, r.Engine.MilkLevel(r.Now));
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
        // Sins only.
        Assert.Equal(xp, r.Save.Xp);
    }

    [Fact]
    public void AFullMilkingPaysFive()
    {
        var r = Rig(100);
        Assert.Equal(5, Paid(r, () => Assert.Null(r.Engine.MilkByHand(r.Now))));
    }

    [Fact]
    public void RefusedWithItsReason()
    {
        var little = Rig(10);
        Assert.Equal("There isn't enough milk yet (it's at 10%).", little.Engine.MilkByHand(little.Now));
        Assert.Equal(0, little.Save.Pregnancy.Milkings);

        var noScene = Rig(80);
        noScene.Playing = false;
        noScene.Run(2);
        Fill(noScene, 80);
        // No scene is needed: it's nobody's milking then.
        Assert.Equal(4, Paid(noScene, () => Assert.Null(noScene.Engine.MilkByHand(noScene.Now))));
        Assert.Equal(1, noScene.Save.Pregnancy.Milkings);
        Assert.Null(noScene.Save.Pregnancy.LastMilkedBy);
        Assert.Contains("You were milked. +4 Sins.", noScene.Host.Notes);

        var paused = Rig(80);
        paused.Engine.Pause();
        Assert.Equal("You're paused.", paused.Engine.MilkByHand(paused.Now));
        Assert.Equal(0, paused.Save.Pregnancy.Milkings);

        var not = Rig(80);
        not.Engine.SetLactation(false);
        Assert.Equal("You're not lactating.", not.Engine.MilkByHand(not.Now));
    }

    [Fact]
    public void AloneNobodyIsNamed()
    {
        var r = Rig(60);
        r.BobVisible = false;
        r.Act.Solo = true;
        r.Run(11);
        Fill(r, 60);
        Assert.True(r.Engine.IsSolo);
        Assert.Null(r.Engine.MilkByHand(r.Now));
        Assert.Null(r.Save.Pregnancy.LastMilkedBy);
        Assert.Contains("You were milked. +3 Sins.", r.Host.Notes);
    }

    [Theory]
    [InlineData(false, 1.1)]
    [InlineData(true, 0.9)]
    public void ArousalWhileLactating(bool aching, double factor)
    {
        var plain = new EngineRig(balance: new Balance().WithoutMoon());
        plain.Run(11);
        var r = Rig(30);
        r.Save.Arousal = 0;
        r.Save.Pregnancy.Aching = aching;
        r.Run(10);
        // The cycle's own day-3 factor is 1, so what's left is lactation's.
        var perTick = plain.Save.Arousal * (1 + r.Balance.ArousalPerCorruptionTier * (int)Progression.TierOf(r.Save.Level));
        Assert.Equal(perTick * factor, r.Save.Arousal, 6);
    }

    [Fact]
    public void SlappyDrawsItOnce()
    {
        var r = Rig(80, slappy: true);
        Assert.True(r.Engine.SlappyInUse);
        Assert.Null(r.Engine.MilkByHand(r.Now));
        Assert.Equal(1, r.Host.MilkShown);
    }

    [Fact]
    public void WithCummyChosenNothingIsDrawnAndItStillPays()
    {
        var r = Rig(80);
        Assert.False(r.Engine.SlappyInUse);
        Assert.Equal(4, Paid(r, () => Assert.Null(r.Engine.MilkByHand(r.Now))));
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
        Assert.Equal(0, r.Host.MilkShown);
    }

    [Fact]
    public void WithSlappyMissingNothingIsDrawnOrSaid()
    {
        var r = Rig(80);
        r.Effect = ClimaxEffect.Slappy;
        r.Run(1);
        Fill(r, 80);
        var notes = r.Host.Notes.Count;
        Assert.Null(r.Engine.MilkByHand(r.Now));
        Assert.Equal(0, r.Host.MilkShown);
        Assert.Equal(["Bob B milked you. +4 Sins."], r.Host.Notes.Skip(notes));
    }

    [Fact]
    public void TheSwitchTurnsTheDrawingOff()
    {
        var r = Rig(80, slappy: true);
        r.Engine.SetShowMilk(false);
        Assert.Null(r.Engine.MilkByHand(r.Now));
        Assert.Equal(0, r.Host.MilkShown);
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
    }

    [Fact]
    public void PausedTheMilkDoesNotFill()
    {
        var r = Rig(50);
        r.Engine.Pause();
        var before = r.Engine.MilkLevel(r.Now);
        r.Run(3600);
        Assert.Equal(before, r.Engine.MilkLevel(r.Now), 1);
        r.Engine.Resume();
        r.Run(3600);
        Assert.Equal(before + 12.5, r.Engine.MilkLevel(r.Now), 1);
    }

    [Fact]
    public void ToldOnceWhenFullAndWhenTheDayEndsThatWay()
    {
        var r = Rig(0);
        r.Playing = false;
        r.Now = r.Now.AddHours(9);
        r.Run(5);
        Assert.Single(r.Host.Notes, n => n.StartsWith("You're full of milk."));
        r.Now = EngineRig.T0.AddDays(1).AddSeconds(5);
        r.Run(2);
        Assert.Single(r.Host.Notes, n => n.StartsWith("You went a day full of milk."));
        Assert.True(r.Save.Pregnancy.Aching);
    }

    [Fact]
    public void ResetAndTurningPregnancyOffClearIt()
    {
        var off = Rig(80);
        off.Engine.DisablePregnancy();
        off.Save.Pregnancy.Enabled = true;
        Assert.False(off.Engine.IsLactating(off.Now));

        var reset = Rig(80);
        reset.Save.Pregnancy.Aching = true;
        reset.Engine.ResetProgress(reset.Now);
        Assert.False(reset.Engine.IsLactating(reset.Now));
        Assert.False(reset.Save.Pregnancy.Aching);
        Assert.Equal(0, reset.Save.Pregnancy.Milkings);

        var setting = Rig(80);
        setting.Engine.SetLactation(false);
        Assert.False(setting.Engine.IsLactating(setting.Now));
        Assert.Equal(0, setting.Engine.MilkLevel(setting.Now));
    }

    [Fact]
    public void AChildCanBeNamedUpToTwentyCharacters()
    {
        var r = Rig(0);
        var child = new ChildRecord();
        r.Engine.NameChild(child, "  Little Star  ");
        Assert.Equal("Little Star", child.Name);
        r.Engine.NameChild(child, new string('a', 40));
        Assert.Equal(20, child.Name.Length);
    }
}

public class KinTagTests
{
    [Fact]
    public void RoundTrip()
    {
        var tag = KinTag.Of(3, 1, 12, 2, KinTag.MilkReady);
        Assert.Equal("K1|3|1|12|2|2", tag.Format());
        Assert.Equal(tag, KinTag.Parse(tag.Format()));
    }

    [Fact]
    public void Caps()
    {
        var tag = KinTag.Of(5000, 5000, 99999, 40);
        Assert.Equal(new KinTag(999, 999, 9999, 9), tag);
        Assert.Equal(KinTag.MilkFull, KinTag.Of(0, 0, 0, 0, 9).Milk);
        Assert.Equal(new KinTag(0, 0, 0, 0), KinTag.Of(-1, -1, -1, -1));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("K1|3|1|12")]
    [InlineData("K1|3|1|12|2")]
    [InlineData("K1|3|1|12|2|0|0")]
    [InlineData("K1|3|1|12|2|4")]
    [InlineData("K2|3|1|12|2")]
    [InlineData("K1|1000|1|12|2|0")]
    [InlineData("K1|3|1|10000|2|0")]
    [InlineData("K1|3|1|12|10|0")]
    [InlineData("K1|-3|1|12|2")]
    [InlineData("K1|x|1|12|2")]
    public void AnythingElseReadsAsAbsent(string? text) => Assert.Null(KinTag.Parse(text));

    [Theory]
    [InlineData(3, 0, "Mother of 3")]
    [InlineData(0, 2, "Father of 2")]
    [InlineData(1, 2, "Mother of 1 · Father of 2")]
    [InlineData(0, 0, "")]
    public void TheChildrenToken(int born, int fathered, string text)
    {
        Assert.Equal(text, KinTag.Describe(born, fathered));
        Assert.Equal(text, PlateComposer.Render("{children}", new PlateValues(10, 0, Born: born, Fathered: fathered)));
        Assert.Empty(PlateComposer.UnknownTokens("{children}"));
    }

    private static EngineRig Idle()
    {
        var r = new EngineRig { Playing = false };
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        return r;
    }

    private static void GiveBirth(EngineRig r, int children = 1)
    {
        var p = r.Save.Pregnancy;
        PregnancyBook.Enable(p, true, true, 3, r.Now);
        p.Births++;
        p.BirthLog.Add(new BirthRecord { BornUtc = r.Now, ConceivedUtc = r.Now.AddDays(-14), Children = Enumerable.Range(0, children).Select(_ => new ChildRecord()).ToList() });
    }

    [Fact]
    public void NothingToSayPublishesNothing()
    {
        var r = Idle();
        PregnancyBook.Enable(r.Save.Pregnancy, true, true, 3, r.Now);
        r.Run(3);
        Assert.Empty(r.Host.KinTags);
        Assert.Null(r.Engine.OwnKinAt(r.Now));
    }

    [Fact]
    public void TheFirstChildPublishesItAndOnlyChangesWriteAgain()
    {
        var r = Idle();
        GiveBirth(r);
        r.Run(5);
        Assert.Equal(["K1|1|0|0|0|0"], r.Host.KinTags);
        r.Save.Pregnancy.Fathered = 2;
        r.Run(5);
        Assert.Equal(["K1|1|0|0|0|0", "K1|1|2|0|0|0"], r.Host.KinTags);
        Assert.Equal(1, r.Engine.OwnPlate.Born);
        Assert.Equal(2, r.Engine.OwnPlate.Fathered);
    }

    [Fact]
    public void HidingAndTurningPregnancyOffClearIt()
    {
        var r = Idle();
        GiveBirth(r, 2);
        r.Run(2);
        Assert.Equal("K1|2|0|0|0|0", r.Host.KinTags[^1]);
        r.Engine.SetHidden(true);
        r.Run(2);
        Assert.Null(r.Host.KinTags[^1]);
        r.Engine.SetHidden(false);
        r.Run(2);
        Assert.Equal("K1|2|0|0|0|0", r.Host.KinTags[^1]);
        r.Engine.DisablePregnancy();
        r.Run(2);
        Assert.Null(r.Host.KinTags[^1]);
        Assert.Equal(0, r.Engine.OwnPlate.Born);
    }

    [Fact]
    public void LactatingAloneIsEnoughAndAMilkingCounts()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 3, r.Now);
        Lactation.Start(r.Save.Pregnancy, r.Now.AddHours(-8));
        r.Run(11);
        Assert.Equal("K1|0|0|0|0|3", r.Host.KinTags[^1]);
        Assert.Null(r.Engine.MilkByHand(r.Now));
        r.Run(2);
        Assert.Equal("K1|0|0|1|0|1", r.Host.KinTags[^1]);
    }

    [Fact]
    public void ATagThatCouldNotBeWrittenIsTriedAgain()
    {
        var r = Idle();
        GiveBirth(r);
        r.Host.TagsWork = false;
        r.Run(2);
        r.Host.TagsWork = true;
        r.Run(2);
        Assert.Equal(["K1|1|0|0|0|0"], r.Host.KinTags);
    }

    [Fact]
    public void ANearbyPlayersCountsShowOnTheirPlate()
    {
        var r = Idle();
        r.BobKin = new KinTag(3, 1, 0, 0);
        r.Run(1);
        var plate = r.Engine.PlateOf(r.Bob)!.Value;
        Assert.Equal("Mother of 3 · Father of 1", PlateComposer.Render("{children}", plate));
        r.BobKin = null;
        r.Run(1);
        Assert.Equal("", PlateComposer.Render("{children}", r.Engine.PlateOf(r.Bob)!.Value));
    }
}

public class FatherOfTwinsTests
{
    private static BodyTag Carrying(string father) => new(BodyFlags.CanCarry, PregnancyStage.Second, BondHashes.Of(father));

    private static EngineRig Near(KinTag? kin)
        => new() { Playing = false, BobBody = Carrying("Alice A@W"), BobKin = kin };

    [Fact]
    public void TwinsCountTwo()
    {
        var r = Near(new KinTag(0, 0, 0, 2));
        r.Run(5);
        Assert.Equal(2, r.Save.Pregnancy.Fathered);
        Assert.Single(r.Host.Notes, n => n == "Bob B is carrying your twins.");
    }

    [Fact]
    public void WithoutAFamilyTagItIsOne()
    {
        var r = Near(null);
        r.Run(5);
        Assert.Equal(1, r.Save.Pregnancy.Fathered);
        Assert.Single(r.Host.Notes, n => n == "Bob B is carrying your child.");
    }

    [Fact]
    public void ACountThatArrivesLateTopsItUpOnce()
    {
        var r = Near(null);
        r.Run(2);
        Assert.Equal(1, r.Save.Pregnancy.Fathered);
        r.BobKin = new KinTag(0, 0, 0, 2);
        r.Run(5);
        Assert.Equal(2, r.Save.Pregnancy.Fathered);
        r.BobKin = null;
        r.Run(2);
        r.BobKin = new KinTag(0, 0, 0, 2);
        r.Run(2);
        Assert.Equal(2, r.Save.Pregnancy.Fathered);
    }

    [Fact]
    public void ANewPregnancyCountsAgain()
    {
        var r = Near(new KinTag(0, 0, 0, 2));
        r.Run(2);
        r.BobBody = BodyTag.Empty;
        r.BobKin = new KinTag(2, 0, 0, 0);
        r.Run(2);
        r.BobBody = Carrying("Alice A@W");
        r.BobKin = new KinTag(2, 0, 0, 1);
        r.Run(2);
        Assert.Equal(3, r.Save.Pregnancy.Fathered);
    }
}

public class MilkingGivenTests
{
    private static EngineRig InScene()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.BobKin = new KinTag(1, 0, 0, 0);
        r.Run(11);
        return r;
    }

    [Fact]
    public void ThePartnersMilkingCountsAsOneGiven()
    {
        var r = InScene();
        var xp = r.Save.Xp;
        var sins = r.Save.Wallet.Sins;
        r.BobKin = new KinTag(1, 0, 1, 0);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.MilkingsGiven);
        Assert.Equal(xp, r.Save.Xp);
        Assert.Equal(sins, r.Save.Wallet.Sins);
    }

    [Fact]
    public void AStrangerNearbyDoesNot()
    {
        var r = new EngineRig { Playing = false, BobKin = new KinTag(1, 0, 0, 0) };
        r.Run(11);
        r.BobKin = new KinTag(1, 0, 1, 0);
        r.Run(2);
        Assert.Equal(0, r.Save.Pregnancy.MilkingsGiven);
    }

    [Fact]
    public void SomeoneJustSeenDoesNot()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Run(11);
        r.BobKin = new KinTag(1, 0, 7, 0);
        r.Run(2);
        Assert.Equal(0, r.Save.Pregnancy.MilkingsGiven);
    }

    [Fact]
    public void OnceAMinute()
    {
        var r = InScene();
        r.BobKin = new KinTag(1, 0, 1, 0);
        r.Run(5);
        r.BobKin = new KinTag(1, 0, 2, 0);
        r.Run(5);
        Assert.Equal(1, r.Save.Pregnancy.MilkingsGiven);
        r.Run(60);
        r.BobKin = new KinTag(1, 0, 3, 0);
        r.Run(1);
        Assert.Equal(2, r.Save.Pregnancy.MilkingsGiven);
    }
}

public class FamilyAchievementTests
{
    private static bool Earned(string id, CharacterSave save)
    {
        var def = GoalCatalog.FindAchievement(id)!;
        return def.Progress(save) >= def.Target;
    }

    private static readonly string[] Ids = ["first_drop", "dairy", "wet_nurse", "milkmaid", "double_trouble", "big_family", "dynasty"];

    [Fact]
    public void EachIsEarnedAtItsMark()
    {
        var save = new CharacterSave();
        var p = save.Pregnancy;
        Assert.All(Ids, id => Assert.False(Earned(id, save), id));

        p.Milkings = 1;
        Assert.True(Earned("first_drop", save));
        Assert.False(Earned("dairy", save));
        p.Milkings = 25;
        Assert.True(Earned("dairy", save));
        p.Milkings = 100;
        Assert.True(Earned("wet_nurse", save));
        p.MilkingsGiven = 10;
        Assert.True(Earned("milkmaid", save));

        p.BirthLog.Add(new BirthRecord());
        Assert.False(Earned("double_trouble", save));
        p.BirthLog.Add(new BirthRecord { Children = [new ChildRecord(), new ChildRecord()] });
        Assert.True(Earned("double_trouble", save));
        Assert.False(Earned("big_family", save));
        p.BirthLog.Add(new BirthRecord { Children = [new ChildRecord(), new ChildRecord()] });
        Assert.True(Earned("big_family", save));
        Assert.False(Earned("dynasty", save));
        p.Fathered = 5;
        Assert.True(Earned("dynasty", save));
    }

    [Fact]
    public void HiddenWhilePregnancyIsOff()
    {
        var off = new CharacterSave();
        Assert.DoesNotContain(GoalCatalog.Shown(off), a => Ids.Contains(a.Id));

        var on = new CharacterSave();
        on.Pregnancy.Enabled = true;
        var shown = GoalCatalog.Shown(on).Select(a => a.Id).ToList();
        Assert.Contains("first_drop", shown);
        Assert.Contains("dairy", shown);
        Assert.DoesNotContain("wet_nurse", shown);
        Assert.Contains("dynasty", shown);
    }

    [Fact]
    public void TheFirstMilkingEarnsFirstDrop()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 3, r.Now);
        Lactation.Start(r.Save.Pregnancy, r.Now.AddHours(-8));
        r.Run(11);
        Assert.Null(r.Engine.MilkByHand(r.Now));
        r.Run(2);
        Assert.Contains("first_drop", r.Save.Goals.Achievements);
    }
}

public class MilkTagTests
{
    [Fact]
    public void RoundTrip()
    {
        var tag = new MilkTag(BondHashes.Of("Alice A@W"), 7);
        Assert.Equal($"M1|{BondHashes.Of("Alice A@W")}|7", tag.Format());
        Assert.Equal(tag, MilkTag.Parse(tag.Format()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("M1|0a1b2c3d")]
    [InlineData("M1|0a1b2c3d|0")]
    [InlineData("M1|0a1b2c3d|10000")]
    [InlineData("M1|0A1B2C3D|1")]
    [InlineData("M1|alice|1")]
    [InlineData("M2|0a1b2c3d|1")]
    [InlineData("M1|0a1b2c3d|1|2")]
    public void AnythingElseReadsAsAbsent(string? text) => Assert.Null(MilkTag.Parse(text));
}

public class SelfGropeTests
{
    private static EngineRig Lactating(bool slappy)
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon()) { Playing = false };
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 3, r.Now);
        Lactation.Start(r.Save.Pregnancy, r.Now.AddHours(-8));
        if (slappy)
        {
            r.SlappyHeart = 0;
            r.Effect = ClimaxEffect.Slappy;
        }
        r.Run(2);
        return r;
    }

    [Fact]
    public void MilkingByHandHoldsTheirOwnChest()
    {
        var r = Lactating(slappy: true);
        Assert.Null(r.Engine.MilkByHand(r.Now));
        Assert.Equal([null], r.Host.Groped);
        Assert.Equal(1, r.Host.MilkShown);
    }

    [Fact]
    public void NotWithTheSwitchOffOrWithoutSlappy()
    {
        var off = Lactating(slappy: true);
        off.Engine.SetGropeOnMilk(false);
        Assert.Null(off.Engine.MilkByHand(off.Now));
        Assert.Empty(off.Host.Groped);
        Assert.Equal(1, off.Host.MilkShown);

        var cummy = Lactating(slappy: false);
        Assert.Null(cummy.Engine.MilkByHand(cummy.Now));
        Assert.Empty(cummy.Host.Groped);
    }

    [Fact]
    public void ARefusedMilkingHoldsNothing()
    {
        var r = Lactating(slappy: true);
        Lactation.Milk(r.Save.Pregnancy, r.Now);
        Assert.NotNull(r.Engine.MilkByHand(r.Now));
        Assert.Empty(r.Host.Groped);
    }

    [Fact]
    public void TheFamilyTagSaysHowMuchMilkThereIs()
    {
        var r = Lactating(slappy: false);
        Assert.Equal(KinTag.MilkFull, r.Engine.OwnKinAt(r.Now)!.Value.Milk);
        Assert.Null(r.Engine.MilkByHand(r.Now));
        Assert.Equal(KinTag.MilkLow, r.Engine.OwnKinAt(r.Now)!.Value.Milk);
        Assert.Equal(KinTag.MilkReady, r.Engine.OwnKinAt(r.Now.AddHours(3))!.Value.Milk);
        r.Engine.SetLactation(false);
        Assert.Null(r.Engine.OwnKinAt(r.Now));
    }
}

public class MilkedByOthersTests
{
    /// Lactating and full, with Bob standing close and no scene.
    private static EngineRig Full(MilkConsent who)
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon()) { Playing = false, Distance = 2 };
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 3, r.Now);
        Lactation.Start(r.Save.Pregnancy, r.Now.AddHours(-8));
        r.Save.Pregnancy.MilkedBy = who;
        r.Run(2);
        return r;
    }

    private static MilkTag Ask(EngineRig r, int count = 1) => new(BondHashes.Of(r.SelfKey!), count);

    [Fact]
    public void AnyoneCloseWhenAllowed()
    {
        var r = Full(MilkConsent.Anyone);
        var sins = r.Save.Wallet.Sins;
        r.BobMilk = Ask(r);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
        Assert.Equal(r.Bob.Key, r.Save.Pregnancy.LastMilkedBy);
        Assert.Equal(5, r.Save.Wallet.Sins - sins);
        Assert.Contains("Bob B milked you. +5 Sins.", r.Host.Notes);
        // The same ask still up changes nothing more.
        r.Save.Pregnancy.MilkEmptiedUtc = r.Now.AddHours(-8);
        r.Run(5);
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
    }

    [Fact]
    public void NobodyMeansNobody()
    {
        var r = Full(MilkConsent.Nobody);
        r.BobMilk = Ask(r);
        r.Run(2);
        Assert.Equal(0, r.Save.Pregnancy.Milkings);
    }

    [Fact]
    public void AStrangerIsNotAPartner()
    {
        var r = Full(MilkConsent.Partners);
        r.BobMilk = Ask(r);
        r.Run(2);
        Assert.Equal(0, r.Save.Pregnancy.Milkings);
    }

    [Fact]
    public void TheScenePartnerIs()
    {
        var r = Full(MilkConsent.Partners);
        r.Playing = true;
        r.Run(11);
        Assert.True(r.Engine.IsVerified);
        r.Save.Pregnancy.MilkEmptiedUtc = r.Now.AddHours(-4);
        r.BobMilk = Ask(r);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
        Assert.Contains("Bob B milked you. +3 Sins.", r.Host.Notes);
    }

    [Fact]
    public void AnAskForSomeoneElseIsNotTheirs()
    {
        var r = Full(MilkConsent.Anyone);
        r.BobMilk = new MilkTag(BondHashes.Of("Carol C@W"), 1);
        r.Run(2);
        Assert.Equal(0, r.Save.Pregnancy.Milkings);
    }

    [Fact]
    public void TooFarOrTooLittleOrPaused()
    {
        var far = Full(MilkConsent.Anyone);
        far.Distance = 9;
        far.Run(1);
        far.BobMilk = Ask(far);
        far.Run(2);
        Assert.Equal(0, far.Save.Pregnancy.Milkings);

        var little = Full(MilkConsent.Anyone);
        little.Save.Pregnancy.MilkEmptiedUtc = little.Now.AddHours(-1);
        little.BobMilk = Ask(little);
        little.Run(2);
        Assert.Equal(0, little.Save.Pregnancy.Milkings);

        var paused = Full(MilkConsent.Anyone);
        paused.Engine.Pause();
        paused.BobMilk = Ask(paused);
        paused.Run(2);
        Assert.Equal(0, paused.Save.Pregnancy.Milkings);
    }

    [Fact]
    public void AnAskAlreadyUpWhenTheyWalkInIsOld()
    {
        var r = Full(MilkConsent.Anyone);
        r.BobVisible = false;
        r.Run(2);
        r.BobMilk = Ask(r, 3);
        r.BobVisible = true;
        r.Run(2);
        Assert.Equal(0, r.Save.Pregnancy.Milkings);
        r.BobMilk = Ask(r, 4);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.Milkings);
    }

    [Fact]
    public void SlappyShowsTheMilkButNotTheirOwnHands()
    {
        var r = Full(MilkConsent.Anyone);
        r.SlappyHeart = 0;
        r.Effect = ClimaxEffect.Slappy;
        r.Run(1);
        r.BobMilk = Ask(r);
        r.Run(1);
        Assert.Equal(1, r.Host.MilkShown);
        Assert.Empty(r.Host.Groped);
    }
}

public class MilkingOthersTests
{
    private static EngineRig Near(int milk, bool slappy = false)
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon()) { Playing = false, Distance = 2 };
        r.BobKin = new KinTag(1, 0, 0, 0, milk);
        if (slappy)
        {
            r.SlappyHeart = 0;
            r.Effect = ClimaxEffect.Slappy;
        }
        r.Run(2);
        return r;
    }

    [Fact]
    public void TheAskGoesOutAndComesDownAgain()
    {
        var r = Near(KinTag.MilkReady);
        Assert.True(r.Engine.CanMilk(r.Bob));
        Assert.Null(r.Engine.MilkOther(r.Now, r.Bob));
        r.Run(1);
        Assert.Equal([$"M1|{BondHashes.Of(r.Bob.Key)}|1"], r.Host.MilkTags);
        r.Run(31);
        Assert.Null(r.Host.MilkTags[^1]);
        Assert.Equal(2, r.Host.MilkTags.Count);
        Assert.Null(r.Engine.MilkOther(r.Now, r.Bob));
        r.Run(1);
        Assert.Equal($"M1|{BondHashes.Of(r.Bob.Key)}|2", r.Host.MilkTags[^1]);
    }

    [Fact]
    public void RefusedWithItsReason()
    {
        var none = Near(KinTag.MilkNone);
        Assert.Equal("Bob B isn't lactating.", none.Engine.MilkOther(none.Now, none.Bob));
        var low = Near(KinTag.MilkLow);
        Assert.Equal("Bob B doesn't have enough milk yet.", low.Engine.MilkOther(low.Now, low.Bob));

        var far = Near(KinTag.MilkFull);
        far.Distance = 9;
        far.Run(1);
        Assert.False(far.Engine.CanMilk(far.Bob));
        Assert.Equal("Bob B is too far away.", far.Engine.MilkOther(far.Now, far.Bob));

        var twice = Near(KinTag.MilkFull);
        Assert.Null(twice.Engine.MilkOther(twice.Now, twice.Bob));
        Assert.Equal("Give it a moment.", twice.Engine.MilkOther(twice.Now, twice.Bob));

        var paused = Near(KinTag.MilkFull);
        paused.Engine.Pause();
        Assert.Equal("You're paused.", paused.Engine.MilkOther(paused.Now, paused.Bob));
        Assert.Empty(paused.Host.MilkTags);
    }

    [Fact]
    public void TheirMilkingAfterTheAskCountsAsGiven()
    {
        var r = Near(KinTag.MilkFull);
        Assert.Null(r.Engine.MilkOther(r.Now, r.Bob));
        r.Run(2);
        r.BobKin = new KinTag(1, 0, 1, 0, KinTag.MilkLow);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.MilkingsGiven);
    }

    [Fact]
    public void WithoutAnAskItDoesNot()
    {
        var r = Near(KinTag.MilkFull);
        r.BobKin = new KinTag(1, 0, 1, 0, KinTag.MilkLow);
        r.Run(2);
        Assert.Equal(0, r.Save.Pregnancy.MilkingsGiven);
    }

    [Fact]
    public void SlappyPutsTheHandsOnThem()
    {
        var r = Near(KinTag.MilkFull, slappy: true);
        Assert.Null(r.Engine.MilkOther(r.Now, r.Bob));
        Assert.Equal([r.Bob.Key], r.Host.Groped);

        var cummy = Near(KinTag.MilkFull);
        Assert.Null(cummy.Engine.MilkOther(cummy.Now, cummy.Bob));
        Assert.Empty(cummy.Host.Groped);
    }
}
