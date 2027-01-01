using System.Numerics;

namespace Corruption.Core;

/// Who takes part in a scene beyond the pair, and what a group is worth.
public static class GroupCheck
{
    /// Another player with Corruption counts once they're in a known act, not paused, and right beside the local
    /// character or their partner. <paramref name="distanceToPartner"/> is null when it can't be measured.
    public static bool IsParticipant(PresenceTag tag, double distanceToMe, double? distanceToPartner, Balance b)
        => tag.Pose is not null && !tag.Paused
           && (distanceToMe <= b.SceneRangeYalms || distanceToPartner is { } d && d <= b.SceneRangeYalms);

    /// A scene is a group scene from three.
    public const int GroupFrom = 3;

    /// Each participant beyond the pair adds to a tick, up to the cap. 1 for a pair.
    public static double Factor(int participants, Balance b)
        => Math.Min(b.GroupFactorCap, 1 + b.XpPerGroupMember * Math.Max(0, participants - 2));
}

/// Several players nearby climaxing together. Each client decides for itself from the climax counts it sees.
public sealed class SharedMoment
{
    private readonly List<(string Key, DateTime At)> rises = [];
    private DateTime? own;

    /// A nearby player's climax count went up.
    public void NoteRise(string key, DateTime now) => rises.Add((key, now));

    /// The local character climaxed in a scene with a partner. One moment at a time.
    public void OwnClimax(DateTime now) => own ??= now;

    /// Once the window after the local climax has passed: how many others climaxed within it, before or after. Null
    /// while there's nothing to settle.
    public int? Settle(DateTime now, double windowSeconds)
    {
        rises.RemoveAll(r => (now - r.At).TotalSeconds > windowSeconds * 2 + 5);
        if (own is not { } mine || (now - mine).TotalSeconds < windowSeconds) return null;
        own = null;
        return rises.Where(r => Math.Abs((r.At - mine).TotalSeconds) <= windowSeconds)
            .Select(r => r.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count();
    }

    public void Reset()
    {
        rises.Clear();
        own = null;
    }
}

/// The fixed rules of watching a performer who's on stage.
public static class AudienceCheck
{
    /// On stage and in a known act, not paused.
    public static bool IsPerforming(bool onStage, PresenceTag tag) => onStage && tag.Pose is not null && !tag.Paused;

    /// The watcher's own view of it: the performer is their target and near, or close by and they face them. The same
    /// shape a scene uses to count its watchers, from the other side.
    public static bool IsWatching(Vector3 me, float myRotation, bool targetsPerformer, Vector3 performer, Balance b)
        => WatcherCheck.IsWatching(me, myRotation, targetsPerformer, performer, b);
}

/// One character's audience time today.
public static class AudienceBook
{
    /// The most performers remembered, as hashes.
    public const int MaxPerformers = 500;

    public static void Rollover(CharacterSave save, DateTime now)
    {
        if (save.AudienceDayUtc == now.Date) return;
        save.AudienceDayUtc = now.Date;
        save.AudienceSecondsToday = 0;
    }

    public static double SecondsLeft(CharacterSave save, DateTime now, Balance b)
    {
        Rollover(save, now);
        return Math.Max(0, b.AudienceDailyMinutes * 60 - save.AudienceSecondsToday);
    }

    /// Another second in the audience that earns.
    public static void Spend(CharacterSave save, DateTime now, double seconds = 1)
    {
        Rollover(save, now);
        save.AudienceSecondsToday += seconds;
        save.AudienceSeconds += seconds;
    }
}

/// Who the local character is watching from the audience, and the earning time left today.
public readonly record struct AudienceStatus(PeerRecord Performer, double SecondsLeft);
