namespace Corruption.Core;

/// Scenes with more than two, the stage and its audience, and shared moments.
public sealed partial class SceneEngine
{
    // ── Group scenes ───────────────────────────────────────────────────────────

    /// The other participants this second: in an act beside the pair, the partner left out.
    private readonly List<PeerRecord> groupOthers = [];
    private readonly HashSet<string> groupKeys = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<DateTime> groupCredits = [];

    /// Everyone taking part in the verified scene, the local character and partner included. 0 without a scene with a partner.
    public int GroupSize => groupPair ? groupKeys.Count + 2 : 0;

    /// A verified scene with a partner is running, whether or not anyone else joined.
    private bool groupPair;

    public bool IsGroupScene => GroupSize >= GroupCheck.GroupFrom;

    /// A participant in the local character's scene other than the partner, as of the last sample. They aren't watchers.
    public bool IsParticipant(string name, string world) => groupKeys.Contains($"{name}@{world}");

    private void UpdateGroup(IReadOnlyList<VisiblePlayer> visible, PeerRecord? partner)
    {
        groupOthers.Clear();
        groupKeys.Clear();
        groupPair = verified && !solo && partner is not null;
        if (!groupPair) return;
        var partnerAt = visible.FirstOrDefault(v => v.Player.Key == partner!.Key).Position;
        foreach (var player in visible)
        {
            if (string.Equals(player.Player.Key, partner!.Key, StringComparison.OrdinalIgnoreCase)) continue;
            double? toPartner = partnerAt is { } p && player.Position is { } at ? System.Numerics.Vector3.Distance(p, at) : null;
            if (!GroupCheck.IsParticipant(player.Tag, player.Distance, toPartner, balance)) continue;
            groupOthers.Add(player.Player);
            groupKeys.Add(player.Player.Key);
        }
    }

    /// A verified second: the group's size and time go on the records.
    private void NoteGroup()
    {
        if (!IsGroupScene) return;
        var size = GroupSize;
        if (size > save.PeakGroup)
        {
            save.PeakGroup = size;
            dirty = true;
        }
        if (tally is null) return;
        tally.GroupSeconds++;
        tally.PeakGroup = Math.Max(tally.PeakGroup, size);
    }

    /// Another participant's climax: half of what the partner's would pay, and nothing else. Nothing lands, nothing can
    /// be conceived, and it isn't the partner's for goals or finishing together.
    private void CreditParticipantClimax(DateTime now, PeerRecord peer)
    {
        if (save.Paused || (now - lastTickUtc).TotalSeconds > balance.PartnerClimaxRecencySeconds) return;
        if (lastClimaxCredit.TryGetValue(peer.Key, out var last)
            && (now - last).TotalSeconds < balance.PartnerClimaxLimitSeconds) return;
        groupCredits.RemoveAll(t => (now - t).TotalSeconds >= 60);
        if (groupCredits.Count >= balance.GroupClimaxesPerMinute) return;

        lastClimaxCredit[peer.Key] = now;
        groupCredits.Add(now);
        save.GroupClimaxes++;
        if (tally is not null) tally.GroupClimaxes++;
        GiveXp(balance.ClimaxXp * (ModifierBook.For(save).PartnerClimaxShare ?? balance.PartnerClimaxShare) * balance.GroupClimaxShare);
        host.Notify($"{peer.Name} climaxed beside you.");
    }

    // ── Shared moments ─────────────────────────────────────────────────────────

    private readonly SharedMoment shared = new();

    /// Twenty seconds after the local climax: enough others climaxing around it makes a shared moment.
    private void SettleSharedMoment(DateTime now)
    {
        if (shared.Settle(now, balance.SharedMomentSeconds) is not { } others || others < balance.SharedMomentMinOthers) return;
        save.SharedMoments++;
        save.PeakShared = Math.Max(save.PeakShared, others);
        if (tally is not null) tally.SharedMoments++;
        var who = others == 1 ? "1 other" : $"{others} others";
        var pays = !save.Paused && (now - save.LastSharedPaidUtc).TotalMinutes >= balance.SharedMomentGapMinutes;
        if (pays)
        {
            save.LastSharedPaidUtc = now;
            var sins = (int)balance.SharedMomentSins;
            GiveXp(balance.SharedMomentXp * Math.Min(others, balance.SharedMomentMaxOthers));
            Sins.Earn(save.Wallet, sins);
            host.Notify($"You shared a moment with {who}. +{sins} Sins.");
        }
        else host.Notify($"You shared a moment with {who}.");
        host.SaveProgress();
    }

    // ── The stage and its audience ─────────────────────────────────────────────

    /// On stage this session: people watching can earn as the audience. Never saved.
    public bool OnStage { get; private set; }

    private bool stagePublished;
    private readonly HashSet<string> onStage = new(StringComparer.OrdinalIgnoreCase);
    private double audienceTick;

    /// Who the local character is watching from the audience, null when they aren't.
    public AudienceStatus? Audience { get; private set; }

    /// `/corr stage` and the HUD button. Says what happened.
    public string ToggleStage()
    {
        if (OnStage)
        {
            OnStage = false;
            return "You've left the stage.";
        }
        if (IsExcluded) return SceneCheck.Describe(SceneFailure.Lalafell) + ".";
        if (save.Setup is null) return "Finish your profile setup first.";
        if (save.Paused) return "You're paused. /corr resume first.";
        if (save.Hidden) return "You're hidden, so nobody could see you're on stage.";
        OnStage = true;
        return "You're on stage. Players with Corruption who watch you earn a little. /corr stage again to leave.";
    }

    private void PublishStage()
    {
        if (OnStage && (save.Paused || save.Hidden || save.Setup is null)) OnStage = false;
        if (OnStage == stagePublished) return;
        if (host.PublishStageTag(OnStage ? StageTag.Value : null)) stagePublished = OnStage;
    }

    /// Once a second. In the audience means watching a performer with no scene of one's own.
    private void UpdateAudience(DateTime now, in SceneSample sample)
    {
        var key = sample.Performer?.Key;
        var performing = key is not null && !verified && save.Setup is not null && !save.Paused && !save.Hidden
            && sample.Visible.Any(v => string.Equals(v.Player.Key, key, StringComparison.OrdinalIgnoreCase) && AudienceCheck.IsPerforming(v.OnStage, v.Tag));
        if (!performing)
        {
            Audience = null;
            audienceTick = 0;
            return;
        }
        var left = AudienceBook.SecondsLeft(save, now, balance);
        Audience = new AudienceStatus(sample.Performer!, left);
        if (left <= 0)
        {
            audienceTick = 0;
            return;
        }
        AudienceBook.Spend(save, now);
        Audience = new AudienceStatus(sample.Performer!, Math.Max(0, left - 1));
        if (save.Performers.Count < AudienceBook.MaxPerformers) save.Performers.Add(BondHashes.Of(key!));
        dirty = true;
        if (++audienceTick < balance.TickSeconds) return;
        audienceTick = 0;

        // A quarter of a plain tick: the character's own tier and the difficulty, and nothing about who's around.
        var tier = Progression.TierOf(save.Level);
        GiveXp(balance.TickXp * (1 + balance.XpPerOwnTier * (int)tier) * balance.AudienceTickShare);
        if (save.Arousal < balance.AudienceArousalCap)
        {
            var gain = Arousal.Gain(tier, 0, Arousal.InRefractory(save, now), balance) * (save.Setup?.ArousalGain ?? 1) * balance.AudienceArousalShare;
            save.Arousal = Math.Min(balance.AudienceArousalCap, save.Arousal + gain);
        }
        save.ArousalAnchorUtc = now;
    }
}
