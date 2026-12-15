using Corruption.Core;

namespace Corruption.Tests;

public class ExposureSettlementTests
{
    private const string Sender = "GrabbySlappyUI";
    private static readonly ExposureEvent Layer = new(Sender, "session.l1", "layer", "Bob B", "W", "ch", 0, false);
    private static readonly ExposureEvent Inside = new(Sender, "session.c1", "creampie", "Bob B", "W", "pussy", 60, true);
    private static ExposureEvent Control(string kind, string part = "") => new(Sender, kind, kind, "", "", part, 0, false);
    private static long Count(EngineRig rig, GoalKind kind) => rig.Save.Goals.Stats.GetValueOrDefault(kind.ToString());

    private sealed class Rolls(double value) : Random
    {
        public int Count { get; private set; }
        public override double NextDouble() { Count++; return value; }
    }

    private static EngineRig Rig(Random? random = null, bool withTag = true)
    {
        var r = new EngineRig(random ?? new FixedRandom(0.99)) { BobVisible = withTag };
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        r.Save.Level = 50;
        r.Save.SeenPartners.Add(r.Bob.Key);
        r.Save.SeenActs.Add(r.Act.Key);
        r.Save.PluginConsent.Allowed = true;
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 5, r.Now);
        r.BobBody = BodyTag.Empty with { Flags = BodyFlags.CanBreed };
        r.Engine.UseSlappyExposures = true;
        r.Run(11);
        return r;
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void EitherOrderPaysOneRealHitAndOnePartnerCredit(bool tagFirst, bool inside)
    {
        var rolls = new Rolls(0.99);
        var r = Rig(rolls);
        var own = 0;
        var partner = 0;
        r.Engine.Climaxed += () => own++;
        r.Engine.PartnerClimaxed += _ => partner++;
        var xp = r.Save.Xp;
        var e = inside ? Inside : Layer;
        if (tagFirst) r.BobClimaxes();
        Assert.Equal("accepted", r.Engine.ReportExposure(e, r.Now));
        Assert.Equal("duplicate", r.Engine.ReportExposure(e, r.Now));
        if (!tagFirst) r.BobClimaxes();
        Assert.Equal("duplicate", r.Engine.ReportExposure(e, r.Now));
        r.BobClimaxes();
        Assert.Equal(1, partner);
        Assert.Equal(0, own);
        Assert.Equal(1, Count(r, GoalKind.PartnerClimaxes));
        Assert.Equal(inside ? 1 : 0, Count(r, GoalKind.Creampies));
        Assert.Equal(inside ? 0 : 1, Count(r, GoalKind.LayersReceived));
        Assert.Equal(inside ? 1 : 0, rolls.Count);
        Assert.Equal(0, r.Save.CreampieRefreshes);
        Assert.Equal(r.Balance.ClimaxXp * r.Balance.PartnerClimaxShare + (inside ? CreampieRules.Xp : r.Balance.LayerXp), r.Save.Xp - xp, 6);
        Assert.Empty(r.Host.Layers);
        Assert.Empty(r.Host.Creampies);
    }

    [Fact]
    public void MissingOrUnrelatedHitLeavesOnlyTheOriginalTagReward()
    {
        var r = Rig(new FixedRandom(0));
        r.Host.InsideHole = CreampieAim.Pussy;
        var xp = r.Save.Xp;
        r.BobClimaxes();
        Assert.Equal("accepted", r.Engine.ReportExposure(Layer with { SourceWorld = "Elsewhere" }, r.Now));
        r.Run(11);
        Assert.Equal("accepted", r.Engine.ReportExposure(Layer, r.Now));
        Assert.Equal(1, Count(r, GoalKind.PartnerClimaxes));
        Assert.Equal(0, Count(r, GoalKind.LayersReceived));
        Assert.Equal(0, Count(r, GoalKind.Creampies));
        Assert.Equal(r.Balance.ClimaxXp * r.Balance.PartnerClimaxShare + r.Engine.Status.LastTickXp, r.Save.Xp - xp, 6);
        Assert.Empty(r.Host.Layers);
        Assert.Empty(r.Host.Creampies);
        Assert.False(PregnancyBook.IsPregnant(r.Save.Pregnancy));
    }

    [Fact]
    public void LostTagDoesNotInventASceneOrRetroactivelyMatchALaterClimax()
    {
        var r = Rig();
        Assert.Equal("accepted", r.Engine.ReportExposure(Inside, r.Now));
        r.Run(11);
        Assert.Equal(0, Count(r, GoalKind.PartnerClimaxes));
        r.BobClimaxes();
        Assert.Equal(1, Count(r, GoalKind.PartnerClimaxes));
        Assert.Equal(0, Count(r, GoalKind.Creampies));
    }

    [Fact]
    public void UntaggedSourceCanOnlyBreedAndTheResponseNeverDistinguishesASecretPregnancy()
    {
        foreach (var roll in new[] { 0.0, 0.99 })
        {
            var r = Rig(new FixedRandom(roll), false);
            var announced = false;
            r.Engine.Conceived += (_, _, _) => announced = true;
            var notes = r.Host.Notes.Count;
            Assert.Equal("accepted", r.Engine.ReportExposure(Inside, r.Now));
            Assert.Equal("accepted", r.Engine.ReportExposure(Layer, r.Now));
            r.Run(2);
            Assert.False(announced);
            Assert.Equal(notes, r.Host.Notes.Count);
            Assert.Equal(0, r.Save.Xp);
            Assert.Equal(0, Count(r, GoalKind.Creampies));
            Assert.Equal(0, Count(r, GoalKind.LayersReceived));
            Assert.Equal(roll == 0, PregnancyBook.IsSecret(r.Save.Pregnancy));
            Assert.Equal("none", ApiSnapshots.Pregnancy(r.Save, r.SelfKey, r.Now).Stage);
            if (roll == 0) Assert.Equal(Sender, r.Save.Pregnancy.ConceivedSource);
        }
    }

    [Theory]
    [InlineData("inactive", "ignored")]
    [InlineData("paused", "not-allowed")]
    [InlineData("hidden", "not-allowed")]
    [InlineData("consent", "not-allowed")]
    [InlineData("unconfigured", "unavailable")]
    [InlineData("no-character", "unavailable")]
    [InlineData("layer-disabled", "ignored")]
    [InlineData("blocked", "ignored")]
    [InlineData("paused-peer", "ignored")]
    [InlineData("self", "ignored")]
    [InlineData("unsafe-breed", "invalid")]
    public void RejectedEventsDoNotReserveAnIdChangeStateOrRoll(string mode, string result)
    {
        var r = Rig(new FixedRandom(0));
        var e = Inside;
        var calls = 0;
        r.Engine.TryRememberExposure = (_, _) => { calls++; return true; };
        switch (mode)
        {
            case "inactive": r.Engine.UseSlappyExposures = false; break;
            case "paused": r.Engine.Pause(); break;
            case "hidden": r.Engine.SetHidden(true); break;
            case "consent": r.Save.PluginConsent.Allowed = false; break;
            case "unconfigured": r.Save.Setup = null; break;
            case "no-character": r.SelfKey = null; r.Run(1); break;
            case "layer-disabled": r.Engine.LayerOnPartnerClimax = false; break;
            case "blocked": r.Blocked = [CummyParts.Groin]; r.Run(1); break;
            case "paused-peer": r.BobTag = r.BobTag with { Paused = true }; r.Run(1); break;
            case "self": e = Inside with { SourceName = "Alice A" }; break;
            case "unsafe-breed": e = Inside with { Part = CreampieAim.Ass }; break;
        }
        Assert.Equal(result, r.Engine.ReportExposure(e, r.Now));
        Assert.Equal(0, calls);
        Assert.Empty(r.Engine.DrippingHoles);
        Assert.False(PregnancyBook.IsPregnant(r.Save.Pregnancy));
    }

    [Theory]
    [InlineData("pause")]
    [InlineData("hidden")]
    [InlineData("withdraw")]
    [InlineData("new-zone")]
    [InlineData("provider")]
    [InlineData("reset")]
    [InlineData("part-block")]
    public void InterruptedMatchesNeverPayLater(string interruption)
    {
        var r = Rig();
        Assert.Equal("accepted", r.Engine.ReportExposure(Layer, r.Now));
        switch (interruption)
        {
            case "pause": r.Engine.Pause(); r.Engine.Resume(); break;
            case "hidden": r.Engine.SetHidden(true); r.Engine.SetHidden(false); break;
            case "withdraw": r.Save.PluginConsent.Allowed = false; r.Run(1); r.Save.PluginConsent.Allowed = true; break;
            case "new-zone": r.Engine.ClearExposures(); break;
            case "provider": r.Engine.UseSlappyExposures = false; r.Engine.UseSlappyExposures = true; break;
            case "reset": r.Engine.ReportExposure(Control("reset"), r.Now); break;
            case "part-block": r.Blocked = [Layer.Part]; r.Run(1); r.Blocked = []; break;
        }
        r.BobClimaxes();
        Assert.Equal(0, Count(r, GoalKind.LayersReceived));
        Assert.Equal(0, r.Engine.ExposureLayers);
        Assert.Equal("duplicate", r.Engine.ReportExposure(Layer, r.Now));
    }

    [Fact]
    public void HiddenPartnerCreditAndBlockedUnknownPartCannotPay()
    {
        var r = Rig();
        r.Engine.SetHidden(true);
        r.BobClimaxes();
        r.Engine.SetHidden(false);
        Assert.Equal(0, Count(r, GoalKind.PartnerClimaxes));
        r.Blocked = ["st", CummyParts.Butt];
        r.Run(1);
        Assert.Equal("ignored", r.Engine.ReportExposure(Layer with { Part = "" }, r.Now));
        Assert.Equal("ignored", r.Engine.ReportExposure(Inside with { AllowBreed = false, Part = "ass" }, r.Now));
        Assert.Equal("accepted", r.Engine.ReportExposure(Layer, r.Now));
        Assert.Equal(0, Count(r, GoalKind.LayersReceived));
    }

    [Fact]
    public void PersistentReplayProtectionIsReservedBeforeEffectsAndScopedBySource()
    {
        HashSet<string> keys = [];
        var r = Rig(new FixedRandom(0));
        r.Engine.TryRememberExposure = (_, _) => throw new IOException();
        Assert.Equal("error", r.Engine.ReportExposure(Inside, r.Now));
        Assert.Empty(r.Engine.DrippingHoles);
        Assert.False(PregnancyBook.IsPregnant(r.Save.Pregnancy));
        r.Engine.TryRememberExposure = (key, _) => keys.Add(key);
        Assert.Equal("accepted", r.Engine.ReportExposure(Inside, r.Now));
        Assert.Matches("^[0-9A-F]{64}$", Assert.Single(keys));
        var reloaded = Rig(new FixedRandom(0));
        reloaded.Engine.TryRememberExposure = (key, _) => keys.Add(key);
        Assert.Equal("duplicate", reloaded.Engine.ReportExposure(Inside with { SourceName = "BOB B", SourceWorld = "w" }, reloaded.Now));
        Assert.False(PregnancyBook.IsPregnant(reloaded.Save.Pregnancy));
        Assert.Equal("accepted", reloaded.Engine.ReportExposure(Inside with { SourceWorld = "Other" }, reloaded.Now));
        Assert.Equal(2, keys.Count);
    }

    [Theory]
    [InlineData("no-opt-in")]
    [InlineData("ass")]
    [InlineData("protection")]
    [InlineData("no-role")]
    [InlineData("pregnancy-off")]
    [InlineData("cannot-carry")]
    [InlineData("recovering")]
    public void ValidHitsRespectIndependentBreedingRules(string reason)
    {
        var rolls = new Rolls(0);
        var r = Rig(rolls);
        var e = Inside;
        switch (reason)
        {
            case "no-opt-in": e = Inside with { AllowBreed = false }; break;
            case "ass": e = Inside with { Part = "ass", AllowBreed = false }; break;
            case "protection": r.Save.Inventory[ItemIds.Contraceptive] = 1; Assert.Null(r.Engine.UseItem(ItemIds.Contraceptive, r.Now)); break;
            case "no-role": r.BobBody = BodyTag.Empty; r.Run(1); break;
            case "pregnancy-off": r.Engine.DisablePregnancy(); break;
            case "cannot-carry": r.Save.Pregnancy.CanCarry = false; break;
            case "recovering": r.Save.Pregnancy.RecoveryUntilUtc = r.Now.AddDays(1); break;
        }
        Assert.Equal("accepted", r.Engine.ReportExposure(e, r.Now));
        r.BobClimaxes();
        Assert.Equal(0, rolls.Count);
        Assert.Equal(1, Count(r, GoalKind.Creampies));
    }

    [Theory]
    [InlineData("plugin")]
    [InlineData("scene")]
    [InlineData("cummy")]
    [InlineData("exposure")]
    public void ProviderSwitchAndDifferentEventIdsCannotBypassPerPeerBreedGap(string first)
    {
        var rolls = new Rolls(0.99);
        var r = Rig(rolls);
        var at = r.Now;
        switch (first)
        {
            case "plugin": Assert.Equal("bred", r.Engine.BreedFromPlugin(at, r.Bob, Sender)); break;
            case "scene": r.Engine.UseSlappyExposures = false; r.Host.InsideHole = "pussy"; r.Creampies = []; r.BobClimaxes(); break;
            case "cummy": r.Engine.UseSlappyExposures = false; r.Engine.CreampieFromCummy(r.Bob, "pussy", at); break;
            case "exposure": Assert.Equal("accepted", r.Engine.ReportExposure(Inside, at)); break;
        }
        Assert.Equal(1, rolls.Count);
        r.Engine.UseSlappyExposures = true;
        r.Engine.ClearExposures();
        Assert.Equal("accepted", r.Engine.ReportExposure(Inside with { EventId = "another" }, at.AddSeconds(20)));
        r.Engine.UseSlappyExposures = false;
        r.Engine.CreampieFromCummy(r.Bob, "pussy", at.AddSeconds(40));
        Assert.Equal("too-soon", r.Engine.BreedFromPlugin(at.AddSeconds(59), r.Bob, Sender));
        Assert.Equal(1, rolls.Count);
        r.Engine.UseSlappyExposures = true;
        Assert.Equal("accepted", r.Engine.ReportExposure(Inside with { SourceWorld = "Other" }, at.AddSeconds(59)));
        Assert.Equal("accepted", r.Engine.ReportExposure(Inside with { EventId = "new" }, at.AddSeconds(60)));
        Assert.Equal(3, rolls.Count);
    }

    [Fact]
    public void RealPartsAndIndependentDripsDriveMoodlesWithoutClaimingCummyFeatures()
    {
        var r = Rig();
        Assert.Equal("accepted", r.Engine.ReportExposure(Layer with { Part = "" }, r.Now));
        Assert.Empty(r.Engine.ExposureParts);
        foreach (var part in CummyParts.All)
            Assert.Equal("accepted", r.Engine.ReportExposure(Layer with { EventId = part, Part = part }, r.Now));
        Assert.Equal(CummyParts.All.Count + 1, r.Engine.LayersWorn);
        Assert.Equal(CummyParts.All.Count, r.Engine.ExposureParts.Count);
        Assert.Equal("accepted", r.Engine.ReportExposure(Inside with { RemainingSeconds = 5 }, r.Now));
        Assert.Equal("accepted", r.Engine.ReportExposure(Inside with { EventId = "ass", Part = "ass", AllowBreed = false }, r.Now));
        r.Run(3);
        var input = new MoodlesInput(true, 0, r.Engine.LayersWorn, false, 0, false, false, false, Dripping: r.Engine.DrippingHoles);
        var plan = MoodlesPlan.Plan(input);
        Assert.Equal(3, plan[MoodleKind.Dripping]);
        Assert.Equal(CummyParts.All.Count + 1, plan[MoodleKind.Marked]);
        Assert.Equal(3, r.Engine.ExposureDrips["pussy"]);
        Assert.Equal("accepted", r.Engine.ReportExposure(Control("clean"), r.Now));
        Assert.Equal(0, r.Engine.LayersWorn);
        Assert.Equal(2, r.Engine.DrippingHoles.Count);
        r.Run(3);
        Assert.Equal("ass", Assert.Single(r.Engine.DrippingHoles));
        Assert.Equal("accepted", r.Engine.ReportExposure(Control("drip-end", "ass"), r.Now));
        Assert.Empty(r.Engine.DrippingHoles);
        Assert.False(r.Save.HadCummyV5);
        Assert.False(r.Save.HadCummyV6);
        Assert.Equal(0, r.Save.BothWays);
        Assert.Equal(0, r.Save.HeadToToe);
        Assert.Equal(0, r.Save.Glazed);
        Assert.Equal(0, Count(r, GoalKind.FullBodyLayers));
        Assert.Equal(0, Count(r, GoalKind.Licks));
        Assert.Null(r.Engine.LastLick);
    }

    [Theory]
    [InlineData(11, false)]
    [InlineData(12, true)]
    public void RefreshRequiresANewEventBeforeExpiry(int lifetime, bool refresh)
    {
        var r = Rig();
        var first = Inside with { RemainingSeconds = lifetime };
        Assert.Equal("accepted", r.Engine.ReportExposure(first, r.Now));
        r.Run(10);
        Assert.Equal("duplicate", r.Engine.ReportExposure(first, r.Now));
        r.Run(1);
        Assert.Equal("accepted", r.Engine.ReportExposure(Inside with { EventId = "second" }, r.Now));
        r.BobClimaxes();
        Assert.Equal(1, Count(r, GoalKind.Creampies));
        Assert.Equal(refresh ? 1 : 0, r.Save.CreampieRefreshes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BothWaysRequiresTwoCreditedPartnersWithOverlappingTimers(bool shorten)
    {
        var r = Rig();
        r.BobClimaxes();
        Assert.Equal("accepted", r.Engine.ReportExposure(Inside, r.Now));
        if (shorten) r.Engine.ReportExposure(Inside with { EventId = "shorter", RemainingSeconds = 1 }, r.Now);
        var other = new PeerRecord { Name = "Eve E", World = "Y" };
        r.BobVisible = false;
        r.Others = [new VisiblePlayer(other, 1, EngineRig.BobPose, r.BobTag, Body: BodyTag.Empty)];
        r.Run(11);
        var second = Inside with { SourceName = other.Name, SourceWorld = other.World, AllowBreed = false, Part = "ass" };
        Assert.Equal("accepted", r.Engine.ReportExposure(second, r.Now));
        Assert.Equal(0, r.Save.BothWays);
        r.Others[0] = r.Others[0] with { Tag = r.BobTag with { ClimaxCount = 2 } };
        r.Run(1);
        Assert.Equal(shorten ? 0 : 1, r.Save.BothWays);
        Assert.Equal(2, r.Save.CreampiePartners.Count);
        Assert.Equal(2, Count(r, GoalKind.Creampies));
        Assert.False(r.Save.HadCummyV6);
    }

    [Fact]
    public void CreampieGoalsRequireAPaidHitInTheCurrentSessionAndDoNotEnableLicks()
    {
        var r = Rig();
        bool CanDraw(string id)
        {
            for (int seed = 1; seed <= 50; seed++)
            {
                r.Save.Goals.Seed = seed;
                r.Save.Goals.DailyKey = "";
                r.Run(1);
                if (r.Save.Goals.Daily.Any(g => g.Id == id)) return true;
            }
            return false;
        }
        Assert.False(CanDraw("d_creampie"));
        r.Engine.ReportExposure(Inside, r.Now);
        Assert.False(CanDraw("d_creampie"));
        r.BobClimaxes();
        r.Engine.ReportExposure(Inside with { EventId = "pay" }, r.Now);
        Assert.True(CanDraw("d_creampie"));
        Assert.False(CanDraw("d_lick"));
        Assert.False(r.Save.HadCummyV6);
        r.Engine.ClearExposures();
        Assert.False(CanDraw("d_creampie"));
    }

    [Theory]
    [InlineData(CravingKind.Creampie)]
    [InlineData(CravingKind.Layer)]
    public void CravingsAreUnlockedIndependentlyByVerifiedEvents(CravingKind wanted)
    {
        var r = Rig();
        var p = r.Save.Pregnancy;
        PregnancyBook.Conceive(p, r.Now, r.Bob.Key);
        PregnancyBook.Confirm(p, r.Now);
        HashSet<CravingKind> Draw()
        {
            HashSet<CravingKind> kinds = [];
            for (var seed = 1; seed <= 50; seed++)
            {
                r.Save.Goals.Seed = seed;
                p.CravingDay = "";
                r.Run(1);
                if (p.Craving is { } kind) kinds.Add(kind);
            }
            return kinds;
        }
        Assert.DoesNotContain(wanted, Draw());
        r.Engine.ReportExposure(wanted == CravingKind.Creampie ? Inside : Layer, r.Now);
        r.BobClimaxes();
        var after = Draw();
        Assert.Contains(wanted, after);
        Assert.DoesNotContain(wanted == CravingKind.Creampie ? CravingKind.Layer : CravingKind.Creampie, after);
        Assert.False(r.Save.HadCummyV6);
    }

    [Fact]
    public void OnlyAGenuineSurfaceHitSatisfiesALayerCraving()
    {
        var r = Rig();
        var p = r.Save.Pregnancy;
        PregnancyBook.Conceive(p, r.Now, r.Bob.Key);
        PregnancyBook.Confirm(p, r.Now);
        p.Craving = CravingKind.Layer;
        r.Engine.ReportExposure(Inside, r.Now);
        r.BobClimaxes();
        Assert.False(p.CravingMet);
        r.Run(60);
        r.Engine.ReportExposure(Layer, r.Now);
        r.BobClimaxes();
        Assert.True(p.CravingMet);
        Assert.Equal(1, Count(r, GoalKind.CravingsSatisfied));
    }

    [Fact]
    public void RealCummySamplesSurviveSlappyResetAndNeverStack()
    {
        var r = Rig();
        r.LayersWorn = 4;
        r.Stages = new() { ["mo"] = 4 };
        r.Creampies = new() { ["ass"] = 120 };
        r.Run(1);
        r.Engine.ReportExposure(Inside, r.Now);
        r.Engine.ReportExposure(Layer, r.Now);
        Assert.Equal("pussy", Assert.Single(r.Engine.DrippingHoles));
        Assert.Equal(1, r.Engine.LayersWorn);
        r.Engine.ReportExposure(Control("reset"), r.Now);
        Assert.Empty(r.Engine.DrippingHoles);
        r.Engine.UseSlappyExposures = false;
        Assert.Equal(4, r.Engine.LayersWorn);
        Assert.Equal("ass", Assert.Single(r.Engine.DrippingHoles));
        Assert.Equal(120, r.Creampies["ass"]);
    }

    [Fact]
    public void VerifiedTickUsesFaceAndDripWeightsWithoutAFullCoatBonus()
    {
        var r = Rig();
        r.Balance.MarkedFactorCap = 5;
        foreach (var part in CummyParts.All)
            r.Engine.ReportExposure(Layer with { EventId = part, Part = part }, r.Now);
        r.Engine.ReportExposure(Layer with { Part = "" }, r.Now);
        r.Engine.ReportExposure(Inside, r.Now);
        r.Run(10);
        var weight = CummyParts.All.Count + Progression.FaceWeight + CreampieRules.HoleStages;
        Assert.Equal(1 + weight * r.Balance.XpPerLayerWorn, r.Engine.Status.Factors.Marked, 6);
    }
}
