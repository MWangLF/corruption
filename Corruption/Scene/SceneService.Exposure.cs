using System;
using System.IO;
using System.Linq;
using Corruption.Core;
using Dalamud.Game.ClientState.Conditions;

namespace Corruption.Scene;

public sealed partial class SceneService
{
    private readonly Dalamud.Plugin.Ipc.ICallGateSubscriber<int> cummyVersion =
        Plugin.PluginInterface.GetIpcSubscriber<int>("Cummy.ApiVersion");
    private uint sampledTerritory;
    private bool sampled;
    internal ExposureSource EffectiveSource { get; private set; } = ExposureSource.Off;
    private bool UseCummy => EffectiveSource == ExposureSource.Cummy;

    private void OnTerritoryChanged(uint territory)
    {
        sampled = false;
        Engine?.ClearExposures();
    }

    private bool InTransition => Plugin.ClientState.IsGPosing || !Plugin.ClientState.IsLoggedIn
        || Plugin.Condition[ConditionFlag.BetweenAreas] || Plugin.Condition[ConditionFlag.BetweenAreas51];

    private void BindReceipts(SceneEngine engine, ulong id)
    {
        var directory = Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), "receipts");
        engine.TryRememberExposure = new ExposureReceipts(directory, id).Remember;
    }

    private (CummyPresence Presence, bool SenderLoaded) Providers()
    {
        var presence = CummyPresence.Unknown;
        var senderLoaded = false;
        try
        {
            var plugins = Plugin.PluginInterface.InstalledPlugins;
            senderLoaded = plugins.Any(p => p.IsLoaded && p.InternalName == "GrabbySlappyUI");
            var loaded = plugins.Any(p => p.IsLoaded && (p.InternalName.Contains("Cummy", StringComparison.OrdinalIgnoreCase)
                || p.Name.Contains("Cummy", StringComparison.OrdinalIgnoreCase)));
            if (cummyVersion.HasFunction)
            {
                if (cummy.IsAvailable && cummyVersion.InvokeFunc() > 0) presence = CummyPresence.Active;
            }
            else if (!loaded && !cummy.IsAvailable) presence = CummyPresence.Absent;
        }
        catch (Exception) { /* A disappearing provider must not turn into permission to fall back. */ }

        return (presence, senderLoaded);
    }

    // Slappy's independent v2 Breed-only path must also fail closed while Cummy owns the event.
    internal bool AllowSlappyBreed(PeerRecord source)
    {
        CheckSafeword();
        return !safewordHeld && sampled && !InTransition && sampledTerritory == Plugin.ClientState.TerritoryType
            && contentId != 0 && contentId == Plugin.PlayerState.ContentId && Plugin.ObjectTable.LocalPlayer is { } me
            && Engine?.SelfKey == LocalCharacter && Providers() is (CummyPresence.Absent, true) && Find(source, me) is not null;
    }

    internal bool ExposureProvidersAbsent { get; private set; }

    internal void RefreshSource(SceneEngine engine)
    {
        var (presence, senderLoaded) = Providers();
        ExposureProvidersAbsent = presence == CummyPresence.Absent && !senderLoaded;
        EffectiveSource = ExposureRouting.Resolve(settings.ExposureSource, presence, senderLoaded);
        engine.LayerOnPartnerClimax = settings.LayerOnPartnerClimax && EffectiveSource != ExposureSource.Off;
        engine.LayerSelfWhenAlone = settings.LayerSelfWhenAlone && UseCummy;
        engine.UseSlappyExposures = EffectiveSource == ExposureSource.Slappy && engine.Save.PluginConsent.Allowed
            && !safewordHeld && !engine.Save.Paused && !engine.Save.Hidden && !InTransition;
    }

    internal string ReportExposure(ExposureEvent e)
    {
        CheckSafeword();
        if (!sampled || InTransition || sampledTerritory != Plugin.ClientState.TerritoryType
            || Engine is not { } engine || contentId == 0 || Plugin.PlayerState.ContentId != contentId
            || Plugin.ObjectTable.LocalPlayer is not { } me || engine.SelfKey != LocalCharacter) return "unavailable";
        RefreshSource(engine);
        if (!engine.Save.PluginConsent.Allowed || engine.Save.Paused || engine.Save.Hidden || safewordHeld)
            return ApiOutcomes.NotAllowed;
        if (!engine.UseSlappyExposures) return "ignored";
        if (e.Kind is "layer" or "creampie")
        {
            var source = new PeerRecord { Name = e.SourceName, World = e.SourceWorld };
            if (Find(source, me) is null) return "ignored";
            var part = e.Kind == "creampie" ? CreampieAim.PartOf(e.Part) : e.Part;
            if (cummy.Blocked.Contains(part) || cummy.Blocked.Contains(e.Part)
                || (part.Length == 0 && cummy.Blocked.Count != 0)) return ApiOutcomes.NotAllowed;
        }
        return engine.ReportExposure(e, DateTime.UtcNow);
    }
}
