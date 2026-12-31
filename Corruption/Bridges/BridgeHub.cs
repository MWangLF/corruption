using System;
using System.Collections.Generic;
using System.Linq;
using Buttplug.Client;
using Corruption.Core;
using Corruption.Mods;
using Dalamud.Game.ClientState.Conditions;

namespace Corruption.Bridges;

/// Drives tier visuals, toys and Moodles from the engine. Each is off until the player turns it on, fails closed, and
/// never affects scenes. Framework thread.
public sealed class BridgeHub : IDisposable
{
    private readonly Settings settings;
    private readonly Dictionary<string, ToyController> toyControllers = new(StringComparer.Ordinal);

    /// Toys being tested, and until when.
    private readonly Dictionary<string, DateTime> toyTests = new(StringComparer.Ordinal);
    private ToyInput toyInput;
    private bool leftoversCleared;

    public GlamourerIpc Glamourer { get; }
    public TierVisualService Visuals { get; }
    public IntifaceService Toys { get; } = new();
    public MoodlesService Moodles { get; } = new();

    /// The growing pregnancy belly, drawn on the bones.
    public Game.BellyPose Belly { get; } = new();

    /// From the Debug page: a belly this big whatever the pregnancy says. Null follows the pregnancy.
    public float? BellyOverride { get; set; }

    /// The belly being drawn on the local character, 0 for none.
    public float BellyAmount { get; private set; }

    /// The most other players' bellies drawn at once, nearest first.
    private const int MaxOtherBellies = 24;

    /// Nearby players whose own Corruption draws a belly on them, from their tag, nearest first. Set before Update.
    public IReadOnlyList<Game.BellyPose.Target> OtherBellies { get; set; } = [];

    /// How many other players' bellies are being drawn.
    public int OthersDrawn { get; private set; }

    public BridgeHub(Settings settings, PenumbraIpc penumbra)
    {
        this.settings = settings;
        Glamourer = new GlamourerIpc();
        Visuals = new TierVisualService(Glamourer, penumbra);
        if (settings.ToysEnabled) Toys.Connect(settings.IntifaceAddress);
    }

    public void Dispose()
    {
        EndSession();
        Toys.Dispose();
        Belly.Dispose();
        Visuals.Dispose();
        Glamourer.Dispose();
    }

    /// What a toy is doing now, for Settings.
    public double ToyIntensity(string name) => toyControllers.TryGetValue(name, out var controller) ? controller.Current : 0;

    /// A toy's settings, to read. One that has never been changed has the defaults.
    public ToySettings SettingsOf(string name) => settings.Toys.TryGetValue(name, out var toy) ? toy : new ToySettings();

    /// This toy is set to movement but uses arousal, since there are no bones to see movement by.
    public bool ToyFallsBack(string name) => toyInput.Live && ToyMapping.FallsBack(toyInput, SettingsOf(name));

    /// Runs one toy at its own maximum for a second, to tell it from the others.
    public void TestToy(string name) => toyTests[name] = DateTime.UtcNow.AddSeconds(1);

    /// Every frame: toys follow the scene closely, and a stop goes out on the frame it's needed.
    public void UpdateToys(DateTime now, SceneEngine engine, ContactState contact)
    {
        if (!settings.ToysEnabled || !Toys.IsConnected)
        {
            toyControllers.Clear();
            return;
        }
        var save = engine.Save;
        var live = engine.IsVerified && !save.Paused && !save.Hidden;
        var climax = save.Paused || save.Hidden || engine.Exclusion != Exclusion.None ? null : engine.LastOwnClimaxUtc;
        var fighting = settings.ToysPauseInCombat && Plugin.Condition[ConditionFlag.InCombat];
        toyInput = new ToyInput(live, save.Arousal, contact, climax, settings.ToyMaxIntensity, settings.ToyClimax, fighting);
        if (save.Paused) toyTests.Clear();

        var changed = new List<(ButtplugClientDevice Device, double Intensity)>();
        var running = false;
        var toys = Toys.Toys;
        // A toy that went away starts over when it's back, since it isn't doing what it was last told.
        if (toyControllers.Count > toys.Count)
            foreach (var gone in toyControllers.Keys.Except(toys.Select(t => t.Name)).ToList()) toyControllers.Remove(gone);
        foreach (var (name, device) in toys)
        {
            var toy = SettingsOf(name);
            if (!toyControllers.TryGetValue(name, out var controller)) toyControllers[name] = controller = new ToyController();
            var top = ToyMapping.Top(toy, settings.ToyMaxIntensity);
            var testing = toyTests.TryGetValue(name, out var until) && now < until;
            var target = testing ? top : ToyMapping.Target(now, toyInput, toy);
            if (controller.Update(now, target, top, ToyMapping.IsFast(now, toyInput, toy)) is { } intensity) changed.Add((device, intensity));
            running |= controller.Current > 0;
        }
        if (changed.Count == 0) return;
        // With nothing left running, the protocol's own stop covers devices that came or went in between too.
        if (!running) Toys.StopAll();
        else foreach (var (device, intensity) in changed) Toys.Vibrate(device, intensity);
    }

    /// Once a second, after the engine's sample.
    public void Update(DateTime now, SceneEngine engine, string selfKey)
    {
        if (engine.IsExcluded)
        {
            Visuals.RemoveApplied();
            Moodles.RemoveAll();
            OtherBellies = [];
            SetBellies(0);
            return;
        }
        var save = engine.Save;
        Visuals.Update(now,
            settings.TierVisualsEnabled ? TierVisualPlan.Wanted(save, settings.RemoveVisualWhilePaused) : null,
            // The belly from the Pregnancy settings applies on its own; trimester visuals only while tier visuals are on.
            PregnancyVisualPlan.Wanted(save, now, settings.RemoveVisualWhilePaused, settings.TierVisualsEnabled));
        UpdateBelly(now, save);

        if (!settings.MoodlesEnabled) return;
        if (!leftoversCleared && Plugin.ObjectTable.LocalPlayer is not null)
        {
            Moodles.RemoveLeftovers();
            leftoversCleared = true;
        }
        var partner = engine.Status.Partner;
        // Cummy counts its layers; Slappy only says there's fluid, which shows as one.
        var layers = Math.Max(engine.LayersWorn, engine.IsMarked ? 1 : 0);
        var input = MoodlesPlan.WithPregnancy(new MoodlesInput(
            save.Setup is not null && !save.Hidden,
            save.Arousal,
            layers,
            engine.IsVerified,
            engine.Status.Watchers,
            partner is not null && engine.Bonds.PaysWith(partner.Key),
            Arousal.InRefractory(save, now),
            Progression.IsFading(save, now),
            Dripping: engine.DrippingHoles), save.Pregnancy, now);
        Moodles.Update(MoodlesPlan.Plan(input), selfKey, save.Arousal, layers, input.Father);
    }

    /// The growing belly is its own setting, and needs no other plugin: it's drawn on this character's bones.
    private void UpdateBelly(DateTime now, CharacterSave save)
    {
        Belly.ClothesShare = Math.Clamp(settings.BellyClothes, 0f, 1f);
        var amount = BellyOverride ?? (float)(BellyGrowth.Wanted(save, now, settings.GrowBelly, settings.RemoveVisualWhilePaused) * Math.Clamp(settings.BellySize, 0.5f, 3f));
        // Hidden shows nothing of Corruption to anyone, so nobody is told about the belly either.
        SetBellies(Math.Max(0, amount));
    }

    /// The local character's belly and, with the setting on, other players' from their tags.
    private void SetBellies(float own)
    {
        var list = new List<Game.BellyPose.Target>();
        if (own > 0 && Plugin.ObjectTable.LocalPlayer is { } me) list.Add(new Game.BellyPose.Target(me.ObjectIndex, me.EntityId, own));
        BellyAmount = list.Count > 0 ? own : 0;
        var others = settings.ShowOthersBellies ? OtherBellies.Take(MaxOtherBellies).ToList() : [];
        OthersDrawn = others.Count;
        list.AddRange(others);
        if (list.Count == 0 && !Belly.IsOn) return;
        Belly.Set(list);
    }

    private void NoBelly()
    {
        OtherBellies = [];
        SetBellies(0);
    }

    /// The belly to tell other clients about: what's drawn on the local character, unless they're hidden.
    public BellyTag? OwnBellyTag(CharacterSave save) => save.Hidden ? null : BellyTag.Of(BellyAmount);

    /// The safeword, hiding, or turning toys off: every device stops now, without waiting for a tick.
    public void StopToysNow()
    {
        Toys.StopAll();
        toyTests.Clear();
        foreach (var controller in toyControllers.Values) controller.Stopped();
    }

    public void SetToysEnabled(bool enabled)
    {
        settings.ToysEnabled = enabled;
        settings.Save();
        if (enabled) Toys.Connect(settings.IntifaceAddress);
        else
        {
            StopToysNow();
            Toys.Disconnect();
        }
    }

    public void SetMoodlesEnabled(bool enabled)
    {
        settings.MoodlesEnabled = enabled;
        settings.Save();
        if (!enabled) Moodles.RemoveAll();
    }

    public void SetTierVisualsEnabled(bool enabled)
    {
        settings.TierVisualsEnabled = enabled;
        settings.Save();
        // This takes the pregnancy belly off too; the next Update puts it back within a second.
        if (!enabled) Visuals.RemoveApplied();
    }

    /// Logout, a character change or unload: take off everything Corruption put on.
    public void EndSession()
    {
        StopToysNow();
        Moodles.RemoveAll();
        Visuals.RemoveApplied();
        BellyOverride = null;
        NoBelly();
        leftoversCleared = false;
    }
}
