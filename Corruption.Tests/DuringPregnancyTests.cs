using System.Text.Json;
using Corruption.Core;

namespace Corruption.Tests;

/// A confirmed carrier, <c>days</c> into a pregnancy by Bob, with the shipped balance.
public static class Expecting
{
    /// A carrier that many days along. At full term labour has just been started, as the player would, unless
    /// <paramref name="started"/> says the baby is only due.
    public static EngineRig Rig(double days, double roll = 0.99, bool confirmed = true, string father = "Bob B@W", bool started = true)
    {
        var r = new EngineRig(new FixedRandom(roll), new Balance().WithoutMoon());
        r.Save.SeenActs.Add(r.Act.Key);
        r.Save.SeenPartners.Add(r.Bob.Key);
        var p = r.Save.Pregnancy;
        PregnancyBook.Enable(p, true, false, 1, r.Now);
        PregnancyBook.Conceive(p, r.Now.AddDays(-days), father);
        if (confirmed) PregnancyBook.Confirm(p, r.Now.AddDays(-days));
        // Today's craving already rolled and none picked, so it can't be met by chance.
        p.CravingDay = r.Now.Date.ToString("yyyy-MM-dd");
        p.Expecting = [new ChildRecord { Traits = ["Quiet", "Bossy"] }];
        if (started && days >= PregnancyBook.DaysLong) Labour.Start(p, r.Balance.LabourSeconds);
        return r;
    }

    public static PregnancyState State(double days, DateTime now, bool confirmed = true)
    {
        var p = new PregnancyState();
        PregnancyBook.Enable(p, true, false, 1, now);
        PregnancyBook.Conceive(p, now.AddDays(-days), "Bob B@W");
        if (confirmed) PregnancyBook.Confirm(p, now.AddDays(-days));
        return p;
    }
}

public class NurtureTests
{
    private static readonly DateTime T0 = EngineRig.T0;

    [Theory]
    [InlineData(0, BirthOutcome.None, 1, 0)]
    [InlineData(39, BirthOutcome.None, 1, 0)]
    [InlineData(40, BirthOutcome.CaredFor, 1.25, 0)]
    [InlineData(69, BirthOutcome.CaredFor, 1.25, 0)]
    [InlineData(70, BirthOutcome.Cherished, 1.5, 1)]
    [InlineData(99, BirthOutcome.Cherished, 1.5, 1)]
    [InlineData(100, BirthOutcome.DotedOn, 2, 2)]
    public void TheOutcomeGoesByNurture(double nurture, BirthOutcome outcome, double sins, double days)
    {
        Assert.Equal(outcome, Nurture.Outcome(nurture));
        Assert.Equal(sins, Nurture.SinsFactor(outcome));
        Assert.Equal(days, Nurture.LactationDays(outcome));
    }

    [Fact]
    public void ASaveFromBeforeLoadsWithNone()
    {
        var p = JsonSerializer.Deserialize<PregnancyState>("""{"Enabled":true,"CanCarry":true}""")!;
        Assert.Equal(0, p.Nurture);
        Assert.Null(p.LabourSecondsLeft);
        Assert.Equal(MilkConsent.Partners, p.RubbedBy);
        Assert.Empty(p.CheckUps);
        var child = JsonSerializer.Deserialize<ChildRecord>("""{"Name":"Mina","Traits":["Quiet"]}""")!;
        Assert.Equal(0, child.Known);
        Assert.Equal(BirthOutcome.None, JsonSerializer.Deserialize<BirthRecord>("{}")!.Outcome);
    }

    [Fact]
    public void ItStopsAtAHundredAndNeverDrops()
    {
        var p = Expecting.State(6, T0);
        Assert.Equal(8, Nurture.Add(p, 8));
        p.Nurture = 97;
        Assert.Equal(3, Nurture.Add(p, 8));
        Assert.Equal(100, p.Nurture);
        Assert.Equal(0, Nurture.Add(p, 8));
        Nurture.Rollover(p, T0.AddDays(3));
        Assert.Equal(100, p.Nurture);
        Assert.Equal(0, Nurture.Add(p, -5));
    }

    [Fact]
    public void ASecretPregnancyGainsNone()
    {
        var p = Expecting.State(2, T0, confirmed: false);
        Assert.Equal(0, Nurture.Add(p, 8));
        Assert.Equal(0, Nurture.SceneTime(p, T0, 3000, true));
        Assert.Equal(0, p.Nurture);
        Assert.False(Nurture.IsQueasy(p, T0));
    }

    [Fact]
    public void SceneTimeCountsInStepsUpToSixADay()
    {
        var p = Expecting.State(6, T0);
        Assert.Equal(0, Nurture.SceneTime(p, T0, 290, true));
        Assert.Equal(1, Nurture.SceneTime(p, T0, 10, true));
        Assert.Equal(0, Nurture.SceneTime(p, T0, 590, false));
        Assert.Equal(1, Nurture.SceneTime(p, T0, 10, false));
        Assert.Equal(4, Nurture.SceneTime(p, T0, 6000, true));
        Assert.Equal(0, Nurture.SceneTime(p, T0, 6000, true));
        Assert.Equal(6, p.Nurture);
        // The next UTC day starts the count again.
        Assert.Equal(1, Nurture.SceneTime(p, T0.AddDays(1), 300, true));
        Assert.Equal(7, p.Nurture);
    }

    [Fact]
    public void EndingThePregnancyClearsIt()
    {
        var p = Expecting.State(6, T0);
        p.Nurture = 55;
        p.Kicks = 3;
        p.KicksTotal = 3;
        p.SelfRubDay = "2026-01-01";
        p.CheckUps.Add("Second");
        p.RubbedByToday.Add("Bob B@W");
        Labour.Start(p, 300);
        PregnancyBook.Disable(p);
        Assert.Equal(0, p.Nurture);
        Assert.Equal(0, p.Kicks);
        Assert.Equal(3, p.KicksTotal);
        Assert.Equal("", p.SelfRubDay);
        Assert.Empty(p.CheckUps);
        Assert.Empty(p.RubbedByToday);
        Assert.Null(p.LabourSecondsLeft);
    }

    [Theory]
    [InlineData(true, BirthOutcome.DotedOn)]
    [InlineData(false, BirthOutcome.Cherished)]
    public void NinePlainDaysAreAtLeastCherished(bool withTheFather, BirthOutcome expected)
    {
        // Confirmed at day 5 by showing, then a craving a day and half an hour in a scene a day until the birth.
        var p = Expecting.State(5, T0);
        for (var day = 0; day < 9; day++)
        {
            var now = T0.AddDays(day);
            Nurture.Rollover(p, now);
            Nurture.Add(p, Nurture.Craving);
            Nurture.SceneTime(p, now, 1800, withTheFather);
        }
        Assert.Equal(expected, Nurture.Outcome(p.Nurture));
        Assert.True(Nurture.Outcome(p.Nurture) >= BirthOutcome.Cherished);
    }

    [Fact]
    public void HalfAnHourWithTheFatherGivesSix()
    {
        var r = Expecting.Rig(6);
        r.Run(1811);
        Assert.Equal(6, r.Save.Pregnancy.Nurture);
        r.Run(1800);
        Assert.Equal(6, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void TwentyMinutesWithAStrangerGivesTwo()
    {
        var r = Expecting.Rig(6, father: "Carl C@W");
        r.Run(1211);
        Assert.Equal(2, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void TimeAloneCountsAsWithAnyoneElse()
    {
        var r = Expecting.Rig(6);
        r.BobVisible = false;
        r.Act.Solo = true;
        r.Run(1211);
        Assert.InRange(r.Save.Pregnancy.OtherSceneSecondsToday, 1200, 1210);
        Assert.Equal(0, r.Save.Pregnancy.CloseSceneSecondsToday);
        Assert.Equal(2, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void PausedGivesNone()
    {
        var r = Expecting.Rig(6);
        r.Engine.Pause();
        r.Run(1811);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
        Assert.Equal("You're paused.", r.Engine.RubOwnBelly(r.Now));
        r.Save.Pregnancy.Craving = CravingKind.Watched;
        r.Save.Inventory[ItemIds.CravingTreat] = 1;
        r.Engine.UseItem(ItemIds.CravingTreat, r.Now);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void ACravingMetGivesEight()
    {
        var r = Expecting.Rig(6);
        r.Playing = false;
        r.Save.Pregnancy.Craving = CravingKind.Watched;
        r.Save.Inventory[ItemIds.CravingTreat] = 2;
        Assert.Null(r.Engine.UseItem(ItemIds.CravingTreat, r.Now));
        Assert.Equal(8, r.Save.Pregnancy.Nurture);
        // Once a day: there's no craving left to treat.
        Assert.NotNull(r.Engine.UseItem(ItemIds.CravingTreat, r.Now));
        Assert.Equal(8, r.Save.Pregnancy.Nurture);
    }
}

public class LabourTests
{
    private static readonly DateTime T0 = EngineRig.T0;

    [Theory]
    [InlineData(0, false, 0)]
    [InlineData(5.9, false, 0)]
    [InlineData(6, true, 0)]
    [InlineData(11.9, true, 0)]
    [InlineData(12, false, 1)]
    [InlineData(18, true, 1)]
    [InlineData(54, true, 4)]
    public void AContractionEveryTwelveSecondsOpenForSix(double elapsed, bool open, int contraction)
    {
        Assert.Equal(open, Labour.IsOpenAt(elapsed));
        Assert.Equal(contraction, Labour.ContractionAt(elapsed));
    }

    [Fact]
    public void OnePushCountsPerContraction()
    {
        var p = Expecting.State(14, T0);
        Assert.Equal(Labour.PushResult.NotInLabour, Labour.Push(p));
        Labour.Start(p, 300);
        Assert.Equal(Labour.PushResult.NotYet, Labour.Push(p));
        for (var s = 0; s < 6; s++) Labour.Advance(p, 1);
        Assert.Equal(Labour.PushResult.Counted, Labour.Push(p));
        Labour.Advance(p, 3);
        Assert.Equal(Labour.PushResult.Already, Labour.Push(p));
        Labour.Advance(p, 3);
        Assert.Equal(Labour.PushResult.NotYet, Labour.Push(p));
        Assert.Equal(1, p.LabourPushes);
        Assert.Equal(0, p.LabourMissed);
        // The next one closes with no push: missed, and nothing more.
        for (var s = 0; s < 12; s++) Labour.Advance(p, 1);
        Assert.Equal(1, p.LabourMissed);
        Assert.Equal(1, p.LabourPushes);
        Assert.Equal(5, Labour.Needed(false));
        Assert.Equal(4, Labour.Needed(true));
    }

    [Fact]
    public void LabourWaitsWhileBusyAndStartsOnceFree()
    {
        var p = Expecting.State(14, T0);
        Assert.Equal(PregnancyEvent.None, PregnancyBook.Update(p, T0, 300, busy: true));
        Assert.False(Labour.IsOn(p));
        Assert.True(PregnancyBook.IsPregnant(p));
        Assert.Equal(PregnancyEvent.None, PregnancyBook.Update(p, T0.AddHours(3), 300, busy: true));
        Assert.Equal(0, p.Births);
        Assert.Equal(PregnancyEvent.LabourStarted, PregnancyBook.Update(p, T0.AddHours(3), 300));

        // Once it's under way, getting busy doesn't stop it or the birth.
        Labour.Advance(p, 300);
        Assert.Equal(PregnancyEvent.Birth, PregnancyBook.Update(p, T0.AddHours(4), 300, busy: true));
    }

    [Fact]
    public void LabourNeverStartsByItselfAndTheEngineSaysOnceThatTheBabyIsDue()
    {
        var r = Expecting.Rig(14, started: false);
        r.Balance.LabourSeconds = 300;
        r.Run(600);
        Assert.False(r.Engine.InLabour);
        Assert.True(r.Engine.LabourDue);
        Assert.Equal(0, r.Save.Pregnancy.Births);
        Assert.Single(r.Host.Notes, n => n.Contains("Your baby is due"));
    }

    [Fact]
    public void WithLabourTurnedOffTheBabyIsSimplyBornWhenDue()
    {
        var r = Expecting.Rig(14, started: false);
        r.Balance.LabourSeconds = 300;
        r.Engine.SetLabour(false);
        r.Run(5);
        Assert.False(r.Engine.InLabour);
        Assert.False(r.Engine.LabourDue);
        Assert.Equal(1, r.Save.Pregnancy.Births);
        Assert.DoesNotContain(r.Host.Notes, n => n.Contains("Your baby is due"));
        Assert.Contains(r.Host.Notes, n => n.Contains("You gave birth"));
    }

    [Fact]
    public void TurningLabourOffInTheMiddleOfOneBringsTheBirth()
    {
        var r = Expecting.Rig(14, started: false);
        r.Balance.LabourSeconds = 300;
        r.Run(2);
        Assert.Null(r.Engine.StartLabour(r.Now));
        r.Run(5);
        Assert.Equal(0, r.Save.Pregnancy.Births);

        r.Engine.SetLabour(false);
        r.Run(2);
        Assert.False(r.Engine.InLabour);
        Assert.Equal(1, r.Save.Pregnancy.Births);
    }

    [Fact]
    public void LabourStartsWhenAskedOnceDueAndFree()
    {
        var r = Expecting.Rig(13);
        r.Balance.LabourSeconds = 300;
        r.Run(5);
        Assert.Equal("Your baby isn't due yet.", r.Engine.StartLabour(r.Now));
        Assert.False(r.Engine.InLabour);

        r.Save.Pregnancy.DueUtc = r.Now;
        r.Run(2);
        r.Engine.Busy = true;
        Assert.Contains("once you're free", r.Engine.StartLabour(r.Now));
        Assert.False(r.Engine.InLabour);

        r.Engine.Busy = false;
        Assert.Null(r.Engine.StartLabour(r.Now));
        Assert.True(r.Engine.InLabour);
        Assert.False(r.Engine.LabourDue);
        Assert.Contains(r.Host.Notes, n => n.Contains("You've gone into labour"));
        Assert.Equal("You're already in labour.", r.Engine.StartLabour(r.Now));

        // Under way it runs out by itself, busy or not.
        r.Engine.Busy = true;
        r.Run(310);
        Assert.Equal(1, r.Save.Pregnancy.Births);
    }

    [Fact]
    public void DueStartsLabourAndTheBirthComesWhenItIsOver()
    {
        var p = Expecting.State(14, T0);
        Assert.Equal(PregnancyEvent.LabourStarted, PregnancyBook.Update(p, T0, 300));
        Assert.True(PregnancyBook.IsPregnant(p));
        Assert.Equal(PregnancyStage.Third, PregnancyBook.StageOf(p, T0.AddMinutes(2)));
        Assert.Equal(PregnancyEvent.None, PregnancyBook.Update(p, T0.AddMinutes(2), 300));
        Assert.Equal(0, p.Births);
        Labour.Advance(p, 300);
        var born = T0.AddMinutes(5);
        Assert.Equal(PregnancyEvent.Birth, PregnancyBook.Update(p, born, 300));
        Assert.Equal(born, p.BirthLog[^1].BornUtc);
        Assert.False(PregnancyBook.IsPregnant(p));
        Assert.Null(p.LabourSecondsLeft);
    }

    [Fact]
    public void DueWhileAwayStartsLabourOnTheWayBackIn()
    {
        var p = Expecting.State(17, T0, confirmed: false);
        Assert.Equal(PregnancyEvent.LabourStarted, PregnancyBook.Update(p, T0, 300));
        Assert.True(PregnancyBook.IsConfirmed(p));
        Labour.Finish(p, true);
        Assert.Equal(PregnancyEvent.Birth, PregnancyBook.Update(p, T0.AddSeconds(60), 300));
        Assert.Equal(T0.AddSeconds(60), p.BirthLog[^1].BornUtc);
        Assert.True(p.BirthLog[^1].PushedOut);
    }

    [Fact]
    public void WithNoLabourTheBirthComesAtOnce()
    {
        var p = Expecting.State(17, T0);
        Assert.Equal(PregnancyEvent.Birth, PregnancyBook.Update(p, T0));
        Assert.Equal(T0.AddDays(-3), p.BirthLog[^1].BornUtc);
    }

    /// Every other achievement already earned, so the birth's Sins are the only ones paid.
    private static void EarnedAllBut(EngineRig r, string id)
        => r.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id).Where(a => a != id));

    /// A carrier whose pregnancy just came due, already in labour.
    private static EngineRig InLabour(bool bobClose, string father = "Bob B@W")
    {
        var r = Expecting.Rig(14, father: father, started: false);
        r.Playing = false;
        r.BobVisible = bobClose;
        r.Distance = 2;
        Assert.Null(r.Engine.StartLabour(r.Now));
        r.Run(1);
        Assert.True(r.Engine.InLabour);
        return r;
    }

    private static void PushThrough(EngineRig r, int pushes)
    {
        r.Run(6);
        for (var i = 0; i < pushes; i++)
        {
            Assert.Null(r.Engine.Push(r.Now));
            if (i < pushes - 1) r.Run(12);
        }
    }

    [Fact]
    public void FivePushesEndIt()
    {
        var r = InLabour(bobClose: false);
        Assert.Contains(r.Host.Notes, n => n.StartsWith("You've gone into labour."));
        Assert.Equal(5, r.Engine.PushesNeeded);
        Assert.Equal("Not yet. Wait for the contraction.", r.Engine.Push(r.Now));
        PushThrough(r, 4);
        Assert.True(r.Engine.InLabour);
        Assert.Equal("You've pushed with this one. Wait for the next.", r.Engine.Push(r.Now));
        r.Run(12);
        Assert.Null(r.Engine.Push(r.Now));
        Assert.False(r.Engine.InLabour);
        var born = r.Save.Pregnancy.BirthLog[^1];
        Assert.Equal(5, born.Pushes);
        Assert.Equal(0, born.Missed);
        Assert.True(born.PushedOut);
        Assert.Equal(Labour.Alone, born.Companion);
        Assert.Equal(10, born.Nurture);
        // About a minute after it began.
        Assert.Equal(55, (born.BornUtc - EngineRig.T0).TotalSeconds, 0);
        r.Run(1);
        Assert.Contains("deep_breaths", r.Save.Goals.Achievements);
        Assert.DoesNotContain("a_hand_to_hold", r.Save.Goals.Achievements);
    }

    [Fact]
    public void FourWithTheFatherClose()
    {
        var r = InLabour(bobClose: true);
        r.Run(1);
        Assert.Equal(4, r.Engine.PushesNeeded);
        Assert.Equal(Labour.Close, r.Engine.LabourCompany);
        Assert.Equal(5, r.Save.Pregnancy.Nurture);
        r.Run(5);
        for (var i = 0; i < 4; i++)
        {
            Assert.Null(r.Engine.Push(r.Now));
            if (i < 3) r.Run(12);
        }
        Assert.False(r.Engine.InLabour);
        var born = r.Save.Pregnancy.BirthLog[^1];
        Assert.Equal(Labour.Close, born.Companion);
        Assert.Equal(13, born.Nurture);
        r.Run(1);
        Assert.Contains("a_hand_to_hold", r.Save.Goals.Achievements);
    }

    [Fact]
    public void SomeoneElseCloseCountsForThree()
    {
        var r = InLabour(bobClose: true, father: "Carl C@W");
        r.Run(1);
        Assert.Equal(Labour.Someone, r.Engine.LabourCompany);
        Assert.Equal(3, r.Save.Pregnancy.Nurture);
        r.Distance = 9;
        r.Run(1);
        Assert.Equal(5, r.Engine.PushesNeeded);
        // Once a labour.
        r.Distance = 2;
        r.Run(1);
        Assert.Equal(3, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void NothingPressedStillEndsInTheBirth()
    {
        var r = InLabour(bobClose: false);
        r.Run(299);
        Assert.True(r.Engine.InLabour);
        r.Run(3);
        Assert.False(r.Engine.InLabour);
        var born = r.Save.Pregnancy.BirthLog[^1];
        Assert.Equal(1, r.Save.Pregnancy.Births);
        Assert.False(born.PushedOut);
        Assert.Equal(0, born.Nurture);
        r.Run(1);
        Assert.DoesNotContain("deep_breaths", r.Save.Goals.Achievements);
    }

    [Fact]
    public void PushingWorksWhilePaused()
    {
        var r = InLabour(bobClose: false);
        r.Engine.Pause();
        r.Run(6);
        Assert.Null(r.Engine.Push(r.Now));
        Assert.Equal(2, r.Save.Pregnancy.Nurture);
        r.Run(300);
        Assert.Equal(1, r.Save.Pregnancy.Births);
    }

    [Fact]
    public void ACountedPushStrainsThroughSlappy()
    {
        var r = InLabour(bobClose: false);
        r.SlappyHeart = 0;
        r.Run(1);
        Assert.NotNull(r.Engine.Push(r.Now));
        Assert.Equal(0, r.Host.Pushes);
        r.Run(5);
        Assert.Null(r.Engine.Push(r.Now));
        Assert.Equal(1, r.Host.Pushes);
        // Not a second time in the same contraction, and not with the setting off.
        Assert.NotNull(r.Engine.Push(r.Now));
        Assert.Equal(1, r.Host.Pushes);
        r.Engine.SetShowPush(false);
        r.Run(12);
        Assert.Null(r.Engine.Push(r.Now));
        Assert.Equal(1, r.Host.Pushes);
    }

    [Fact]
    public void NoStrainWithCummyOrWithoutAPussy()
    {
        var cummy = InLabour(bobClose: false);
        cummy.Run(6);
        Assert.Null(cummy.Engine.Push(cummy.Now));
        Assert.Equal(0, cummy.Host.Pushes);

        var penis = InLabour(bobClose: false);
        penis.SlappyHeart = 0;
        penis.Save.Anatomy = Anatomy.Penis;
        penis.Run(6);
        Assert.Null(penis.Engine.Push(penis.Now));
        Assert.Equal(0, penis.Host.Pushes);
    }

    [Fact]
    public void TimeAwayDoesNotCountDown()
    {
        var r = InLabour(bobClose: false);
        r.Run(60);
        r.Now = r.Now.AddDays(1);
        r.Run(1);
        Assert.True(r.Engine.InLabour);
        Assert.Equal(240, r.Save.Pregnancy.LabourSecondsLeft!.Value, 0);
    }

    [Fact]
    public void NoCravingStartsInLabour()
    {
        var r = Expecting.Rig(14);
        r.Playing = false;
        r.Save.Pregnancy.CravingDay = "2025-12-31";
        r.Run(5);
        Assert.True(r.Engine.InLabour);
        Assert.Null(r.Save.Pregnancy.Craving);
    }

    [Fact]
    public void SwiftLabourIsRefusedInLabour()
    {
        var r = InLabour(bobClose: false);
        r.Save.Inventory[ItemIds.SwiftLabour] = 1;
        Assert.Equal("You're already in labour.", r.Engine.UseItem(ItemIds.SwiftLabour, r.Now));
        Assert.Equal(1, r.Save.Inventory[ItemIds.SwiftLabour]);
    }

    [Fact]
    public void TurningPregnancyOffInLabourEndsItWithNoBirth()
    {
        var r = InLabour(bobClose: false);
        r.Engine.DisablePregnancy();
        r.Run(400);
        Assert.False(r.Engine.InLabour);
        Assert.Equal(0, r.Save.Pregnancy.Births);
        Assert.Equal("You're not in labour.", r.Engine.Push(r.Now));
    }

    [Fact]
    public void BornFiresWhenLabourEnds()
    {
        var r = Expecting.Rig(14);
        r.Playing = false;
        r.BobVisible = false;
        var births = new List<string>();
        r.Engine.Born += (name, _) => births.Add(name);
        r.Run(100);
        Assert.Empty(births);
        r.Run(210);
        Assert.Equal(["Bob B"], births);
    }

    [Fact]
    public void DotedOnPaysDoubleAThirdTraitAndTwoMoreDays()
    {
        var r = Expecting.Rig(14, started: false);
        r.Playing = false;
        r.BobVisible = false;
        r.Balance.LabourSeconds = 0;
        EarnedAllBut(r, "doting");
        var p = r.Save.Pregnancy;
        p.Nurture = 100;
        p.Expecting = [new ChildRecord { Traits = ["Quiet", "Bossy"] }, new ChildRecord { Traits = ["Gentle", "Fearless"] }];
        // The note says what the birth itself paid; the day's check-in and the achievement pay beside it.
        r.Run(1);
        var born = p.BirthLog[^1];
        Assert.Equal(BirthOutcome.DotedOn, born.Outcome);
        Assert.All(born.Children, c =>
        {
            Assert.Equal(3, c.Traits.Distinct().Count());
            Assert.Contains(c.Traits[2], ChildTraits.General);
        });
        Assert.Equal(9, (p.LactatingUntilUtc - EngineRig.T0).TotalDays, 6);
        Assert.Equal(50, r.Engine.MilkLevel(EngineRig.T0), 6);
        Assert.Contains(r.Host.Notes, n => n.StartsWith("You gave birth to Bob B's twins. Doted on: +300 Sins."));
        Assert.Equal(0, p.Nurture);
        r.Run(1);
        Assert.Contains("doting", r.Save.Goals.Achievements);
    }

    [Theory]
    [InlineData(20, 150, 7, "You gave birth to Bob B's child. +150 Sins.")]
    [InlineData(40, 188, 7, "You gave birth to Bob B's child. Cared for: +188 Sins.")]
    [InlineData(70, 225, 8, "You gave birth to Bob B's child. Cherished: +225 Sins.")]
    public void TheBirthPaysByNurture(double nurture, int sins, double days, string note)
    {
        var r = Expecting.Rig(14, started: false);
        r.Playing = false;
        r.Balance.LabourSeconds = 0;
        EarnedAllBut(r, "doting");
        r.Save.Pregnancy.Nurture = nurture;
        r.Run(1);
        Assert.Contains($"+{sins} Sins.", note);
        Assert.Equal(days, (r.Save.Pregnancy.LactatingUntilUtc - EngineRig.T0).TotalDays, 6);
        Assert.Equal(2, r.Save.Pregnancy.BirthLog[^1].Children[0].Traits.Count);
        Assert.Contains(r.Host.Notes, n => n.StartsWith(note));
        r.Run(1);
        Assert.DoesNotContain("doting", r.Save.Goals.Achievements);
    }

    [Fact]
    public void LactationOffStaysOff()
    {
        var r = Expecting.Rig(14, started: false);
        r.Playing = false;
        r.Balance.LabourSeconds = 0;
        r.Save.Pregnancy.LactationEnabled = false;
        r.Save.Pregnancy.Nurture = 100;
        r.Run(1);
        Assert.False(r.Engine.IsLactating(r.Now));
        Assert.DoesNotContain(r.Host.Notes, n => n.Contains("milk is coming in"));
    }
}

public class MomentTests
{
    [Fact]
    public void RubbingYourOwnBellyOnceADay()
    {
        var r = Expecting.Rig(6);
        r.Playing = false;
        Assert.Null(r.Engine.RubOwnBelly(r.Now));
        Assert.Equal(2, r.Save.Pregnancy.Nurture);
        Assert.Equal("You've already rubbed your belly today.", r.Engine.RubOwnBelly(r.Now));
        Assert.Equal(2, r.Save.Pregnancy.Nurture);
        Assert.Null(r.Engine.RubOwnBelly(r.Now.AddDays(1)));
        Assert.Equal(4, r.Save.Pregnancy.Nurture);
        Assert.Equal(PregnancyBook.NeedsConfirmed, Expecting.Rig(2, confirmed: false).Engine.RubOwnBelly(EngineRig.T0));
    }

    [Fact]
    public void NoKickBeforeDaySeven()
    {
        var r = Expecting.Rig(6.9, roll: 0);
        r.Run(600);
        Assert.Equal(0, r.Save.Pregnancy.Kicks);
    }

    [Fact]
    public void KicksComeTenMinutesApartAndFourADay()
    {
        var r = Expecting.Rig(7.5, roll: 0);
        r.Run(11);
        var p = r.Save.Pregnancy;
        Assert.Equal(1, p.Kicks);
        Assert.Contains("The baby kicked.", r.Host.Notes);
        Assert.Equal("U1|1|0|0", r.Host.BumpTags[^1]);
        Assert.Equal(1, p.Nurture);
        r.Run(590);
        Assert.Equal(1, p.Kicks);
        r.Run(20);
        Assert.Equal(2, p.Kicks);
        r.Run(3600);
        Assert.Equal(4, p.Kicks);
        Assert.Equal(4, p.KicksTotal);
        Assert.Equal(4, p.KicksToday);
        // The next UTC day there are four more to have.
        r.Now = EngineRig.T0.AddDays(1);
        r.Run(30);
        Assert.Equal(5, p.Kicks);
    }

    [Fact]
    public void AHighRollIsNoKick()
    {
        var r = Expecting.Rig(8, roll: 0.5);
        r.Run(600);
        Assert.Equal(0, r.Save.Pregnancy.Kicks);
    }

    [Fact]
    public void NoKickInLabourOrHidden()
    {
        var r = Expecting.Rig(14, roll: 0);
        r.Run(120);
        Assert.True(r.Engine.InLabour);
        Assert.Equal(0, r.Save.Pregnancy.Kicks);

        var hidden = Expecting.Rig(8, roll: 0);
        hidden.Engine.SetHidden(true);
        hidden.Run(120);
        Assert.Equal(0, hidden.Save.Pregnancy.Kicks);
    }

    [Fact]
    public void ACheckUpRevealsOneTraitOfEachChildOnceATrimester()
    {
        var r = Expecting.Rig(6);
        r.Playing = false;
        var p = r.Save.Pregnancy;
        p.Expecting = [new ChildRecord { Traits = ["Quiet", "Bossy"] }, new ChildRecord { Traits = ["Gentle", "Fearless"] }];
        r.Save.Inventory[ItemIds.CheckUp] = 4;
        Assert.Null(r.Engine.UseItem(ItemIds.CheckUp, r.Now));
        Assert.Equal([1, 1], p.Expecting.Select(c => c.Known));
        Assert.Equal(5, p.Nurture);
        Assert.Contains("The check-up went well. The twins take after their parents: Quiet and Gentle.", r.Host.Notes);

        Assert.Equal("You've already had a check-up this trimester.", r.Engine.UseItem(ItemIds.CheckUp, r.Now));
        Assert.Equal(3, r.Save.Inventory[ItemIds.CheckUp]);
        Assert.Equal(5, p.Nurture);

        // The third trimester: the father's side.
        var later = r.Now.AddDays(5);
        Assert.Null(r.Engine.UseItem(ItemIds.CheckUp, later));
        Assert.Equal([2, 2], p.Expecting.Select(c => c.Known));
        Assert.Contains("The check-up went well. The twins take after their parents: Bossy and Fearless.", r.Host.Notes);
        Assert.Equal(10, p.Nurture);
    }

    [Fact]
    public void WithEverythingKnownACheckUpStillCounts()
    {
        var r = Expecting.Rig(6);
        r.Playing = false;
        var p = r.Save.Pregnancy;
        p.Expecting![0].Known = 2;
        r.Save.Inventory[ItemIds.CheckUp] = 1;
        Assert.Null(r.Engine.UseItem(ItemIds.CheckUp, r.Now));
        Assert.Contains("The check-up went well. All is well.", r.Host.Notes);
        Assert.Equal(5, p.Nurture);
    }

    [Fact]
    public void ACheckUpWithNothingToCheckIsKept()
    {
        var r = Expecting.Rig(2, confirmed: false);
        r.Playing = false;
        r.Save.Inventory[ItemIds.CheckUp] = 1;
        Assert.Contains("nothing to check", r.Engine.UseItem(ItemIds.CheckUp, r.Now));
        Assert.Equal(1, r.Save.Inventory[ItemIds.CheckUp]);
    }

    [Fact]
    public void ANameGivenBeforeTheBirthIsKept()
    {
        var r = Expecting.Rig(13.5);
        r.Playing = false;
        r.Balance.LabourSeconds = 0;
        r.Run(1);
        r.Engine.NameChild(r.Save.Pregnancy.Expecting![0], "  Mina  ");
        r.Now = r.Now.AddDays(1);
        r.Run(1);
        Assert.Equal("Mina", r.Save.Pregnancy.BirthLog[^1].Children[0].Name);
    }

    [Fact]
    public void APregnancyFromBeforeChildrenWereKeptCanBeNamed()
    {
        var r = Expecting.Rig(6);
        r.Playing = false;
        r.Save.Pregnancy.Expecting = null;
        r.Run(1);
        Assert.Single(r.Save.Pregnancy.Expecting!);
    }
}

public class TrimesterStateTests
{
    [Fact]
    public void FiveMinutesSettleAQueasyMorning()
    {
        var r = Expecting.Rig(3);
        var p = r.Save.Pregnancy;
        Assert.True(Nurture.IsQueasy(p, r.Now));
        Assert.Equal(0.9, PregnancyBook.ArousalFactor(p, r.Now), 9);
        r.Run(311);
        Assert.False(Nurture.IsQueasy(p, r.Now));
        Assert.Single(r.Host.Notes, n => n.StartsWith("Your stomach has settled."));
        // Two for settling, and one for five minutes with the father.
        Assert.Equal(3, p.Nurture);
        Assert.Equal(0.99, PregnancyBook.ArousalFactor(p, r.Now), 9);
        Assert.Equal(0.9, PregnancyBook.ArousalFactor(p, EngineRig.T0.AddDays(1)), 9);
        Assert.True(Nurture.IsQueasy(p, EngineRig.T0.AddDays(1)));
    }

    [Fact]
    public void TheCravingSettlesItToo()
    {
        var r = Expecting.Rig(3);
        r.Playing = false;
        var p = r.Save.Pregnancy;
        p.Craving = CravingKind.Watched;
        r.Save.Inventory[ItemIds.CravingTreat] = 1;
        Assert.Null(r.Engine.UseItem(ItemIds.CravingTreat, r.Now));
        Assert.True(Nurture.IsSettled(p, r.Now));
        Assert.Equal(10, p.Nurture);
    }

    [Fact]
    public void NothingIsQueasyAfterTheFirstTrimesterOrInSecret()
    {
        Assert.False(Nurture.IsQueasy(Expecting.State(6, EngineRig.T0), EngineRig.T0));
        var secret = Expecting.Rig(3, confirmed: false);
        secret.Run(400);
        Assert.DoesNotContain(secret.Host.Notes, n => n.Contains("settled"));
        Assert.Equal(0.9, PregnancyBook.ArousalFactor(secret.Save.Pregnancy, secret.Now), 9);
    }

    [Theory]
    // The glow: the second trimester, watched.
    [InlineData(7, 1, "Bob B@W", 1.1)]
    [InlineData(7, 0, "Bob B@W", 1)]
    [InlineData(3, 1, "Bob B@W", 1)]
    // Closeness: the third, with the father.
    [InlineData(12, 0, "Bob B@W", 1.15)]
    [InlineData(12, 1, "Carl C@W", 1)]
    [InlineData(12, 0, "Carl C@W", 1)]
    public void TheGlowAndCloseness(double days, int watchers, string father, double factor)
    {
        var r = Expecting.Rig(days, father: father);
        r.Watchers = watchers;
        r.Run(11);
        Assert.Equal(factor, r.Engine.Status.Factors.Trimester, 9);
        Assert.Equal(PregnancyBook.PregnantTickXp, r.Engine.Status.Factors.Pregnancy, 9);
    }

    [Fact]
    public void ASecretPregnancyHasNeither()
    {
        var r = Expecting.Rig(4.5, confirmed: false);
        r.Watchers = 2;
        r.Run(11);
        Assert.Equal(1, r.Engine.Status.Factors.Trimester, 9);
    }

    [Fact]
    public void TheMilkComingInIsSaidOnce()
    {
        var r = Expecting.Rig(12.5);
        r.Playing = false;
        r.Run(5);
        Assert.Single(r.Host.Notes, n => n.StartsWith("Your milk is coming in."));
        var early = Expecting.Rig(11);
        early.Playing = false;
        early.Run(5);
        Assert.DoesNotContain(early.Host.Notes, n => n.StartsWith("Your milk is coming in."));
        var off = Expecting.Rig(12.5);
        off.Playing = false;
        off.Save.Pregnancy.LactationEnabled = false;
        off.Run(5);
        Assert.DoesNotContain(off.Host.Notes, n => n.StartsWith("Your milk is coming in."));
    }
}

public class BumpTagTests
{
    [Fact]
    public void RoundTrip()
    {
        var tag = new BumpTag(3, 1, true);
        Assert.Equal("U1|3|1|1", tag.Format());
        Assert.Equal(tag, BumpTag.Parse(tag.Format()));
        Assert.Equal(new BumpTag(9999, 0, false), BumpTag.Of(12000, -4, false));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("U1|1|0")]
    [InlineData("U1|1|0|2")]
    [InlineData("U2|1|0|0")]
    [InlineData("U1|-1|0|0")]
    [InlineData("U1|10000|0|0")]
    [InlineData("U1|1|x|0")]
    [InlineData("U1|1|0|0|0")]
    public void MalformedReadsAsAbsent(string? text) => Assert.Null(BumpTag.Parse(text));

    [Fact]
    public void RubTagRoundTrip()
    {
        var tag = new RubTag(BondHashes.Of("Bob B@W"), 4);
        Assert.Equal($"R1|{BondHashes.Of("Bob B@W")}|4", tag.Format());
        Assert.Equal(tag, RubTag.Parse(tag.Format()));
        Assert.Null(RubTag.Parse("R1|nothash|1"));
        Assert.Null(RubTag.Parse($"R1|{BondHashes.Of("Bob B@W")}|0"));
        Assert.Null(RubTag.Parse($"R1|{BondHashes.Of("Bob B@W")}|10000"));
        Assert.Null(RubTag.Parse($"R2|{BondHashes.Of("Bob B@W")}|1"));
        Assert.Null(RubTag.Parse(null));
    }

    [Fact]
    public void AConfirmedCarrierPublishesItAndHidingClearsIt()
    {
        var r = Expecting.Rig(6);
        r.Playing = false;
        r.Run(3);
        Assert.Equal(["U1|0|0|0"], r.Host.BumpTags);
        r.Engine.SetHidden(true);
        r.Run(2);
        Assert.Null(r.Host.BumpTags[^1]);
        r.Engine.SetHidden(false);
        r.Run(2);
        Assert.Equal("U1|0|0|0", r.Host.BumpTags[^1]);
        r.Engine.DisablePregnancy();
        r.Run(2);
        Assert.Null(r.Host.BumpTags[^1]);
    }

    [Fact]
    public void ASecretPregnancyPublishesNone()
    {
        var r = Expecting.Rig(2, confirmed: false);
        r.Playing = false;
        r.Run(3);
        Assert.Empty(r.Host.BumpTags);
    }

    [Fact]
    public void LabourShowsInTheTag()
    {
        var r = Expecting.Rig(14);
        r.Playing = false;
        r.Run(2);
        Assert.Equal("U1|0|0|1", r.Host.BumpTags[^1]);
    }
}

public class BellyRubTests
{
    /// A carrier with Bob standing by, not in a scene, and seen once so his asks count.
    private static EngineRig Carrier(MilkConsent who, string father = "Carl C@W", double distance = 2)
    {
        var r = Expecting.Rig(6, father: father);
        r.Playing = false;
        r.Distance = distance;
        r.Save.Pregnancy.RubbedBy = who;
        r.Run(2);
        return r;
    }

    private static void BobAsks(EngineRig r, int count = 1)
    {
        r.BobRub = new RubTag(BondHashes.Of(r.SelfKey!), count);
        r.Run(1);
    }

    [Fact]
    public void AnyoneCloseWhenAllowed()
    {
        var r = Carrier(MilkConsent.Anyone);
        BobAsks(r);
        var p = r.Save.Pregnancy;
        Assert.Equal(3, p.Nurture);
        Assert.Equal(1, p.RubsReceived);
        Assert.Contains("Bob B rubbed your belly.", r.Host.Notes);
        Assert.Equal("U1|0|1|0", r.Host.BumpTags[^1]);
        // The same player again that day changes nothing.
        BobAsks(r, 2);
        Assert.Equal(3, p.Nurture);
        Assert.Equal(1, p.RubsReceived);
        // The next day he counts again.
        r.Now = EngineRig.T0.AddDays(1);
        r.Run(1);
        BobAsks(r, 3);
        Assert.Equal(6, p.Nurture);
    }

    [Fact]
    public void NobodyMeansNobody()
    {
        var r = Carrier(MilkConsent.Nobody, father: "Bob B@W");
        var notes = r.Host.Notes.Count;
        BobAsks(r);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
        Assert.Equal(notes, r.Host.Notes.Count);
    }

    [Fact]
    public void AStrangerIsNotAPartner()
    {
        var r = Carrier(MilkConsent.Partners);
        BobAsks(r);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void TheFatherIsAllowedUnderPartners()
    {
        var r = Carrier(MilkConsent.Partners, father: "Bob B@W");
        BobAsks(r);
        Assert.Equal(3, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void TheScenePartnerIsAllowedUnderPartners()
    {
        var r = Expecting.Rig(6, father: "Carl C@W");
        r.Run(15);
        BobAsks(r);
        Assert.Equal(3, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void TooFarAway()
    {
        var r = Carrier(MilkConsent.Anyone, distance: 9);
        BobAsks(r);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void AnAskAlreadyUpAtFirstSightIsNoAsk()
    {
        var r = Expecting.Rig(6);
        r.Playing = false;
        r.Save.Pregnancy.RubbedBy = MilkConsent.Anyone;
        r.BobRub = new RubTag(BondHashes.Of(r.SelfKey!), 3);
        r.Run(3);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void AnAskForSomeoneElseIsNotMine()
    {
        var r = Carrier(MilkConsent.Anyone);
        r.BobRub = new RubTag(BondHashes.Of("Carl C@W"), 1);
        r.Run(1);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void PausedOrHiddenNothingHappens()
    {
        var r = Carrier(MilkConsent.Anyone);
        r.Engine.Pause();
        BobAsks(r);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
        r.Engine.Resume();
        r.Engine.SetHidden(true);
        BobAsks(r, 2);
        Assert.Equal(0, r.Save.Pregnancy.Nurture);
    }

    [Fact]
    public void ThreeCountADay()
    {
        var r = Carrier(MilkConsent.Anyone);
        r.BobVisible = false;
        var peers = Enumerable.Range(1, 4).Select(i => new PeerRecord { Name = $"Peer {i}", World = "W" }).ToList();
        r.Others = peers.Select(p => new VisiblePlayer(p, 2, null, r.BobTag)).ToList();
        r.Run(2);
        r.Others = peers.Select(p => new VisiblePlayer(p, 2, null, r.BobTag, Rub: new RubTag(BondHashes.Of(r.SelfKey!), 1))).ToList();
        r.Run(1);
        Assert.Equal(3, r.Save.Pregnancy.RubsToday);
        Assert.Equal(9, r.Save.Pregnancy.Nurture);
    }

    /// Bob is the confirmed carrier here, and the character asks to rub his belly.
    private static EngineRig Asker(double distance = 2, bool bump = true)
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon());
        r.Playing = false;
        r.Distance = distance;
        if (bump) r.BobBump = new BumpTag(0, 0, false);
        r.Run(2);
        return r;
    }

    [Fact]
    public void AskingPutsTheTagUpForHalfAMinute()
    {
        var r = Asker();
        Assert.True(r.Engine.CanRub(r.Bob));
        Assert.Null(r.Engine.RubOther(r.Now, r.Bob));
        r.Run(1);
        Assert.Equal($"R1|{BondHashes.Of(r.Bob.Key)}|1", r.Host.RubTags[^1]);
        Assert.Equal("Give it a moment.", r.Engine.RubOther(r.Now, r.Bob));
        r.Run(31);
        Assert.Null(r.Host.RubTags[^1]);
        Assert.Null(r.Engine.RubOther(r.Now, r.Bob));
        r.Run(1);
        Assert.Equal($"R1|{BondHashes.Of(r.Bob.Key)}|2", r.Host.RubTags[^1]);
    }

    [Fact]
    public void ARubGivenIsCountedWhenTheirCountRises()
    {
        var r = Asker();
        Assert.Null(r.Engine.RubOther(r.Now, r.Bob));
        r.Run(2);
        r.BobBump = new BumpTag(0, 1, false);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.RubsGiven);
        Assert.Contains("You rubbed Bob B's belly.", r.Host.Notes);
        // Someone else's rub a moment later isn't this character's.
        r.BobBump = new BumpTag(0, 2, false);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.RubsGiven);
    }

    [Fact]
    public void ARiseWithNoAskOrTooLateIsNotCounted()
    {
        var r = Asker();
        r.BobBump = new BumpTag(0, 1, false);
        r.Run(1);
        Assert.Equal(0, r.Save.Pregnancy.RubsGiven);
        Assert.Null(r.Engine.RubOther(r.Now, r.Bob));
        r.Run(20);
        r.BobBump = new BumpTag(0, 2, false);
        r.Run(1);
        Assert.Equal(0, r.Save.Pregnancy.RubsGiven);
    }

    [Fact]
    public void AskingIsRefusedWithTheReason()
    {
        var far = Asker(distance: 9);
        Assert.False(far.Engine.CanRub(far.Bob));
        Assert.Equal("Bob B is too far away.", far.Engine.RubOther(far.Now, far.Bob));
        var none = Asker(bump: false);
        Assert.Equal("Bob B has no confirmed pregnancy.", none.Engine.RubOther(none.Now, none.Bob));
        var paused = Asker();
        paused.Engine.Pause();
        Assert.Equal("You're paused.", paused.Engine.RubOther(paused.Now, paused.Bob));
        paused.Engine.Resume();
        paused.Engine.SetHidden(true);
        Assert.Equal("You're hidden.", paused.Engine.RubOther(paused.Now, paused.Bob));
        Assert.Empty(paused.Host.RubTags);
    }

    [Fact]
    public void AKickIsFeltStandingClose()
    {
        var r = Asker(distance: 3);
        r.BobBump = new BumpTag(1, 0, false);
        r.Run(1);
        Assert.Equal(1, r.Save.Pregnancy.KicksFelt);
        Assert.Contains("You felt Bob B's baby kick.", r.Host.Notes);
    }

    [Fact]
    public void AKickCountAlreadyThereOrTooFarIsNotFelt()
    {
        var r = new EngineRig(balance: new Balance().WithoutMoon()) { Playing = false, Distance = 3, BobBump = new BumpTag(3, 0, false) };
        r.Run(3);
        Assert.Equal(0, r.Save.Pregnancy.KicksFelt);

        var far = Asker(distance: 9);
        far.BobBump = new BumpTag(1, 0, false);
        far.Run(1);
        Assert.Equal(0, far.Save.Pregnancy.KicksFelt);
    }

    [Fact]
    public void SomeoneCloseIsToldOfTheLabourAndTheBirth()
    {
        var r = Asker();
        r.BobKin = KinTag.Of(0, 0, 0, 1, 0);
        r.Run(1);
        r.BobBump = new BumpTag(0, 0, true);
        r.Run(3);
        Assert.Single(r.Host.Notes, n => n == "Bob B is in labour. Stay close: it helps.");
        r.BobBump = null;
        r.Run(2);
        r.BobKin = KinTag.Of(1, 0, 0, 0, 1);
        r.Run(1);
        Assert.Single(r.Host.Notes, n => n == "Bob B gave birth.");
    }
}

public class CareAchievementTests
{
    [Fact]
    public void EarnedAtTheirMarks()
    {
        var r = Expecting.Rig(6);
        r.Playing = false;
        var p = r.Save.Pregnancy;
        p.KicksTotal = 24;
        p.KicksFelt = 9;
        p.RubsGiven = 9;
        r.Run(2);
        Assert.DoesNotContain("little_kicker", r.Save.Goals.Achievements);
        p.KicksTotal = 25;
        p.KicksFelt = 10;
        p.RubsGiven = 10;
        r.Run(2);
        Assert.Contains("little_kicker", r.Save.Goals.Achievements);
        Assert.Contains("felt_that", r.Save.Goals.Achievements);
        Assert.Contains("good_hands", r.Save.Goals.Achievements);
    }

    [Fact]
    public void ListedOnlyWithPregnancyOn()
    {
        string[] ids = ["doting", "deep_breaths", "a_hand_to_hold", "little_kicker", "felt_that", "good_hands"];
        var off = new CharacterSave { Setup = new ProfileSetup() };
        Assert.DoesNotContain(GoalCatalog.Shown(off), a => ids.Contains(a.Id));
        var on = new CharacterSave { Setup = new ProfileSetup() };
        on.Pregnancy.Enabled = true;
        Assert.Equal(ids.Length, GoalCatalog.Shown(on).Count(a => ids.Contains(a.Id)));
        Assert.All(ids, id => Assert.Contains(TitleCatalog.All, t => t.Id == id));
    }
}
