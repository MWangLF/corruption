using System.Numerics;
using Corruption.Core;

namespace Corruption.Tests;

/// Helpers for scenes with more people than a pair.
public static class Crowd
{
    public static readonly PoseKey Pose = new(51, 0);

    public static VisiblePlayer Player(string name, double distance, bool inAct = true, int climaxes = 0, bool paused = false,
        bool onStage = false, Vector3? position = null)
        => new(new PeerRecord { Name = name, World = "W" }, distance, inAct ? Pose : null,
            new PresenceTag(inAct ? Pose : null, 1, 0, climaxes, paused), OnStage: onStage, Position: position);

    /// The same player, having climaxed once more.
    public static VisiblePlayer Climaxed(this VisiblePlayer p) => p with { Tag = p.Tag with { ClimaxCount = p.Tag.ClimaxCount + 1 } };

    /// Shipped numbers, nothing left to unlock, and a level high enough that nothing levels up mid-test.
    public static EngineRig Rig()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Save.SeenPartners.Add(r.Bob.Key);
        r.Save.SeenActs.Add(r.Act.Key);
        r.Save.Level = 40;
        foreach (var achievement in GoalCatalog.Achievements) r.Save.Goals.Achievements.Add(achievement.Id);
        return r;
    }

    public static double Total(EngineRig r)
    {
        var xp = r.Save.Xp;
        for (var level = 1; level < r.Save.Level; level++) xp += Progression.XpToNext(level, r.Balance);
        return xp;
    }

    public static long Stat(EngineRig r, GoalKind kind) => r.Save.Goals.Stats.GetValueOrDefault(kind.ToString());
}

public class GroupCheckTests
{
    private static readonly Balance B = new();
    private static readonly PresenceTag InAct = new(Crowd.Pose, 1, 0, 0, false);

    [Fact]
    public void BesideTheLocalCharacterOrThePartner()
    {
        Assert.True(GroupCheck.IsParticipant(InAct, 2, null, B));
        Assert.True(GroupCheck.IsParticipant(InAct, 5, 2, B));
        Assert.False(GroupCheck.IsParticipant(InAct, 5, 5, B));
        Assert.False(GroupCheck.IsParticipant(InAct, 5, null, B));
    }

    [Fact]
    public void OnlyInAnActAndNotPaused()
    {
        Assert.False(GroupCheck.IsParticipant(InAct with { Pose = null }, 1, 1, B));
        Assert.False(GroupCheck.IsParticipant(InAct with { Paused = true }, 1, 1, B));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 1.15)]
    [InlineData(4, 1.3)]
    [InlineData(5, 1.45)]
    [InlineData(7, 1.45)]
    public void EachBeyondThePairAddsUpToTheCap(int participants, double factor)
        => Assert.Equal(factor, GroupCheck.Factor(participants, B), 9);
}

public class GroupSceneTests
{
    [Fact]
    public void AThirdInAnActMakesAGroupAndThePartnerStays()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 2)];
        r.Run(11);
        Assert.Equal(3, r.Engine.GroupSize);
        Assert.True(r.Engine.IsGroupScene);
        Assert.Equal(r.Bob.Key, r.Engine.Status.Partner!.Key);
        Assert.True(r.Engine.IsParticipant("Carol C", "W"));
        Assert.False(r.Engine.IsParticipant("Bob B", "W"));
        Assert.Equal(1.15, r.Engine.Status.Factors.Group, 9);
    }

    [Fact]
    public void BesideThePartnerCountsToo()
    {
        var r = Crowd.Rig();
        r.BobVisible = false;
        var bob = new VisiblePlayer(r.Bob, 1, EngineRig.BobPose, r.BobTag, Body: BodyTag.Empty, Position: new Vector3(1, 0, 0));
        r.Others = [bob, Crowd.Player("Carol C", 3.5, position: new Vector3(3.5f, 0, 0))];
        r.Run(3);
        Assert.Equal(3, r.Engine.GroupSize);
    }

    [Theory]
    [InlineData(false, false, 2.0)]
    [InlineData(true, true, 2.0)]
    [InlineData(true, false, 6.0)]
    public void StandingByPausedOrFarIsNoParticipant(bool inAct, bool paused, double distance)
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", distance, inAct, paused: paused)];
        r.Run(11);
        Assert.Equal(2, r.Engine.GroupSize);
        Assert.False(r.Engine.IsGroupScene);
        Assert.Equal(1, r.Engine.Status.Factors.Group);
        Assert.Equal(0, r.Save.PeakGroup);
    }

    [Fact]
    public void BackToTwoWhenTheyLeave()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 2)];
        r.Run(5);
        Assert.True(r.Engine.IsGroupScene);
        r.Others = [];
        r.Run(1);
        Assert.False(r.Engine.IsGroupScene);
        Assert.False(r.Engine.IsParticipant("Carol C", "W"));
    }

    [Fact]
    public void ASoloSceneNeverGroups()
    {
        var r = Crowd.Rig();
        r.BobVisible = false;
        r.Act.Solo = true;
        r.Others = [Crowd.Player("Carol C", 10), Crowd.Player("Dave D", 11)];
        r.Run(11);
        Assert.True(r.Engine.IsSolo);
        Assert.Equal(0, r.Engine.GroupSize);
        Assert.Equal(1, r.Engine.Status.Factors.Group);
    }

    [Fact]
    public void FourPayOnePointThreeTimesATickAndArousalIsUnchanged()
    {
        var pair = Crowd.Rig();
        pair.Run(11);
        var four = Crowd.Rig();
        four.Others = [Crowd.Player("Carol C", 2), Crowd.Player("Dave D", 2.5)];
        four.Run(11);
        Assert.Equal(pair.Engine.Status.LastTickXp * 1.3, four.Engine.Status.LastTickXp, 6);
        Assert.Equal(pair.Save.Arousal, four.Save.Arousal, 9);
    }

    [Fact]
    public void AParticipantsClimaxPaysHalfAndNothingLands()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 2)];
        r.Run(11);
        var before = Crowd.Total(r);
        r.Others = [r.Others[0].Climaxed()];
        r.Run(1);
        Assert.Equal(15, Crowd.Total(r) - before, 6);
        Assert.Contains("Carol C climaxed beside you.", r.Host.Notes);
        Assert.DoesNotContain("Carol C climaxed.", r.Host.Notes);
        Assert.Empty(r.Host.Layers);
        Assert.Equal(0, Crowd.Stat(r, GoalKind.PartnerClimaxes));
        Assert.Equal(1, r.Save.GroupClimaxes);
        Assert.Equal(0, r.Save.Pregnancy.Conceptions);
    }

    [Fact]
    public void ThePartnersClimaxIsStillAPartners()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 2)];
        r.Run(11);
        var before = Crowd.Total(r);
        r.BobTag = r.BobTag with { ClimaxCount = 1 };
        r.Run(1);
        Assert.Equal(30, Crowd.Total(r) - before, 6);
        Assert.Contains("Bob B climaxed.", r.Host.Notes);
        Assert.Equal(1, Crowd.Stat(r, GoalKind.PartnerClimaxes));
        Assert.Equal(0, r.Save.GroupClimaxes);
    }

    [Fact]
    public void SomeoneJustSeenIsNotCredited()
    {
        var r = Crowd.Rig();
        r.Run(11);
        r.Others = [Crowd.Player("Carol C", 2, climaxes: 7)];
        r.Run(3);
        Assert.Equal(0, r.Save.GroupClimaxes);
    }

    [Fact]
    public void OnePerParticipantAMinute()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 2)];
        r.Run(11);
        r.Others = [r.Others[0].Climaxed()];
        r.Run(5);
        r.Others = [r.Others[0].Climaxed()];
        r.Run(5);
        Assert.Equal(1, r.Save.GroupClimaxes);
        r.Run(60);
        r.Others = [r.Others[0].Climaxed()];
        r.Run(1);
        Assert.Equal(2, r.Save.GroupClimaxes);
    }

    [Fact]
    public void FourAtMostInAMinute()
    {
        var r = Crowd.Rig();
        r.Others = Enumerable.Range(0, 6).Select(i => Crowd.Player($"Extra {i}", 2 + i * 0.1)).ToList();
        r.Run(11);
        Assert.Equal(8, r.Engine.GroupSize);
        Assert.Equal(1.45, r.Engine.Status.Factors.Group, 9);
        r.Others = r.Others.Select(p => p.Climaxed()).ToList();
        r.Run(1);
        Assert.Equal(4, r.Save.GroupClimaxes);
    }

    [Fact]
    public void PausedCreditsNothing()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 2)];
        r.Run(11);
        r.Engine.Pause();
        r.Others = [r.Others[0].Climaxed()];
        r.Run(1);
        Assert.Equal(0, r.Save.GroupClimaxes);
    }

    [Fact]
    public void TheRecordsAndTheSummary()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 2), Crowd.Player("Dave D", 2.5)];
        r.Run(60);
        r.Others = [r.Others[0].Climaxed(), r.Others[1]];
        r.Run(60);
        Assert.Equal(4, r.Save.PeakGroup);
        // Goals count by the tick, and the twelfth lands a second later.
        Assert.Equal(110, Crowd.Stat(r, GoalKind.GroupSeconds));
        r.Playing = false;
        r.Run(40);
        var summary = r.Save.LastScene!;
        Assert.Equal(4, summary.PeakGroup);
        Assert.Equal(120, summary.GroupSeconds);
        Assert.Equal(1, summary.GroupClimaxes);
        var lines = SceneSummaries.Lines(summary);
        Assert.Contains("A group of 4 for 2:00", lines);
        Assert.Contains(lines, l => l.Contains("1 climax beside you"));
    }

    [Fact]
    public void APairsSummarySaysNothingOfGroups()
    {
        var lines = SceneSummaries.Lines(new SceneSummary { VerifiedSeconds = 120, Partners = ["Bob B@W"] });
        Assert.DoesNotContain(lines, l => l.Contains("group", StringComparison.OrdinalIgnoreCase));
    }
}

public class SharedMomentTests
{
    private static readonly DateTime T = EngineRig.T0;

    [Fact]
    public void ThreeTogether()
    {
        var moment = new SharedMoment();
        moment.NoteRise("Bob B@W", T.AddSeconds(-5));
        moment.OwnClimax(T);
        moment.NoteRise("Carol C@W", T.AddSeconds(12));
        Assert.Null(moment.Settle(T.AddSeconds(19), 20));
        Assert.Equal(2, moment.Settle(T.AddSeconds(20), 20));
        Assert.Null(moment.Settle(T.AddSeconds(21), 20));
    }

    [Fact]
    public void TooEarlyOrTooLateDoesNotCount()
    {
        var moment = new SharedMoment();
        moment.NoteRise("Early E@W", T.AddSeconds(-30));
        moment.NoteRise("Bob B@W", T);
        moment.OwnClimax(T);
        moment.NoteRise("Late L@W", T.AddSeconds(40));
        Assert.Equal(1, moment.Settle(T.AddSeconds(41), 20));
    }

    [Fact]
    public void OnePlayerCountsOnce()
    {
        var moment = new SharedMoment();
        moment.OwnClimax(T);
        moment.NoteRise("Bob B@W", T.AddSeconds(1));
        moment.NoteRise("Bob B@W", T.AddSeconds(15));
        Assert.Equal(1, moment.Settle(T.AddSeconds(20), 20));
    }

    /// By hand, at the top, with people around who aren't in the scene.
    private static EngineRig Rig(int around)
    {
        var r = Crowd.Rig();
        r.Save.Setup!.AutoClimax = false;
        r.Save.Arousal = 100;
        r.Others = Enumerable.Range(0, around).Select(i => Crowd.Player($"Near {i}", 10, inAct: false)).ToList();
        r.Run(11);
        return r;
    }

    /// The local climax, with Bob and everyone around climaxing a few seconds later.
    private static void Together(EngineRig r, bool bob = true)
    {
        r.Save.Arousal = 100;
        Assert.Null(r.Engine.TryManualClimax(r.Now));
        r.Run(3);
        if (bob) r.BobTag = r.BobTag with { ClimaxCount = r.BobTag.ClimaxCount + 1 };
        r.Others = r.Others.Select(p => p.Climaxed()).ToList();
        r.Run(25);
    }

    [Fact]
    public void ThePartnerAndOneMoreMakeAMoment()
    {
        var r = Rig(1);
        var sins = r.Save.Wallet.Sins;
        Together(r);
        Assert.Equal(1, r.Save.SharedMoments);
        Assert.Equal(2, r.Save.PeakShared);
        Assert.Contains("You shared a moment with 2 others. +10 Sins.", r.Host.Notes);
        Assert.True(r.Save.Wallet.Sins - sins >= 10);
    }

    [Theory]
    [InlineData(1, 30)]
    [InlineData(3, 60)]
    [InlineData(5, 60)]
    public void ItPaysForEachOtherUpToFour(int around, double xp)
    {
        var paid = Rig(around);
        Together(paid);
        var unpaid = Rig(around);
        unpaid.Balance.SharedMomentXp = 0;
        Together(unpaid);
        Assert.Equal(xp, Crowd.Total(paid) - Crowd.Total(unpaid), 6);
        Assert.Equal(around + 1, paid.Save.PeakShared);
    }

    [Fact]
    public void OnlyThePartnerIsNoMoment()
    {
        var r = Rig(0);
        Together(r);
        Assert.Equal(0, r.Save.SharedMoments);
        Assert.DoesNotContain(r.Host.Notes, n => n.StartsWith("You shared a moment"));
    }

    [Fact]
    public void SomeoneJustSeenIsNotARise()
    {
        var r = Rig(0);
        r.Save.Arousal = 100;
        Assert.Null(r.Engine.TryManualClimax(r.Now));
        r.BobTag = r.BobTag with { ClimaxCount = 1 };
        r.Others = [Crowd.Player("New N", 10, inAct: false, climaxes: 9)];
        r.Run(25);
        Assert.Equal(0, r.Save.SharedMoments);
    }

    [Fact]
    public void FartherThanFifteenYalmsDoesNotCount()
    {
        var r = Crowd.Rig();
        r.Save.Setup!.AutoClimax = false;
        r.Others = [Crowd.Player("Far F", 20, inAct: false)];
        r.Run(11);
        Together(r);
        Assert.Equal(0, r.Save.SharedMoments);
    }

    [Fact]
    public void ASoloClimaxStartsNone()
    {
        var r = Crowd.Rig();
        r.Save.Setup!.AutoClimax = false;
        r.BobVisible = false;
        r.Act.Solo = true;
        r.Others = [Crowd.Player("Near 0", 10, inAct: false), Crowd.Player("Near 1", 11, inAct: false)];
        r.Run(11);
        Together(r, bob: false);
        Assert.Equal(0, r.Save.SharedMoments);
    }

    [Fact]
    public void AgainWithinFifteenMinutesIsCountedAndPaysNothing()
    {
        var r = Rig(1);
        Together(r);
        r.Run(120);
        var before = r.Host.Notes.Count;
        Together(r);
        Assert.Equal(2, r.Save.SharedMoments);
        Assert.Contains("You shared a moment with 2 others.", r.Host.Notes.Skip(before));
        Assert.Single(r.Host.Notes, n => n.StartsWith("You shared a moment") && n.Contains("Sins"));

        r.Run(15 * 60);
        Together(r);
        Assert.Equal(3, r.Save.SharedMoments);
        Assert.Equal(2, r.Host.Notes.Count(n => n.StartsWith("You shared a moment") && n.Contains("Sins")));
    }

    [Fact]
    public void PausedItIsCountedAndPaysNothing()
    {
        var r = Rig(1);
        r.Save.Arousal = 100;
        Assert.Null(r.Engine.TryManualClimax(r.Now));
        r.Run(3);
        r.BobTag = r.BobTag with { ClimaxCount = 1 };
        r.Others = r.Others.Select(p => p.Climaxed()).ToList();
        r.Run(2);
        r.Engine.Pause();
        r.Run(25);
        Assert.Equal(1, r.Save.SharedMoments);
        Assert.Contains("You shared a moment with 2 others.", r.Host.Notes);
    }

    [Fact]
    public void TheSummaryListsIt()
    {
        var r = Rig(1);
        Together(r);
        r.Playing = false;
        r.Run(40);
        Assert.Equal(1, r.Save.LastScene!.SharedMoments);
        Assert.Contains(SceneSummaries.Lines(r.Save.LastScene), l => l.Contains("1 shared moment"));
    }
}

public class StageTests
{
    [Fact]
    public void TheTagIsItsOwnWholeMessage()
    {
        Assert.True(StageTag.Parse("S1"));
        Assert.False(StageTag.Parse(null));
        Assert.False(StageTag.Parse(""));
        Assert.False(StageTag.Parse("S2"));
        Assert.False(StageTag.Parse("S1|x"));
    }

    [Fact]
    public void OnAndOff()
    {
        var r = Crowd.Rig();
        r.Run(1);
        Assert.False(r.Engine.OnStage);
        Assert.Empty(r.Host.StageTags);
        Assert.StartsWith("You're on stage", r.Engine.ToggleStage());
        r.Run(2);
        Assert.True(r.Engine.OnStage);
        Assert.Equal(["S1"], r.Host.StageTags);
        Assert.True(r.Engine.OwnPlate.OnStage);
        Assert.Equal("You've left the stage.", r.Engine.ToggleStage());
        r.Run(2);
        Assert.Equal(["S1", null], r.Host.StageTags);
        Assert.False(r.Engine.OwnPlate.OnStage);
    }

    [Fact]
    public void PausingLeavesTheStage()
    {
        var r = Crowd.Rig();
        r.Engine.ToggleStage();
        r.Run(2);
        r.Engine.Pause();
        Assert.False(r.Engine.OnStage);
        r.Run(1);
        Assert.Null(r.Host.StageTags[^1]);
        Assert.StartsWith("You're paused", r.Engine.ToggleStage());
        Assert.False(r.Engine.OnStage);
    }

    [Fact]
    public void HidingLeavesTheStage()
    {
        var r = Crowd.Rig();
        r.Engine.ToggleStage();
        r.Run(2);
        r.Engine.SetHidden(true);
        Assert.False(r.Engine.OnStage);
        r.Run(1);
        Assert.Null(r.Host.StageTags[^1]);
        Assert.StartsWith("You're hidden", r.Engine.ToggleStage());
    }

    [Fact]
    public void ANewSessionStartsOffStage()
    {
        var r = Crowd.Rig();
        r.Engine.ToggleStage();
        r.Run(2);
        Assert.False(new SceneEngine(r.Save, r.Balance, r.Host).OnStage);
    }

    [Fact]
    public void ItChangesNothingAboutThePerformersOwnScene()
    {
        var plain = Crowd.Rig();
        plain.Run(60);
        var staged = Crowd.Rig();
        staged.Engine.ToggleStage();
        staged.Run(60);
        Assert.Equal(Crowd.Total(plain), Crowd.Total(staged), 6);
        Assert.Equal(plain.Save.Arousal, staged.Save.Arousal, 9);
    }

    [Fact]
    public void ATagThatCouldNotBeWrittenIsTriedAgain()
    {
        var r = Crowd.Rig();
        r.Host.TagsWork = false;
        r.Engine.ToggleStage();
        r.Run(2);
        r.Host.TagsWork = true;
        r.Run(1);
        Assert.Equal(["S1"], r.Host.StageTags);
    }

    [Fact]
    public void ThePlateCarriesTheMarkerOnlyInItsText()
    {
        var values = new PlateValues(30, 70, OnStage: true);
        Assert.Equal("Lv 30 · On stage", PlateComposer.Compose("Lv {level}", values).Text);
        Assert.Equal("On stage", PlateComposer.Compose("", values).Text);
        Assert.Equal("Lv 30", PlateComposer.Compose("Lv {level}", values with { OnStage = false }).Text);
        Assert.Null(PlateComposer.TitleOnly(values));
        Assert.Equal("", PlateComposer.TitleOnly(values with { TitleId = "lv_10" })!.Text);
    }

    [Fact]
    public void ANearbyPerformersPlateSaysSo()
    {
        var r = Crowd.Rig();
        r.Others = [Crowd.Player("Carol C", 10, onStage: true)];
        r.Run(1);
        Assert.True(r.Engine.PlateOf(r.Others[0].Player)!.Value.OnStage);
        Assert.False(r.Engine.PlateOf(r.Bob)!.Value.OnStage);
        r.Others = [Crowd.Player("Carol C", 10)];
        r.Run(1);
        Assert.False(r.Engine.PlateOf(r.Others[0].Player)!.Value.OnStage);
    }
}

public class AudienceTests
{
    private static readonly Balance B = new();

    /// Not in a scene, watching Carol on stage.
    private static EngineRig Watching(bool onStage = true, bool inAct = true, bool paused = false)
    {
        var r = Crowd.Rig();
        r.Save.Level = 1;
        r.Playing = false;
        r.BobVisible = false;
        r.Others = [Crowd.Player("Carol C", 12, inAct, paused: paused, onStage: onStage)];
        r.Performer = r.Others[0].Player;
        // The first second pays the daily check-in, which isn't the audience's.
        r.Run(1);
        r.Save.AudienceSecondsToday = 0;
        r.Save.AudienceSeconds = 0;
        return r;
    }

    [Fact]
    public void TargetingFromFarOrFacingFromClose()
    {
        var performer = new Vector3(0, 0, 12);
        Assert.True(AudienceCheck.IsWatching(Vector3.Zero, MathF.PI, true, performer, B));
        Assert.False(AudienceCheck.IsWatching(Vector3.Zero, 0, true, new Vector3(0, 0, 16), B));
        // Six yalms away: facing it counts, back turned doesn't.
        Assert.True(AudienceCheck.IsWatching(Vector3.Zero, 0, false, new Vector3(0, 0, 6), B));
        Assert.False(AudienceCheck.IsWatching(Vector3.Zero, MathF.PI, false, new Vector3(0, 0, 6), B));
        Assert.False(AudienceCheck.IsWatching(Vector3.Zero, 0, false, performer, B));
    }

    [Fact]
    public void PerformingNeedsTheStageAndAnAct()
    {
        var tag = new PresenceTag(Crowd.Pose, 1, 0, 0, false);
        Assert.True(AudienceCheck.IsPerforming(true, tag));
        Assert.False(AudienceCheck.IsPerforming(false, tag));
        Assert.False(AudienceCheck.IsPerforming(true, tag with { Pose = null }));
        Assert.False(AudienceCheck.IsPerforming(true, tag with { Paused = true }));
    }

    [Fact]
    public void ATickPaysAQuarterAndHalfTheArousal()
    {
        var r = Watching();
        var before = Crowd.Total(r);
        r.Run(10);
        Assert.Equal("Carol C", r.Engine.Audience!.Value.Performer.Name);
        Assert.Equal(1.5, Crowd.Total(r) - before, 6);
        Assert.Equal(0.75, r.Save.Arousal, 6);
        Assert.Equal(10, r.Save.AudienceSeconds);
        Assert.Equal(30 * 60 - 10, r.Engine.Audience!.Value.SecondsLeft);
    }

    [Fact]
    public void ItIsNoSceneTimeAndPaysNoSins()
    {
        var r = Watching();
        var sins = r.Save.Wallet.Sins;
        r.Run(120);
        Assert.Equal(0, Crowd.Stat(r, GoalKind.SceneSeconds));
        Assert.Equal(sins, r.Save.Wallet.Sins);
        Assert.Equal(SceneState.Idle, r.Engine.Status.State);
        Assert.Null(r.Save.LastScene);
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void OnlyAPerformerWhoIsPerforming(bool onStage, bool inAct, bool paused)
    {
        var r = Watching(onStage, inAct, paused);
        var before = Crowd.Total(r);
        r.Run(30);
        Assert.Null(r.Engine.Audience);
        Assert.Equal(before, Crowd.Total(r));
        Assert.Equal(0, r.Save.AudienceSeconds);
    }

    [Fact]
    public void NotWatchingIsNotInTheAudience()
    {
        var r = Watching();
        r.Performer = null;
        r.Run(30);
        Assert.Null(r.Engine.Audience);
        Assert.Equal(0, r.Save.AudienceSeconds);
    }

    [Fact]
    public void BusyWithAnOwnSceneIsNotInTheAudience()
    {
        var r = Watching();
        r.Playing = true;
        r.BobVisible = true;
        r.Run(30);
        Assert.True(r.Engine.IsVerified);
        Assert.Null(r.Engine.Audience);
        Assert.Equal(0, r.Save.AudienceSeconds);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void PausedOrHiddenEarnsNothing(bool paused, bool hidden)
    {
        var r = Watching();
        if (paused) r.Engine.Pause();
        if (hidden) r.Engine.SetHidden(true);
        var before = Crowd.Total(r);
        r.Run(30);
        Assert.Null(r.Engine.Audience);
        Assert.Equal(before, Crowd.Total(r));
    }

    [Fact]
    public void ArousalStopsShortOfAClimax()
    {
        var r = Watching();
        r.Save.Setup!.AutoClimax = true;
        r.Save.Arousal = 98.5;
        r.Run(300);
        Assert.Equal(99, r.Save.Arousal);
        Assert.DoesNotContain("You climaxed.", r.Host.Notes);
        Assert.NotNull(r.Engine.ClimaxRefusal(r.Now));
    }

    [Fact]
    public void ThirtyMinutesADay()
    {
        var r = Watching();
        r.Run(30 * 60);
        var after = Crowd.Total(r);
        var arousal = r.Save.Arousal;
        r.Run(60);
        Assert.Equal(after, Crowd.Total(r));
        Assert.True(r.Save.Arousal <= arousal);
        Assert.Equal(0, r.Engine.Audience!.Value.SecondsLeft);
        Assert.Equal(30 * 60, r.Save.AudienceSeconds);

        r.Now = r.Now.Date.AddDays(1);
        r.Run(10);
        Assert.True(Crowd.Total(r) > after);
        Assert.True(r.Engine.Audience!.Value.SecondsLeft > 0);
    }

    [Fact]
    public void EachPerformerIsCountedOnce()
    {
        var r = Watching();
        r.Run(20);
        r.Others = [Crowd.Player("Dave D", 12, onStage: true)];
        r.Performer = r.Others[0].Player;
        r.Run(20);
        r.Others = [Crowd.Player("Carol C", 12, onStage: true)];
        r.Performer = r.Others[0].Player;
        r.Run(20);
        Assert.Equal(2, r.Save.Performers.Count);
        Assert.DoesNotContain(r.Save.Performers, p => p.Contains("Carol"));
    }
}

public class GroupAchievementTests
{
    private static bool Earned(string id, CharacterSave save)
    {
        var def = GoalCatalog.FindAchievement(id)!;
        return def.Progress(save) >= def.Target;
    }

    [Fact]
    public void EachIsEarnedAtItsMark()
    {
        var save = new CharacterSave();
        string[] ids = ["threes_company", "pile", "regular", "front_row", "patron", "in_chorus", "crescendo", "encore"];
        Assert.All(ids, id => Assert.False(Earned(id, save), id));

        save.PeakGroup = 3;
        Assert.True(Earned("threes_company", save));
        Assert.False(Earned("pile", save));
        save.PeakGroup = 5;
        Assert.True(Earned("pile", save));
        save.Goals.Stats[GoalKind.GroupSeconds.ToString()] = 2 * 3600;
        Assert.True(Earned("regular", save));
        save.AudienceSeconds = 30 * 60;
        Assert.True(Earned("front_row", save));
        for (var i = 0; i < 10; i++) save.Performers.Add($"p{i}");
        Assert.True(Earned("patron", save));
        save.SharedMoments = 1;
        Assert.True(Earned("in_chorus", save));
        Assert.False(Earned("encore", save));
        save.PeakShared = 4;
        Assert.True(Earned("crescendo", save));
        save.SharedMoments = 25;
        Assert.True(Earned("encore", save));
    }

    [Fact]
    public void AMomentThatPaidNothingStillEarnsInChorus()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Save.Setup!.AutoClimax = false;
        r.Save.LastSharedPaidUtc = r.Now;
        r.Others = [Crowd.Player("Near 0", 10, inAct: false)];
        r.Run(11);
        r.Save.Arousal = 100;
        Assert.Null(r.Engine.TryManualClimax(r.Now));
        r.Run(2);
        r.BobTag = r.BobTag with { ClimaxCount = 1 };
        r.Others = [r.Others[0].Climaxed()];
        r.Run(25);
        Assert.Contains("You shared a moment with 2 others.", r.Host.Notes);
        Assert.Contains("in_chorus", r.Save.Goals.Achievements);
    }

    [Fact]
    public void TheGroupGoalIsOnlyForThoseWhoHaveBeenInOne()
    {
        var goal = GoalCatalog.Weekly.Single(g => g.Id == "w_group20");
        var save = new CharacterSave();
        Assert.False(goal.Eligible!(save));
        save.Goals.Stats[GoalKind.GroupSeconds.ToString()] = 10;
        Assert.True(goal.Eligible!(save));
    }
}
