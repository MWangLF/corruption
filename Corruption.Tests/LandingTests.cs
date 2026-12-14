using Corruption.Core;

namespace Corruption.Tests;

public class LandingTagTests
{
    private const string Hash = "0123abcd";

    [Theory]
    [InlineData("?")]
    [InlineData("-")]
    [InlineData("mo")]
    [InlineData("fr")]
    [InlineData("pussy")]
    [InlineData("ass")]
    public void RoundTrips(string spot)
    {
        var tag = new LandingTag(Hash, 12, spot);
        Assert.Equal(tag, LandingTag.Parse(tag.Format()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("L2|0123abcd|1|mo")]
    [InlineData("L1|0123abcd|1")]
    [InlineData("L1|0123abcd|1|mo|x")]
    [InlineData("L1|nothash!|1|mo")]
    [InlineData("L1|0123abcd|-1|mo")]
    [InlineData("L1|0123abcd|1|fb")]
    [InlineData("L1|0123abcd|1|elbow")]
    public void AnythingElseIsNotATag(string? text) => Assert.Null(LandingTag.Parse(text));
}

public class LandingSpotTests
{
    private static BodyTag Body(Anatomy anatomy) => BodyTag.Empty with { Flags = Anatomies.Flags(anatomy) };

    [Fact]
    public void APenisCanGoInsideAVagina()
        => Assert.Equal([CreampieAim.Pussy, CreampieAim.Ass], LandingSpots.Offered(Anatomy.Penis, false, Body(Anatomy.Vagina)).Take(2));

    [Fact]
    public void AVaginaCantGoInside()
        => Assert.DoesNotContain(LandingSpots.Offered(Anatomy.Vagina, true, Body(Anatomy.Vagina)), LandingSpots.IsHole);

    [Fact]
    public void APartnerSetToPenisHasOnlyTheAss()
    {
        var spots = LandingSpots.Offered(Anatomy.Penis, false, Body(Anatomy.Penis));
        Assert.Contains(CreampieAim.Ass, spots);
        Assert.DoesNotContain(CreampieAim.Pussy, spots);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void NotSetGoesInsideWithPenisBones(bool bones, bool inside)
        => Assert.Equal(inside, LandingSpots.Offered(Anatomy.NotSet, bones, Body(Anatomy.Vagina)).Any(LandingSpots.IsHole));

    [Fact]
    public void AloneIsEveryPartButFullBody()
    {
        var spots = LandingSpots.Offered(Anatomy.Penis, true, null);
        Assert.Equal(CummyParts.All, spots);
        Assert.DoesNotContain(CummyParts.FullBody, spots);
    }
}

public class ClimaxPickerTests
{
    private static readonly DateTime T0 = EngineRig.T0;
    private static readonly PeerRecord Bob = new() { Name = "Bob B", World = "W" };

    private static ClimaxPicker Opened()
    {
        var picker = new ClimaxPicker();
        picker.Start(T0, new LandingPick(Bob, 3, ["pussy", .. CummyParts.All], T0 + ClimaxPicker.OpenFor));
        return picker;
    }

    [Fact]
    public void APickGoesInTheTagForHalfAMinute()
    {
        var picker = Opened();
        Assert.Equal(new LandingTag(BondHashes.Of(Bob.Key), 3, "?"), picker.Tag(T0));
        Assert.NotNull(picker.Choose(T0.AddSeconds(4), "mo"));
        Assert.Null(picker.Open);
        Assert.Equal("mo", picker.Tag(T0.AddSeconds(33))!.Value.Spot);
        Assert.Null(picker.Tag(T0.AddSeconds(34)));
    }

    [Fact]
    public void OnlyWhatWasOffered()
    {
        var picker = new ClimaxPicker();
        picker.Start(T0, new LandingPick(Bob, 3, CummyParts.All, T0 + ClimaxPicker.OpenFor));
        Assert.Null(picker.Choose(T0, "pussy"));
        Assert.NotNull(picker.Open);
    }

    [Fact]
    public void NoPickLandsByItself()
    {
        var picker = Opened();
        Assert.Null(picker.Update(T0.AddSeconds(9)));
        Assert.NotNull(picker.Update(T0.AddSeconds(10)));
        Assert.Equal("-", picker.Tag(T0.AddSeconds(10))!.Value.Spot);
        Assert.Null(picker.Tag(T0.AddSeconds(40)));
    }

    [Fact]
    public void TurnedOffSaysSoAtOnce()
    {
        var picker = new ClimaxPicker();
        picker.Skip(T0, Bob, 3);
        Assert.Null(picker.Open);
        Assert.Equal("-", picker.Tag(T0)!.Value.Spot);
    }

    [Fact]
    public void AloneHasNoTag()
    {
        var picker = new ClimaxPicker();
        picker.Start(T0, new LandingPick(null, 3, CummyParts.All, T0 + ClimaxPicker.OpenFor));
        Assert.Null(picker.Tag(T0));
        Assert.NotNull(picker.Choose(T0, "ch"));
        Assert.Null(picker.Tag(T0));
    }
}

public class LandingWaitTests
{
    private static readonly DateTime T0 = EngineRig.T0;
    private static readonly PeerRecord Bob = new() { Name = "Bob B", World = "W" };
    private static readonly Landing Fallback = new(null, ["ch", "st"], false);

    private static LandingTag Tag(int count, string spot) => new("0123abcd", count, spot);

    private static IReadOnlyList<LandingDue> At(LandingWait wait, int second, LandingTag? tag) => wait.Update(T0.AddSeconds(second), _ => tag);

    private static LandingWait Waiting()
    {
        var wait = new LandingWait();
        wait.Expect(T0, Bob, 3, Fallback);
        return wait;
    }

    [Fact]
    public void AChoiceLandsWhenItArrives()
    {
        var wait = Waiting();
        Assert.Empty(At(wait, 0, Tag(3, "?")));
        Assert.Empty(At(wait, 3, Tag(3, "?")));
        Assert.Equal("mo", Assert.Single(At(wait, 4, Tag(3, "mo"))).Spot);
        Assert.Empty(At(wait, 5, Tag(3, "mo")));
    }

    [Fact]
    public void NoTagIsAnOlderClient()
    {
        var wait = Waiting();
        Assert.Empty(At(wait, 4, null));
        var due = Assert.Single(At(wait, 5, null));
        Assert.Null(due.Spot);
        Assert.Same(Fallback, due.Fallback);
    }

    [Fact]
    public void LettingItLandIsTheFallback() => Assert.Null(Assert.Single(At(Waiting(), 1, Tag(3, "-"))).Spot);

    [Fact]
    public void NoPlaceInTwentySecondsIsTheFallback()
    {
        var wait = Waiting();
        Assert.Empty(At(wait, 19, Tag(3, "?")));
        Assert.Null(Assert.Single(At(wait, 20, Tag(3, "?"))).Spot);
    }

    [Fact]
    public void AnOldClimaxsTagIsNotThisOnes()
    {
        var wait = Waiting();
        Assert.Empty(At(wait, 1, Tag(2, "mo")));
        Assert.Null(Assert.Single(At(wait, 5, Tag(2, "mo"))).Spot);
    }

    [Fact]
    public void ANewerClimaxEndsTheWait()
    {
        var wait = Waiting();
        Assert.Null(Assert.Single(At(wait, 1, Tag(4, "?"))).Spot);
    }

    [Fact]
    public void ASecondClimaxLandsTheFirstByItself()
    {
        var wait = Waiting();
        Assert.NotNull(wait.Expect(T0.AddSeconds(2), Bob, 4, Fallback));
        Assert.Equal(1, wait.Count);
        Assert.Equal("ch", Assert.Single(At(wait, 3, Tag(4, "ch"))).Spot);
    }

    [Fact]
    public void ALateChoiceIsIgnored()
    {
        var wait = Waiting();
        At(wait, 5, null);
        Assert.Empty(At(wait, 8, Tag(3, "mo")));
    }
}

/// The receiver: Bob climaxes and picks, through his landing tag.
public class LandingEngineTests
{
    private static EngineRig Rig()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon()) { BobPicks = false };
        r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        r.Save.SeenActs.Add(r.Act.Key);
        r.Save.SeenPartners.Add(r.Bob.Key);
        r.Stages = [];
        r.Blocked = [];
        r.Creampies = [];
        r.Host.Aim = ["gr", "st", "ch", "bt"];
        r.Run(11);
        return r;
    }

    private static string Me(EngineRig r) => BondHashes.Of(r.SelfKey!);

    /// Bob climaxes with his picker open, then picks after two seconds.
    private static void Picks(EngineRig r, string spot, string? hash = null)
    {
        r.BobTag = r.BobTag with { ClimaxCount = r.BobTag.ClimaxCount + 1 };
        r.BobLanding = new LandingTag(hash ?? Me(r), r.BobTag.ClimaxCount, LandingTag.Choosing);
        r.Run(2);
        Assert.Empty(r.Host.Layers);
        Assert.Empty(r.Host.Creampies);
        r.BobLanding = r.BobLanding.Value with { Spot = spot };
        r.Run(1);
    }

    [Fact]
    public void AChosenPartLandsThere()
    {
        var r = Rig();
        Picks(r, "mo");
        Assert.Equal([(r.Bob.Key, "mo")], r.Host.Layers);
    }

    [Fact]
    public void ABlockedChoiceMovesOnByTheAim()
    {
        var r = Rig();
        r.Blocked = ["ch"];
        Picks(r, "ch");
        Assert.Equal([(r.Bob.Key, "gr")], r.Host.Layers);
    }

    [Fact]
    public void AChosenHoleIsACreampieWithoutTheBones()
    {
        var r = Rig();
        Picks(r, CreampieAim.Pussy);
        Assert.Equal([(r.Bob.Key, CreampieAim.Pussy)], r.Host.Creampies);
        Assert.Empty(r.Host.Layers);
    }

    [Fact]
    public void ABlockedHoleLandsOutside()
    {
        var r = Rig();
        r.Host.CreampieOutcome = "blocked";
        Picks(r, CreampieAim.Ass);
        Assert.Equal([(r.Bob.Key, "gr")], r.Host.Layers);
    }

    [Fact]
    public void TheFaceWhileTheBonesSayInside()
    {
        var r = Rig();
        r.Host.InsideHole = CreampieAim.Pussy;
        Picks(r, "mo");
        Assert.Empty(r.Host.Creampies);
        Assert.Equal([(r.Bob.Key, "mo")], r.Host.Layers);
    }

    [Fact]
    public void ANoPussyCantBeChosenForIt()
    {
        var r = Rig();
        r.Save.Anatomy = Anatomy.Penis;
        Picks(r, CreampieAim.Pussy);
        Assert.Empty(r.Host.Creampies);
        Assert.Equal([(r.Bob.Key, "gr")], r.Host.Layers);
    }

    [Fact]
    public void CumMagnetAddsTheAimsFirstPart()
    {
        var r = Rig();
        r.Save.Wallet.Sins = 500;
        Assert.Null(r.Engine.BuyItem(ItemIds.CumMagnet));
        Assert.Null(r.Engine.UseItem(ItemIds.CumMagnet, r.Now));
        Picks(r, "mo");
        Assert.Equal(["mo", "gr"], r.Host.Layers.Select(l => l.Part));
    }

    [Fact]
    public void FullBodyStillComes()
    {
        var r = Rig();
        r.Others =
        [
            new VisiblePlayer(new PeerRecord { Name = "Carol C", World = "W" }, 2, new PoseKey(52, 0), new PresenceTag(new PoseKey(52, 0), 1, 0, 0, false), Body: BodyTag.Empty),
            new VisiblePlayer(new PeerRecord { Name = "Dan D", World = "W" }, 2, new PoseKey(53, 0), new PresenceTag(new PoseKey(53, 0), 1, 0, 0, false), Body: BodyTag.Empty),
        ];
        r.Run(1);
        for (var i = 0; i < 2; i++)
        {
            r.Others[i] = r.Others[i] with { Tag = r.Others[i].Tag with { ClimaxCount = 1 } };
            r.Run(1);
        }
        Picks(r, "mo");
        Assert.Equal([(r.Bob.Key, CummyParts.FullBody)], r.Host.Layers);
    }

    [Fact]
    public void LayeringTurnedOffLandsNothing()
    {
        var r = Rig();
        r.Engine.LayerOnPartnerClimax = false;
        Picks(r, "mo");
        Assert.Empty(r.Host.Layers);
    }

    [Fact]
    public void AnOlderClientLandsByTheAimAfterFiveSeconds()
    {
        var r = Rig();
        r.BobClimaxes();
        r.Run(4);
        Assert.Empty(r.Host.Layers);
        r.Run(1);
        Assert.Equal([(r.Bob.Key, "gr")], r.Host.Layers);
    }

    [Fact]
    public void AChoiceForSomeoneElseIsNotOurs()
    {
        var r = Rig();
        r.BobTag = r.BobTag with { ClimaxCount = r.BobTag.ClimaxCount + 1 };
        r.BobLanding = new LandingTag("ffffffff", r.BobTag.ClimaxCount, "mo");
        r.Run(6);
        Assert.Equal([(r.Bob.Key, "gr")], r.Host.Layers);
    }

    [Fact]
    public void TheFallbackIsMeasuredAtTheClimax()
    {
        var r = Rig();
        r.BobTag = r.BobTag with { ClimaxCount = r.BobTag.ClimaxCount + 1 };
        r.BobLanding = new LandingTag(Me(r), r.BobTag.ClimaxCount, LandingTag.Choosing);
        r.Run(1);
        r.Host.Aim = ["fl"];
        r.BobLanding = r.BobLanding.Value with { Spot = LandingTag.ByItself };
        r.Run(1);
        Assert.Equal([(r.Bob.Key, "gr")], r.Host.Layers);
    }

    [Fact]
    public void TheSafewordDropsAWaitingLanding()
    {
        var r = Rig();
        r.BobTag = r.BobTag with { ClimaxCount = r.BobTag.ClimaxCount + 1 };
        r.BobLanding = new LandingTag(Me(r), r.BobTag.ClimaxCount, LandingTag.Choosing);
        r.Run(1);
        r.Engine.Pause();
        r.BobLanding = r.BobLanding.Value with { Spot = "mo" };
        r.Run(30);
        Assert.Empty(r.Host.Layers);
    }
}

/// The giver: this character's own climax, and the tag it leads to.
public class PickerEngineTests
{
    private static LandingTag? Sent(EngineRig r) => r.Host.LandingTags.Count == 0 ? null : LandingTag.Parse(r.Host.LandingTags[^1]);

    private static EngineRig Climaxed(bool choose = true, bool alone = false)
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon()) { BobVisible = !alone };
        r.Act.Solo = alone;
        r.Engine.ChooseLanding = choose;
        r.Host.SelfAim = ["hr", "st"];
        r.Run(2);
        r.Save.Arousal = 99.9;
        r.Run(10);
        Assert.NotNull(r.Engine.LastOwnClimaxUtc);
        return r;
    }

    [Fact]
    public void ThePickerOpensAndTheTagSaysAChoiceIsComing()
    {
        var r = Climaxed();
        Assert.NotNull(r.Engine.Picker);
        Assert.Equal(new LandingTag(BondHashes.Of(r.Bob.Key), 1, LandingTag.Choosing), Sent(r));
    }

    [Fact]
    public void APickGoesOutThenTheTagGoes()
    {
        var r = Climaxed();
        Assert.Null(r.Engine.PickLanding(r.Now, "mo"));
        Assert.Null(r.Engine.Picker);
        r.Run(1);
        Assert.Equal("mo", Sent(r)!.Value.Spot);
        r.Run(31);
        Assert.Null(r.Host.LandingTags[^1]);
        Assert.Equal(3, r.Host.LandingTags.Count);
    }

    [Fact]
    public void NoPickLetsItLandByItself()
    {
        var r = Climaxed();
        r.Run(11);
        Assert.Null(r.Engine.Picker);
        Assert.Equal(LandingTag.ByItself, Sent(r)!.Value.Spot);
    }

    [Fact]
    public void TurnedOffTellsThePartnerAtOnce()
    {
        var r = Climaxed(choose: false);
        Assert.Null(r.Engine.Picker);
        Assert.Equal(LandingTag.ByItself, Sent(r)!.Value.Spot);
    }

    [Fact]
    public void HidingTakesTheTagDown()
    {
        var r = Climaxed();
        r.Engine.SetHidden(true);
        r.Run(1);
        Assert.Null(r.Engine.Picker);
        Assert.Null(r.Host.LandingTags[^1]);
    }

    [Fact]
    public void APenisIsOfferedInside()
    {
        var r = new EngineRig { BobBody = BodyTag.Empty with { Flags = Anatomies.Flags(Anatomy.Vagina) } };
        r.Save.Anatomy = Anatomy.Penis;
        r.Engine.ChooseLanding = true;
        r.Run(2);
        r.Save.Arousal = 99.9;
        r.Run(10);
        Assert.Contains(CreampieAim.Pussy, r.Engine.Picker!.Spots);
    }

    [Fact]
    public void AloneAPickLandsOnYou()
    {
        var r = Climaxed(alone: true);
        Assert.Empty(r.Host.Layers);
        Assert.Null(r.Host.LandingTags.LastOrDefault());
        Assert.DoesNotContain(r.Engine.Picker!.Spots, LandingSpots.IsHole);
        Assert.Null(r.Engine.PickLanding(r.Now, "ch"));
        Assert.Equal([("Alice A@W", "ch")], r.Host.Layers);
    }

    [Fact]
    public void AloneNoPickUsesYourOwnAim()
    {
        var r = Climaxed(alone: true);
        r.Run(11);
        Assert.Equal([("Alice A@W", "hr")], r.Host.Layers);
    }

    [Fact]
    public void AloneWithSelfLayeringOffThereIsNoPicker()
    {
        var r = new EngineRig { BobVisible = false };
        r.Act.Solo = true;
        r.Engine.ChooseLanding = true;
        r.Engine.LayerSelfWhenAlone = false;
        r.Run(2);
        r.Save.Arousal = 99.9;
        r.Run(10);
        Assert.Null(r.Engine.Picker);
        Assert.Empty(r.Host.Layers);
    }
}
