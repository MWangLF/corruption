using Corruption.Core;

namespace Corruption.Tests;

public class FolderBaselineTests
{
    private static readonly (string, string)[] Mods = [("a", "A"), ("a2", "A/Sub"), ("b", "B"), ("other", "AOther")];

    [Fact]
    public void ModsInATickedFolderAreSeenOnceItsScanIsIn()
    {
        var baseline = new FolderBaseline();
        var known = new HashSet<string>();
        baseline.Ticked("A");
        baseline.ScanStarted(["A"]);
        Assert.True(baseline.Applied(Mods, known));
        Assert.Equal(new[] { "a", "a2" }, known.Order());
    }

    [Fact]
    public void AFolderTickedWhileAScanRunsWaitsForTheNextScan()
    {
        var baseline = new FolderBaseline();
        var known = new HashSet<string>();
        baseline.Ticked("A");
        baseline.ScanStarted(["A"]);
        baseline.Ticked("B");

        // The running scan only read A, so B's mods aren't in it, and B mustn't be done with.
        baseline.Applied([("a", "A")], known);
        Assert.DoesNotContain("b", known);

        baseline.ScanStarted(["A", "B"]);
        Assert.True(baseline.Applied(Mods, known));
        Assert.Contains("b", known);
    }

    [Fact]
    public void AScanThatNeverCameInLeavesItsFoldersForTheNext()
    {
        var baseline = new FolderBaseline();
        var known = new HashSet<string>();
        baseline.Ticked("A");
        baseline.ScanStarted(["A"]);
        baseline.ScanStarted(["A"]);
        Assert.True(baseline.Applied(Mods, known));
        Assert.Contains("a", known);
    }

    [Fact]
    public void ADoneFolderIsntDoneAgain()
    {
        var baseline = new FolderBaseline();
        var known = new HashSet<string>();
        baseline.Ticked("A");
        baseline.ScanStarted(["A"]);
        baseline.Applied(Mods, known);
        known.Clear();
        baseline.ScanStarted(["A"]);
        Assert.False(baseline.Applied(Mods, known));
        Assert.Empty(known);
    }

    [Fact]
    public void ModsInNoFolderAreSeenWhenThatIsTicked()
    {
        var baseline = new FolderBaseline();
        var known = new HashSet<string>();
        baseline.Ticked("");
        baseline.ScanStarted([""]);
        baseline.Applied([("root", ""), ("a", "A")], known);
        Assert.Equal("root", Assert.Single(known));
    }

    [Fact]
    public void AFolderTickedAndUntickedDuringOneScanAndTickedAgainDuringTheNextIsDoneByTheScanAfter()
    {
        var baseline = new FolderBaseline();
        var known = new HashSet<string>();
        baseline.ScanStarted(["A"]);
        baseline.Ticked("B");
        baseline.Unticked("B");
        baseline.Applied([("a", "A")], known);

        // The next scan reads only A. B is ticked again while it runs, so this scan has nothing of B's to see.
        baseline.ScanStarted(["A"]);
        baseline.Ticked("B");
        baseline.Applied([("a", "A")], known);

        baseline.ScanStarted(["A", "B"]);
        Assert.True(baseline.Applied([("a", "A"), ("b", "B"), ("b2", "B/Sub")], known));
        Assert.Equal(new[] { "b", "b2" }, known.Order());
    }

    [Fact]
    public void AParentTickedAndUntickedDuringAScanLeavesANewModInItsSubfolderNew()
    {
        var baseline = new FolderBaseline();
        var known = new HashSet<string> { "a" };
        baseline.ScanStarted(["A/Sub"]);
        baseline.Ticked("A");
        baseline.Unticked("A");
        baseline.Applied([("a", "A/Sub")], known);

        // A new mod comes into A/Sub, and the next scan reads only A/Sub.
        baseline.ScanStarted(["A/Sub"]);
        Assert.False(baseline.Applied([("a", "A/Sub"), ("new", "A/Sub")], known));
        Assert.DoesNotContain("new", known);
    }

    [Fact]
    public void AFolderTickedAgainWhileAScanReadsItWaitsForTheNextScan()
    {
        var baseline = new FolderBaseline();
        var known = new HashSet<string>();
        baseline.Ticked("B");
        baseline.ScanStarted(["B"]);
        baseline.Unticked("b");
        baseline.Ticked("b");

        // The scan read B for the first tick, not for the one after it started.
        Assert.False(baseline.Applied([("b", "B")], known));
        baseline.ScanStarted(["B"]);
        Assert.True(baseline.Applied([("b", "B")], known));
    }

    [Fact]
    public void AWaitingFolderThatIsntTickedWhenAScanStartsIsDropped()
    {
        var baseline = new FolderBaseline();
        var known = new HashSet<string>();
        baseline.Ticked("A");
        baseline.Ticked("B");
        baseline.ScanStarted(["b"]);
        baseline.Applied(Mods, known);
        Assert.Equal("b", Assert.Single(known));

        // A wasn't ticked when that scan started, so it doesn't come back for a later one.
        baseline.ScanStarted(["A", "B"]);
        Assert.False(baseline.Applied(Mods, known));
    }
}
