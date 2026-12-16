using System.Security.Cryptography;
using System.Text;

namespace Corruption.Core;

public sealed partial class SceneEngine
{
    private bool useSlappyExposures;

    /// Selected by the host before sampling tags and receiving IPC. Never infer it from a missing Cummy answer.
    public bool UseSlappyExposures
    {
        get => useSlappyExposures;
        set
        {
            if (useSlappyExposures == value) return;
            useSlappyExposures = value;
            ClearExposures();
            picker.Reset();
            landingWait.Clear();
            soloAim = null;
        }
    }

    /// The host binds this to the current character's compatibility store. Reserve the fingerprint before any effects.
    /// Return false for a replay and throw on storage failure. Without a store the engine remembers this session only.
    public Func<string, DateTime, bool>? TryRememberExposure { get; set; }
    private readonly HashSet<string> sessionExposures = [];

    private readonly Dictionary<string, int> exposureParts = [];
    private readonly Dictionary<string, DateTime> exposureDrips = [];
    private DateTime exposureClock;
    private bool paidExposureLayer;

    public int ExposureLayers { get; private set; }
    public IReadOnlyDictionary<string, int> ExposureParts => exposureParts.AsReadOnly();
    public IReadOnlyDictionary<string, int> ExposureDrips => exposureDrips.ToDictionary(
        d => d.Key, d => (int)Math.Ceiling((d.Value - exposureClock).TotalSeconds));

    // A tag carries no event id. Pair at most one real hit with one already credited climax from that same partner.
    // A null part denotes the tag. An empty string is a real surface hit on an unknown part.
    private readonly record struct ExposureMatch(DateTime At, string? Part, bool Refreshed = false, DateTime Until = default);
    private readonly Dictionary<string, ExposureMatch> pendingExposures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> creditedDrips = [];
    private static readonly TimeSpan ExposureMatchWindow = TimeSpan.FromSeconds(10);

    private bool CanReceiveExposure => UseSlappyExposures && save.Setup is not null && !string.IsNullOrEmpty(selfKey)
        && save.PluginConsent.Allowed && !save.Paused && !save.Hidden && LayerOnPartnerClimax;

    /// Drops only transient Slappy state. Neither replay protection, shared cooldowns nor Cummy state are reset.
    public void ClearExposures()
    {
        ExposureLayers = 0;
        exposureParts.Clear();
        exposureDrips.Clear();
        creditedDrips.Clear();
        pendingExposures.Clear();
        paidExposureLayer = false;
        goals.ExposureCreampies = UseSlappyExposures ? false : null;
    }

    private bool ExposureBlocked(string part) => blocked is { Count: > 0 }
        && (part.Length == 0 || blocked.Contains(part) || (part is CreampieAim.Pussy or CreampieAim.Ass && blocked.Contains(CreampieAim.PartOf(part))));

    private void UpdateExposures(DateTime now)
    {
        if (!UseSlappyExposures) return;
        if (!CanReceiveExposure)
        {
            ClearExposures();
            return;
        }
        exposureClock = now;
        foreach (var (part, until) in exposureDrips)
            if (now >= until || ExposureBlocked(part)) exposureDrips.Remove(part);
        foreach (var (part, until) in creditedDrips)
            if (now >= until || !exposureDrips.ContainsKey(part)) creditedDrips.Remove(part);
        foreach (var (key, match) in pendingExposures)
            if (now < match.At || now - match.At > ExposureMatchWindow || match.Part is { } p && ExposureBlocked(p))
                pendingExposures.Remove(key);
        if (blocked is not { Count: > 0 }) return;
        // Unknown hits cannot be attributed safely once any part is blocked.
        foreach (var part in blocked) exposureParts.Remove(part);
        ExposureLayers = exposureParts.Values.Sum();
    }

    /// Accepts validated v1 events. The host checks provider availability, sender and live game state first.
    public string ReportExposure(ExposureEvent e, DateTime now)
    {
        if (!UseSlappyExposures) return "ignored";
        if (e is null || !e.IsValid()) return "invalid";
        UpdateExposures(now);
        if (save.Setup is null || string.IsNullOrEmpty(selfKey)) return "unavailable";
        if (!save.PluginConsent.Allowed || save.Paused || save.Hidden) return ApiOutcomes.NotAllowed;
        if (!LayerOnPartnerClimax) return "ignored";
        var peer = new PeerRecord { Name = e.SourceName, World = e.SourceWorld };
        if (e.Kind is "layer" or "creampie")
        {
            if (string.Equals(peer.Key, selfKey, StringComparison.OrdinalIgnoreCase) || ExposureBlocked(e.Part)) return "ignored";
            if (tags.TryGetValue(peer.Key, out var tag) && tag.Paused) return "ignored";
        }

        // Only a digest leaves the engine. The source follows PeerRecord's case rule, the event id is opaque.
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{peer.Key.ToUpperInvariant()}\0{e.EventId}")));
        try
        {
            if (!(TryRememberExposure?.Invoke(fingerprint, now) ?? sessionExposures.Add(fingerprint))) return "duplicate";
        }
        catch (Exception) { return ApiOutcomes.Error; }

        switch (e.Kind)
        {
            case "reset":
                ClearExposures();
                break;
            case "clean":
                ExposureLayers = 0;
                exposureParts.Clear();
                break;
            case "drip-end":
                exposureDrips.Remove(e.Part);
                creditedDrips.Remove(e.Part);
                break;
            case "layer":
                ExposureLayers++;
                if (e.Part.Length > 0) exposureParts[e.Part] = exposureParts.GetValueOrDefault(e.Part) + 1;
                MatchExposure(now, peer, new ExposureMatch(now, e.Part));
                break;
            case "creampie":
                var refreshed = exposureDrips.ContainsKey(e.Part);
                var until = now.AddSeconds(e.RemainingSeconds);
                exposureDrips[e.Part] = until;
                if (e.AllowBreed && e.Part == CreampieAim.Pussy) BreedFromPlugin(now, peer, e.Plugin);
                MatchExposure(now, peer, new ExposureMatch(now, e.Part, refreshed, until));
                break;
            default:
                return "invalid";
        }
        return Logged(now, e.Plugin, $"ReportExposure {e.Kind}", "accepted");
    }

    private void MatchExposure(DateTime now, PeerRecord peer, ExposureMatch? hit)
    {
        if (!CanReceiveExposure || !RecentPartner(now, peer)) return;
        if (!pendingExposures.TryGetValue(peer.Key, out var previous))
        {
            pendingExposures[peer.Key] = hit ?? new ExposureMatch(now, null);
            return;
        }
        if ((previous.Part is null) == (hit is null)) return;
        pendingExposures.Remove(peer.Key);
        var landed = hit ?? previous;
        if (landed.Part is not { } part || ExposureBlocked(part)) return;
        if (part is CreampieAim.Pussy or CreampieAim.Ass)
        {
            goals.ExposureCreampies = true;
            if (landed.Until > now && exposureDrips.TryGetValue(part, out var until) && until == landed.Until)
            {
                creditedDrips[part] = until;
                if (creditedDrips.Count == 2) save.BothWays = 1;
            }
            PayCreampie(peer, part, landed.Refreshed);
        }
        else
        {
            paidExposureLayer = true;
            PayLayer();
        }
    }
}
