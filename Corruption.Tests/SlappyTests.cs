using Corruption.Core;

namespace Corruption.Tests;

/// Slappy & Grabby as a climax effect: the choice, creampies Corruption judges itself, the link's hole, the picker, the
/// heart press and the links.
public class SlappyTests
{
    /// A duo scene with Bob, Slappy available, and nothing left to earn for the first time.
    private static EngineRig Scene(string? inside = null, ClimaxEffect effect = ClimaxEffect.Slappy, int? heart = 0, bool cummy = false, Random? random = null)
    {
        var r = new EngineRig(random, new Balance().WithoutMoon()) { SlappyHeart = heart };
        r.Effect = effect;
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        r.Save.SeenActs.Add(r.Act.Key);
        r.Save.SeenPartners.Add(r.Bob.Key);
        if (cummy)
        {
            r.Stages = [];
            r.Blocked = [];
            r.Creampies = [];
        }
        r.Host.Aim = ["gr", "st", "ch", "bt"];
        r.Host.InsideHole = inside;
        r.Run(11);
        return r;
    }

    /// Bob climaxes again, once the limit on crediting him has passed.
    private static void BobClimaxesAgain(EngineRig r)
    {
        r.Run((int)r.Balance.PartnerClimaxLimitSeconds);
        r.BobClimaxes();
    }

    private static long Creampies(EngineRig r) => r.Save.Goals.Stats.GetValueOrDefault("Creampies");

    // ── The choice ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData(ClimaxEffect.Slappy, true, true, false)]
    [InlineData(ClimaxEffect.Slappy, false, false, false)]
    [InlineData(ClimaxEffect.Cummy, true, false, true)]
    [InlineData(ClimaxEffect.Cummy, false, false, true)]
    public void OnlyTheChosenIntegrationIsInUse(ClimaxEffect effect, bool slappyThere, bool slappy, bool cummy)
    {
        var r = new EngineRig { Playing = false, SlappyHeart = slappyThere ? 0 : null };
        r.Effect = effect;
        r.Run(1);
        Assert.Equal((slappy, cummy, effect == ClimaxEffect.Slappy), (r.Engine.SlappyInUse, r.Engine.CummyInUse, r.Engine.SlappyOnly));
        Assert.False(r.Engine.SlappyInUse && r.Engine.CummyInUse);
    }

    [Fact]
    public void AnUnknownChoiceCountsAsSlappy()
    {
        var engine = new EngineRig().Engine;
        engine.ClimaxEffect = (ClimaxEffect)3;
        Assert.Equal(ClimaxEffect.Slappy, engine.ClimaxEffect);
    }

    [Fact]
    public void WithBothChosenBothAreRead()
    {
        var r = new EngineRig { Effect = ClimaxEffect.Both, SlappyHeart = 0, LayersWorn = 2 };
        r.Run(2);
        Assert.True(r.Engine.SlappyInUse);
        Assert.True(r.Engine.CummyInUse);
        Assert.False(r.Engine.SlappyOnly);
        Assert.Equal(2, r.Engine.LayersWorn);

        // Slappy & Grabby missing: Cummy carries on alone.
        r.SlappyHeart = null;
        r.Run(1);
        Assert.False(r.Engine.SlappyInUse);
        Assert.True(r.Engine.CummyInUse);
    }

    [Fact]
    public void WithBothChosenSlappyPlaysTheClimax()
    {
        var r = new EngineRig { Effect = ClimaxEffect.Both, SlappyHeart = 0 };
        r.Save.Setup!.AutoClimax = false;
        r.Run(11);
        r.Save.Arousal = 100;
        var pressed = r.Host.HeartPresses;
        Assert.Null(r.Engine.TryManualClimax(r.Now));
        Assert.Equal(pressed + 1, r.Host.HeartPresses);
    }

    [Fact]
    public void WithSlappyChosenWhatCummySaysIsDropped()
    {
        var r = Scene(cummy: true);
        r.LayersWorn = 4;
        r.Stages = new() { ["mo"] = 2 };
        r.Creampies = new() { [CreampieAim.Pussy] = 60 };
        r.Run(2);
        Assert.Equal(0, r.Engine.LayersWorn);
        Assert.Empty(r.Engine.DrippingHoles);
        Assert.Equal(1.0, r.Engine.Status.Factors.Marked, 6);
    }

    [Fact]
    public void WithCummyChosenWhatSlappySaysIsDropped()
    {
        var r = Scene(effect: ClimaxEffect.Cummy, heart: SlappyRules.Dirty | SlappyRules.Filled, cummy: true);
        r.Run(2);
        Assert.False(r.Engine.IsMarked);
        Assert.Empty(r.Engine.SlappyFilledHoles);
        Assert.Equal(1.0, r.Engine.Status.Factors.Marked, 6);
    }

    [Fact]
    public void SlappyIsTheDefault() => Assert.Equal(ClimaxEffect.Slappy, new EngineRig().Engine.ClimaxEffect);

    [Fact]
    public void WithSlappyChosenAndMissingCummyDoesntStandIn()
    {
        var r = Scene(CreampieAim.Pussy, heart: null, cummy: true);
        r.BobClimaxes();
        Assert.Empty(r.Host.Creampies);
        Assert.Empty(r.Host.Layers);
        Assert.Equal(0, Creampies(r));
    }

    // ── What having used it unlocks ─────────────────────────────────────────

    [Fact]
    public void ASampleWithSlappyInUseMarksIt()
    {
        var r = new EngineRig { Playing = false };
        r.Run(1);
        Assert.False(r.Save.HadSlappy);
        r.SlappyHeart = 0;
        r.Run(1);
        Assert.True(r.Save.HadSlappy);
    }

    [Fact]
    public void SlappyThereButNotChosenDoesntMarkIt()
    {
        var r = new EngineRig { Playing = false, SlappyHeart = 0 };
        r.Effect = ClimaxEffect.Cummy;
        r.Run(1);
        Assert.False(r.Save.HadSlappy);
    }

    [Fact]
    public void CreampieGoalsAreOfferedOnceSlappyWasUsed()
    {
        var save = new CharacterSave { Setup = new ProfileSetup() };
        save.Goals.Seed = 7;
        var book = new GoalBook(save);
        for (var day = 0; day < 300; day++)
        {
            book.Roll(EngineRig.T0.AddDays(day));
            Assert.DoesNotContain(save.Goals.Daily.Concat(save.Goals.Weekly), g => g.Id is "d_creampie" or "w_creampie");
        }
        save.HadSlappy = true;
        var seen = new HashSet<string>();
        for (var day = 300; day < 1200; day++)
        {
            book.Roll(EngineRig.T0.AddDays(day));
            foreach (var goal in save.Goals.Daily.Concat(save.Goals.Weekly)) seen.Add(goal.Id);
        }
        Assert.Contains("d_creampie", seen);
        Assert.Contains("w_creampie", seen);
    }

    [Fact]
    public void ACreampieCanBeCravedOnceSlappyWasUsed()
    {
        var kinds = new HashSet<CravingKind>();
        for (var seed = 0; seed < 300; seed++)
        {
            // Slappy was in use on an earlier day: the craving is rolled before the day's first sample is read.
            var r = new EngineRig { Playing = false };
            r.Save.HadSlappy = true;
            r.Save.Goals.Seed = seed;
            PregnancyBook.Enable(r.Save.Pregnancy, true, false, 2, r.Now);
            KnownPregnancy.Conceive(r.Save.Pregnancy, r.Now, "Someone@W");
            r.Run(2);
            if (r.Save.Pregnancy.Craving is { } kind) kinds.Add(kind);
        }
        Assert.Contains(CravingKind.Creampie, kinds);
    }

    // ── The marked step ─────────────────────────────────────────────────────

    [Theory]
    [InlineData(0, 3, 1.09)]
    [InlineData(2, 3, 1.09)]
    [InlineData(5, 3, 1.15)]
    [InlineData(5, 0, 1.15)]
    public void TheStepIsAFloorOnTheStagesCounted(int worn, int floor, double factor)
        => Assert.Equal(factor, Progression.MarkedFactor(worn, new Balance(), minStages: floor), 6);

    [Fact]
    public void TheWeightedFactorHasTheSameFloor()
    {
        var b = new Balance();
        Assert.Equal(1.09, Progression.WeightedMarkedFactor(new Dictionary<string, int> { ["ch"] = 1 }, [], b, minStages: 3), 6);
        Assert.Equal(1.15, Progression.WeightedMarkedFactor(new Dictionary<string, int> { ["ch"] = 5 }, [], b, minStages: 3), 6);
    }

    [Theory]
    [InlineData(SlappyRules.Dirty)]
    [InlineData(SlappyRules.Filled)]
    public void FluidOnOrInYouGivesTheStepAndCleaningUpEndsIt(int bit)
    {
        var r = Scene(heart: bit);
        Assert.Equal(1.09, r.Engine.Status.Factors.Marked, 6);
        r.SlappyHeart = 0;
        r.Run(11);
        Assert.Equal(1.0, r.Engine.Status.Factors.Marked, 6);
    }

    [Fact]
    public void TheStepNeedsSlappyInUse()
    {
        var r = Scene(heart: SlappyRules.Dirty, effect: ClimaxEffect.Cummy);
        Assert.Equal(1.0, r.Engine.Status.Factors.Marked, 6);
    }

    [Fact]
    public void TheShippedBalanceHasTheStep() => Assert.Equal(3, new Balance().SlappyMarkedStages);

    // ── Being painted ───────────────────────────────────────────────────────

    private static long Painted(EngineRig r) => r.Save.Goals.Stats.GetValueOrDefault("LayersReceived");

    [Fact]
    public void FluidAppearingInASceneIsBeingPainted()
    {
        var r = Scene();
        r.SlappyHeart = SlappyRules.Dirty;
        r.Run(3);
        Assert.Equal(1, Painted(r));
    }

    [Fact]
    public void ASecondLoadIsOnlySeenAfterCleaningUp()
    {
        var r = Scene();
        r.SlappyHeart = SlappyRules.Dirty;
        r.Run(20);
        Assert.Equal(1, Painted(r));
        r.SlappyHeart = 0;
        r.Run(2);
        r.SlappyHeart = SlappyRules.Dirty;
        r.Run(2);
        Assert.Equal(2, Painted(r));
    }

    [Fact]
    public void FluidAlreadyThereWhenSlappyLoadsIsntCounted()
    {
        var r = Scene(heart: null);
        r.SlappyHeart = SlappyRules.Dirty;
        r.Run(3);
        Assert.Equal(0, Painted(r));
    }

    [Fact]
    public void YourOwnClimaxIsntBeingPainted()
    {
        var r = Scene();
        r.Save.Arousal = 80;
        Assert.Null(r.Engine.TryManualClimax(r.Now));
        r.SlappyHeart = SlappyRules.Dirty;
        r.Run(3);
        Assert.Equal(0, Painted(r));
    }

    [Fact]
    public void APartnersClimaxCountsEvenRightAfterYourOwn()
    {
        var r = Scene();
        r.Save.Arousal = 80;
        Assert.Null(r.Engine.TryManualClimax(r.Now));
        r.BobClimaxes();
        r.SlappyHeart = SlappyRules.Dirty;
        r.Run(3);
        Assert.Equal(1, Painted(r));
    }

    [Fact]
    public void WithCummyChosenSlappysFluidIsntBeingPainted()
    {
        var r = Scene(effect: ClimaxEffect.Cummy, cummy: true);
        r.SlappyHeart = SlappyRules.Dirty;
        r.Run(3);
        Assert.Equal(0, Painted(r));
    }

    // ── Creampies Corruption judges ─────────────────────────────────────────

    [Fact]
    public void InsideIsACreampieWithoutAskingCummy()
    {
        var r = Scene(CreampieAim.Pussy, cummy: true);
        r.BobClimaxes();
        Assert.Empty(r.Host.Creampies);
        Assert.Empty(r.Host.Layers);
        Assert.Equal(1, Creampies(r));
        Assert.Equal(0, r.Save.CreampieRefreshes);
        Assert.Contains($"{r.Bob.Name} came inside your pussy.", r.Host.Notes);
    }

    [Fact]
    public void AgainWhileStillFilledIsARefresh()
    {
        var r = Scene(CreampieAim.Ass);
        r.BobClimaxes();
        r.SlappyHeart = SlappyRules.Filled;
        BobClimaxesAgain(r);
        Assert.Equal((2, 1), (Creampies(r), r.Save.CreampieRefreshes));
    }

    [Fact]
    public void AfterPushingOutItIsAFreshCreampie()
    {
        var r = Scene(CreampieAim.Ass);
        r.BobClimaxes();
        r.SlappyHeart = SlappyRules.Filled;
        r.Run(5);
        r.SlappyHeart = 0;
        BobClimaxesAgain(r);
        Assert.Equal((2, 0), (Creampies(r), r.Save.CreampieRefreshes));
    }

    [Fact]
    public void ACreampieSlappyNeverShowedIsForgottenAfterAMinute()
    {
        var r = Scene(CreampieAim.Ass);
        r.BobClimaxes();
        Assert.Equal([CreampieAim.Ass], r.Engine.SlappyFilledHoles);
        r.Run(60);
        Assert.Empty(r.Engine.SlappyFilledHoles);
    }

    [Fact]
    public void TheOtherHoleIsItsOwnCreampie()
    {
        var r = Scene(CreampieAim.Ass);
        r.BobClimaxes();
        r.SlappyHeart = SlappyRules.Filled;
        r.Host.InsideHole = CreampieAim.Pussy;
        BobClimaxesAgain(r);
        Assert.Equal(0, r.Save.CreampieRefreshes);
        Assert.Equal(2, r.Engine.SlappyFilledHoles.Count);
    }

    [Theory]
    [InlineData(CreampieAim.Pussy)]
    [InlineData(CreampieAim.Ass)]
    public void ARefusedHoleIsNoCreampie(string hole)
    {
        var r = Scene(hole);
        r.Engine.TakePussyCreampies = hole != CreampieAim.Pussy;
        r.Engine.TakeAssCreampies = hole != CreampieAim.Ass;
        r.BobClimaxes();
        Assert.Equal(0, Creampies(r));
        Assert.Empty(r.Engine.SlappyFilledHoles);
        Assert.Empty(r.Host.Layers);
    }

    [Fact]
    public void TheChoicesDontApplyWhileCummyIsTheJudge()
    {
        var r = Scene(CreampieAim.Pussy, ClimaxEffect.Cummy, cummy: true);
        r.Engine.TakePussyCreampies = false;
        r.BobClimaxes();
        Assert.Equal([(r.Bob.Key, CreampieAim.Pussy)], r.Host.Creampies);
        Assert.Equal(1, Creampies(r));
    }

    [Fact]
    public void WithCummyAndLayeringOffThereIsNoCreampie()
    {
        var r = Scene(CreampieAim.Pussy, ClimaxEffect.Cummy, cummy: true);
        r.Engine.LayerOnPartnerClimax = false;
        r.BobClimaxes();
        Assert.Equal(0, Creampies(r));
    }

    [Fact]
    public void CummysLayeringSwitchDoesntApplyWithSlappy()
    {
        var r = Scene(CreampieAim.Pussy);
        r.Engine.LayerOnPartnerClimax = false;
        r.BobClimaxes();
        Assert.Equal(1, Creampies(r));
    }

    [Fact]
    public void AGiverWithAVaginaDoesntCreampie()
    {
        var r = Scene();
        r.BobBody = BodyTag.Empty with { Flags = Anatomies.Flags(Anatomy.Vagina) };
        r.Links = [EngineRig.Into(r.Bob, CreampieAim.Pussy)];
        r.BobClimaxes();
        Assert.Equal(0, Creampies(r));
    }

    [Fact]
    public void APussyCreampieRollsForConceptionWithoutCummy()
    {
        var r = new EngineRig(new FixedRandom(0.1)) { SlappyHeart = 0 };
        r.Save.Level = 50;
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 5, r.Now);
        r.BobBody = new BodyTag(BodyFlags.CanBreed, PregnancyStage.None, null);
        r.Host.InsideHole = CreampieAim.Pussy;
        r.Run(11);
        r.BobClimaxes();
        Assert.Empty(r.Host.Creampies);
        Assert.True(PregnancyBook.IsSecret(r.Save.Pregnancy));
    }

    [Fact]
    public void ARefusedPussyDoesntRoll()
    {
        var r = new EngineRig(new FixedRandom(0.1)) { SlappyHeart = 0 };
        r.Save.Level = 50;
        PregnancyBook.Enable(r.Save.Pregnancy, true, false, 5, r.Now);
        r.BobBody = new BodyTag(BodyFlags.CanBreed, PregnancyStage.None, null);
        r.Host.InsideHole = CreampieAim.Pussy;
        r.Engine.TakePussyCreampies = false;
        r.Run(11);
        r.BobClimaxes();
        Assert.False(PregnancyBook.IsPregnant(r.Save.Pregnancy));
    }

    // ── Nothing is layered ──────────────────────────────────────────────────

    [Fact]
    public void AnOutsideClimaxLayersNothing()
    {
        var r = Scene(cummy: true);
        r.BobClimaxes();
        Assert.Empty(r.Host.Layers);
        Assert.Empty(r.Host.Creampies);
        Assert.Equal(0, r.Save.Goals.Stats.GetValueOrDefault("LayersReceived"));
        Assert.Contains($"{r.Bob.Name} climaxed.", r.Host.Notes);
    }

    [Fact]
    public void CumMagnetIsKept()
    {
        var r = Scene(CreampieAim.Pussy, cummy: true);
        r.Save.Wallet.Sins = 500;
        Assert.Null(r.Engine.BuyItem(ItemIds.CumMagnet));
        Assert.Null(r.Engine.UseItem(ItemIds.CumMagnet, r.Now));
        var uses = r.Save.Effects[ItemIds.CumMagnet].UsesLeft;
        r.BobClimaxes();
        Assert.Empty(r.Host.Layers);
        Assert.Equal(uses, r.Save.Effects[ItemIds.CumMagnet].UsesLeft);
        Assert.Equal(1, Creampies(r));
    }

    [Fact]
    public void AClimaxAloneLayersNothing()
    {
        var r = new EngineRig { BobVisible = false, SlappyHeart = 0 };
        r.Act.Solo = true;
        r.Host.SelfAim = ["hl", "st"];
        r.Run(2);
        r.Save.Arousal = 99.9;
        r.Run(10);
        Assert.Contains("You climaxed.", r.Host.Notes);
        Assert.Empty(r.Host.Layers);
    }

    [Fact]
    public void AGroupsThirdClimaxIsNotFullBody()
    {
        var r = Scene(cummy: true);
        var pose = new PoseKey(52, 0);
        r.Others =
        [
            new VisiblePlayer(new PeerRecord { Name = "Carol C", World = "W" }, 2, pose, new PresenceTag(pose, 1, 0, 0, false), Body: BodyTag.Empty),
            new VisiblePlayer(new PeerRecord { Name = "Dan D", World = "W" }, 2, pose, new PresenceTag(pose, 1, 0, 0, false), Body: BodyTag.Empty),
        ];
        r.Run(2);
        for (var i = 0; i < 2; i++)
        {
            r.Others[i] = r.Others[i] with { Tag = r.Others[i].Tag with { ClimaxCount = 1 } };
            r.Run(1);
        }
        r.BobClimaxes();
        Assert.Empty(r.Host.Layers);
        Assert.DoesNotContain("You were drenched head to toe.", r.Host.Notes);
    }

    [Fact]
    public void WithCummyChosenCummyLayers()
    {
        var r = Scene(effect: ClimaxEffect.Cummy, cummy: true);
        r.BobClimaxes();
        Assert.Equal([(r.Bob.Key, "gr")], r.Host.Layers);
    }

    // ── The hole from a link ────────────────────────────────────────────────

    [Fact]
    public void ALinkDecidesTheHoleWithoutTheBones()
    {
        var r = Scene();
        r.Links = [EngineRig.Into(r.Bob, CreampieAim.Ass)];
        r.BobClimaxes();
        Assert.Contains($"{r.Bob.Name} came inside your ass.", r.Host.Notes);
    }

    [Fact]
    public void ALinkComesBeforeTheBones()
    {
        var r = Scene(CreampieAim.Pussy);
        r.Links = [EngineRig.Into(r.Bob, CreampieAim.Ass)];
        r.BobClimaxes();
        Assert.Equal([CreampieAim.Ass], r.Engine.SlappyFilledHoles);
    }

    [Fact]
    public void WithoutALinkTheBonesDecide()
    {
        var r = Scene(CreampieAim.Pussy);
        r.BobClimaxes();
        Assert.Equal([CreampieAim.Pussy], r.Engine.SlappyFilledHoles);
    }

    [Fact]
    public void AChosenPartComesBeforeALink()
    {
        var r = Scene();
        r.Links = [EngineRig.Into(r.Bob, CreampieAim.Pussy)];
        r.BobPicks = false;
        r.BobTag = r.BobTag with { ClimaxCount = r.BobTag.ClimaxCount + 1 };
        r.BobLanding = new LandingTag(BondHashes.Of(r.SelfKey!), r.BobTag.ClimaxCount, "mo");
        r.Run(1);
        Assert.Equal(0, Creampies(r));
    }

    [Fact]
    public void ALinkIsntReadWhileSlappyIsntInUse()
    {
        var r = Scene(effect: ClimaxEffect.Cummy, cummy: true);
        r.Links = [EngineRig.Into(r.Bob, CreampieAim.Ass)];
        r.BobClimaxes();
        Assert.Empty(r.Host.Creampies);
    }

    // ── The picker ──────────────────────────────────────────────────────────

    private static EngineRig Picking(Anatomy own, bool alone = false)
    {
        var r = new EngineRig { BobBody = BodyTag.Empty with { Flags = Anatomies.Flags(Anatomy.Vagina) }, SlappyHeart = 0, BobVisible = !alone };
        r.Act.Solo = alone;
        r.Save.Anatomy = own;
        r.Engine.ChooseLanding = true;
        r.Run(2);
        r.Save.Arousal = 99.9;
        r.Run(10);
        Assert.Contains("You climaxed.", r.Host.Notes);
        return r;
    }

    [Fact]
    public void APenisIsOfferedOnlyInside()
        => Assert.Equal([CreampieAim.Pussy, CreampieAim.Ass], Picking(Anatomy.Penis).Engine.Picker!.Spots);

    [Fact]
    public void AVaginaGetsNoPickerAndThePartnerIsToldItLandsByItself()
    {
        var r = Picking(Anatomy.Vagina);
        Assert.Null(r.Engine.Picker);
        Assert.Equal(LandingTag.ByItself, LandingTag.Parse(r.Host.LandingTags[^1])!.Value.Spot);
    }

    [Fact]
    public void AloneThereIsNoPicker() => Assert.Null(Picking(Anatomy.Penis, alone: true).Engine.Picker);

    // ── Pressing the heart ──────────────────────────────────────────────────

    [Fact]
    public void TheHeartIsPressedOncePerClimax()
    {
        var r = Scene();
        r.Save.Arousal = 80;
        Assert.Null(r.Engine.TryManualClimax(r.Now));
        Assert.Equal(1, r.Host.HeartPresses);
        r.Run(5);
        Assert.Equal(1, r.Host.HeartPresses);
    }

    [Theory]
    [InlineData(ClimaxEffect.Cummy, 0)]
    [InlineData(ClimaxEffect.Slappy, null)]
    public void TheHeartIsntPressedWhileSlappyIsntInUse(ClimaxEffect effect, int? heart)
    {
        var r = Scene(effect: effect, heart: heart);
        r.Save.Arousal = 80;
        Assert.Null(r.Engine.TryManualClimax(r.Now));
        Assert.Equal(0, r.Host.HeartPresses);
    }

    [Fact]
    public void TheClimaxPaysTheSameWithOrWithoutSlappy()
    {
        double Paid(int? heart)
        {
            var r = Scene(heart: heart);
            r.Save.Arousal = 80;
            var before = r.Save.Xp;
            Assert.Null(r.Engine.TryManualClimax(r.Now));
            return r.Save.Xp - before;
        }
        Assert.Equal(Paid(null), Paid(0));
    }

    [Fact]
    public void NoClimaxAndNoPressAfterTheSafeword()
    {
        var r = Scene();
        r.Save.Arousal = 80;
        r.Engine.Pause();
        Assert.NotNull(r.Engine.TryManualClimax(r.Now));
        Assert.Equal(0, r.Host.HeartPresses);
    }

    // ── Links ───────────────────────────────────────────────────────────────

    private static EngineRig Linking(string? onto = CreampieAim.Pussy, Action<EngineRig>? setup = null)
    {
        var r = new EngineRig { SlappyHeart = 0 };
        r.Host.InsideOntoHole = onto;
        setup?.Invoke(r);
        r.Run(5);
        return r;
    }

    [Fact]
    public void TheGiverAsksOncePerPartnerAndHole()
    {
        var r = Linking();
        Assert.Equal([(r.Bob.Key, CreampieAim.Pussy)], r.Host.LinksAsked);
    }

    [Fact]
    public void ARefusalIsntAskedAgainInThatScene()
    {
        var r = Linking(setup: r => r.Host.LinkAnswer = "They aren't a pair of yours.");
        r.Run(30);
        Assert.Single(r.Host.LinksAsked);
        Assert.Empty(r.Host.LinksEnded);
    }

    [Fact]
    public void TheReceiverNeverAsks() => Assert.Empty(Linking(onto: null).Host.LinksAsked);

    [Fact]
    public void NoLinksWithTheSettingOff() => Assert.Empty(Linking(setup: r => r.Engine.StartSlappyLinks = false).Host.LinksAsked);

    [Fact]
    public void NoLinksWhileSlappyIsntInUse() => Assert.Empty(Linking(setup: r => r.Effect = ClimaxEffect.Cummy).Host.LinksAsked);

    [Fact]
    public void NoLinkWithAnExcludedPlayer() => Assert.Empty(Linking(setup: r => r.Host.ExcludedPlayers.Add(r.Bob.Key)).Host.LinksAsked);

    [Fact]
    public void MovingToTheOtherHoleEndsTheLinkAndAsksForTheNewOne()
    {
        var r = Linking();
        r.Host.InsideOntoHole = CreampieAim.Ass;
        r.Run(2);
        Assert.Equal([(r.Bob.Key, CreampieAim.Pussy)], r.Host.LinksEnded);
        Assert.Equal([(r.Bob.Key, CreampieAim.Pussy), (r.Bob.Key, CreampieAim.Ass)], r.Host.LinksAsked);
    }

    [Fact]
    public void ALinkThatWasGoingCanBeAskedForAgainAfterMovingBack()
    {
        var r = Linking();
        r.Host.InsideOntoHole = CreampieAim.Ass;
        r.Run(2);
        r.Host.InsideOntoHole = CreampieAim.Pussy;
        r.Run(2);
        Assert.Equal(3, r.Host.LinksAsked.Count);
    }

    [Fact]
    public void PullingOutBetweenThrustsEndsNothing()
    {
        var r = Linking();
        r.Host.InsideOntoHole = null;
        r.Run(5);
        Assert.Empty(r.Host.LinksEnded);
    }

    [Fact]
    public void TheSceneEndingEndsTheLink()
    {
        var r = Linking();
        r.Playing = false;
        r.Run((int)r.Balance.SceneEndSeconds + 2);
        Assert.Equal([(r.Bob.Key, CreampieAim.Pussy)], r.Host.LinksEnded);
    }

    [Fact]
    public void TheSafewordEndsTheLinkAtOnce()
    {
        var r = Linking();
        r.Engine.Pause();
        Assert.Equal([(r.Bob.Key, CreampieAim.Pussy)], r.Host.LinksEnded);
        r.Run(5);
        Assert.Single(r.Host.LinksAsked);
    }

    [Fact]
    public void ALinkThePlayerStartedByHandIsNeverEnded()
    {
        var r = Linking(setup: r => r.Host.LinkAnswer = null);
        r.Playing = false;
        r.Run((int)r.Balance.SceneEndSeconds + 2);
        r.Engine.Pause();
        Assert.Empty(r.Host.LinksEnded);
    }
}
