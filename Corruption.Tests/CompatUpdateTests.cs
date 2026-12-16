using Corruption.Core;

namespace Corruption.Tests;

/// Regression checks for the upstream 0.4.1.0 integration while Slappy is the selected exposure provider.
public class CompatUpdateTests
{
    private const string Sender = "GrabbySlappyUI";

    private static long Stat(EngineRig r, GoalKind kind) => r.Save.Goals.Stats.GetValueOrDefault(kind.ToString());

    [Fact]
    public void SlappyModeDoesNotUseCummyLandingPickerOrPresents()
    {
        var r = new EngineRig();
        r.Save.Level = 50;
        r.Save.PluginConsent.Allowed = true;
        r.Engine.UseSlappyExposures = true;
        r.Engine.LayerOnPartnerClimax = true;
        r.Engine.ChooseLanding = true;
        r.Host.InsideHole = CreampieAim.Pussy;
        r.Creampies = [];
        r.Run(11);

        r.BobClimaxes();
        r.Run(8);

        Assert.Null(r.Engine.Picker);
        Assert.Empty(r.Host.Creampies);
        Assert.Empty(r.Host.Layers);
        Assert.Equal(1, Stat(r, GoalKind.PartnerClimaxes));
        Assert.Equal(0, Stat(r, GoalKind.Creampies));
        Assert.Equal(0, Stat(r, GoalKind.LayersReceived));
    }

    private static EngineRig SlappyExposureRig()
    {
        var r = new EngineRig { BobVisible = true };
        r.Save.PluginConsent.Allowed = true;
        r.Save.Level = 50;
        r.Save.SeenPartners.Add(r.Bob.Key);
        r.Save.SeenActs.Add(r.Act.Key);
        r.Engine.UseSlappyExposures = true;
        r.Engine.LayerOnPartnerClimax = true;
        r.Run(11);
        return r;
    }

    [Fact]
    public void SlappyModeStillPaysRealLayerAndNeverTouchesCummy()
    {
        var r = SlappyExposureRig();
        var layer = new ExposureEvent(Sender, "compat.layer1", "layer", "Bob B", "W", "ch", 0, false);
        r.BobClimaxes();
        Assert.Equal("accepted", r.Engine.ReportExposure(layer, r.Now));
        Assert.Equal("duplicate", r.Engine.ReportExposure(layer, r.Now));
        Assert.Equal(1, Stat(r, GoalKind.LayersReceived));
        Assert.Equal(1, r.Engine.ExposureLayers);
        Assert.Empty(r.Engine.ExposureDrips);
        Assert.Empty(r.Host.Layers);
        Assert.Empty(r.Host.Creampies);
    }

    [Fact]
    public void SlappyModeStillPaysRealCreampieAndNeverTouchesCummy()
    {
        var r = SlappyExposureRig();
        var creampie = new ExposureEvent(Sender, "compat.pie1", "creampie", "Bob B", "W", "pussy", 60, false);
        r.BobClimaxes();
        Assert.Equal("accepted", r.Engine.ReportExposure(creampie, r.Now));
        Assert.Equal("duplicate", r.Engine.ReportExposure(creampie, r.Now));
        Assert.Equal(1, Stat(r, GoalKind.Creampies));
        Assert.Equal(1, r.Engine.ExposureDrips.Count);
        Assert.Empty(r.Host.Layers);
        Assert.Empty(r.Host.Creampies);
    }

    [Fact]
    public void ContactRhythmAndFinishAreAvailableWithoutCummy()
    {
        var r = new EngineRig();
        r.Save.PluginConsent.Allowed = true;
        r.Engine.UseSlappyExposures = true;
        r.Contact = EngineRig.In(ContactAim.Mouth, 60, 0.9);
        r.Run(21);

        Assert.Null(r.Engine.Picker);
        Assert.True(Stat(r, GoalKind.ContactSeconds) > 0);
        Assert.True(Stat(r, GoalKind.MouthSeconds) > 0);
        Assert.True(Stat(r, GoalKind.FastSeconds) > 0);
        Assert.True(Stat(r, GoalKind.DeepSeconds) > 0);
        Assert.Null(r.Engine.AskToFinish(r.Now, 20));
        Assert.Equal(FinishPhase.Asking, r.Engine.Finish.Phase);
        Assert.Empty(r.Host.Layers);
        Assert.Empty(r.Host.Creampies);
    }
}
