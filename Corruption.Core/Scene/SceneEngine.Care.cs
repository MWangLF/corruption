namespace Corruption.Core;

/// During a pregnancy: Nurture, labour, kicks, belly rubs, check-ups and the bump tag.
public sealed partial class SceneEngine
{
    /// How close someone has to stand to rub a belly, feel a kick, or be with a carrier in labour.
    public const double BellyReachYalms = Labour.ReachYalms;

    /// How long between asks to rub someone's belly, and how long after one a rise in their rubs counts as this
    /// character's doing.
    public const double RubAskSeconds = 5;
    private const double RubAskCreditSeconds = 15;

    /// How long after a carrier's labour ends her birth can still turn up in her family tag.
    private const double BirthNewsSeconds = 15;

    private DateTime lastCareSample = DateTime.MinValue;
    private int labourCompany;

    /// Kicks and rubs this session, for the bump tag: people close by count their own from them going up.
    private int sessionKicks;
    private int sessionRubs;
    private string? lastBump;
    private bool bumpPublished;

    private int rubAsks;
    private string? rubAskTarget;
    private bool rubAskCredited;
    private DateTime lastRubAsk = DateTime.MinValue;
    private string? lastRubTag;
    private bool rubTagPublished;

    private readonly Dictionary<string, BumpTag> bumps = new(StringComparer.OrdinalIgnoreCase);
    private readonly SeenCounts rubAsksSeen = new();
    private readonly SeenCounts kicksSeen = new();
    private readonly SeenCounts rubsSeen = new();

    /// Carriers this character was told are in labour: the children they had then, and when their labour was seen over.
    private readonly Dictionary<string, (int Born, DateTime? Ended)> labourWatch = new(StringComparer.OrdinalIgnoreCase);

    public bool InLabour => Labour.IsOn(save.Pregnancy);

    /// Pushes labour needs now: one fewer with someone close.
    public int PushesNeeded => Labour.Needed(labourCompany > Labour.Alone);

    /// Who is close during labour: <see cref="Labour.Alone"/>, Someone or Close.
    public int LabourCompany => labourCompany;

    /// A nearby player's bump tag, or null when they send none.
    public BumpTag? BumpOf(PeerRecord player) => bumps.TryGetValue(player.Key, out var bump) ? bump : null;

    /// Every nearby player's bump tag, as of the last sample. For the Debug page.
    public IReadOnlyDictionary<string, BumpTag> Bumps => bumps;

    /// The father of the current pregnancy, or a bonded partner.
    private bool IsCloseTo(string key)
        => string.Equals(save.Pregnancy.FatherKey, key, StringComparison.OrdinalIgnoreCase) || Bonds.IsBondedWith(key);

    /// Nurture from anything but a push: none while paused.
    private double AddNurture(double amount) => save.Paused ? 0 : Nurture.Add(save.Pregnancy, amount);

    /// Once a second, before the birth is looked at: the day turning over, the milk coming in, and labour's clock
    /// and company.
    private void UpdateCare(DateTime now, IReadOnlyList<VisiblePlayer> visible)
    {
        var p = save.Pregnancy;
        // Only time logged in counts: a gap longer than a hitch is time away.
        var gap = lastCareSample == DateTime.MinValue ? 0 : (now - lastCareSample).TotalSeconds;
        var elapsed = gap is > 0 and <= 5 ? gap : 0;
        lastCareSample = now;
        labourCompany = Labour.Alone;
        if (!PregnancyBook.IsConfirmed(p)) return;
        Nurture.Rollover(p, now);
        // A pregnancy from before children were kept is one child, who can now be named.
        p.Expecting ??= [new ChildRecord()];
        if (!p.MilkComingTold && p.LactationEnabled && PregnancyBook.DaysPregnant(p, now) >= PregnancyBook.MilkComingDay)
        {
            p.MilkComingTold = true;
            host.Notify("你开始分泌初乳了，分娩后便会有奶水。");
            host.SaveProgress();
        }
        if (!Labour.IsOn(p)) return;

        foreach (var player in visible)
        {
            if (player.Distance > BellyReachYalms) continue;
            labourCompany = Math.Max(labourCompany, IsCloseTo(player.Player.Key) ? Labour.Close : Labour.Someone);
        }
        if (labourCompany > p.LabourCompanion)
        {
            // Once a labour: someone's being there, topped up when it turns out to be the father or a bonded partner.
            AddNurture(CompanionNurture(labourCompany) - CompanionNurture(p.LabourCompanion));
            p.LabourCompanion = labourCompany;
            host.Notify("你并不孤单。有人陪在身边时，分娩所需的用力次数会减少 1 次。");
            dirty = true;
        }
        Labour.Advance(p, elapsed);
    }

    private static double CompanionNurture(int rank)
        => rank >= Labour.Close ? Nurture.CloseCompanion : rank == Labour.Someone ? Nurture.Companion : 0;

    /// "Push" and `/corr push`. Null when it counted, otherwise why not. Works while paused.
    public string? Push(DateTime now)
    {
        if (IsExcluded) return SceneCheck.Describe(SceneFailure.Lalafell) + "。";
        var p = save.Pregnancy;
        switch (Labour.Push(p))
        {
            case Labour.PushResult.NotInLabour: return "你当前不在分娩中。";
            case Labour.PushResult.NotYet: return "还不到时候，请等待宫缩来临。";
            case Labour.PushResult.Already: return "这次宫缩你已经用过力了，请等待下一次。";
        }
        Nurture.Add(p, Nurture.Push);
        // Slappy & Grabby's squirt strains the body as it goes, which is the nearest thing to a push there is. It
        // needs a pussy, and it shows to others, so not while hidden.
        if (SlappyInUse && p.ShowPush && !save.Hidden && save.Anatomy != Anatomy.Penis) host.SlappyPush();
        var needed = PushesNeeded;
        if (p.LabourPushes >= needed)
        {
            Labour.Finish(p, true);
            UpdatePregnancy(now);
        }
        else host.Notify($"已用力 {p.LabourPushes}/{needed} 次。");
        host.SaveProgress();
        return null;
    }

    /// The verified tick: scene time toward Nurture, a queasy morning settling, and kicks.
    private void CareFromTick(DateTime now, PeerRecord? partner)
    {
        var p = save.Pregnancy;
        if (!PregnancyBook.IsConfirmed(p) || save.Paused) return;
        Nurture.SceneTime(p, now, balance.TickSeconds, partner is not null && IsCloseTo(partner.Key));
        if (Nurture.IsQueasy(p, now) && Nurture.SceneSecondsToday(p, now) >= Nurture.SettleSeconds) Settle(now);

        if (save.Hidden || Labour.IsOn(p) || PregnancyBook.DaysPregnant(p, now) < PregnancyBook.KickDay) return;
        if (p.KicksToday >= balance.KicksADay) return;
        if (p.LastKickUtc != default && (now - p.LastKickUtc).TotalSeconds < balance.KickGapSeconds) return;
        if (balance.KickChance <= 0 || random.NextDouble() >= balance.KickChance) return;
        Kick(now);
    }

    private void Kick(DateTime now)
    {
        var p = save.Pregnancy;
        Nurture.Rollover(p, now);
        p.Kicks++;
        p.KicksTotal++;
        p.KicksToday++;
        p.LastKickUtc = now;
        sessionKicks++;
        Nurture.Add(p, Nurture.Kick);
        host.Notify(PregnancyBook.ExpectsTwins(p) ? "双胞胎中的一个踢了你一下。" : "宝宝踢了你一下。");
        dirty = true;
    }

    /// A queasy morning settles: by five verified minutes today, or the day's craving.
    private void Settle(DateTime now)
    {
        var p = save.Pregnancy;
        p.SettledDay = Nurture.Day(now);
        Nurture.Add(p, Nurture.Settled);
        host.Notify("胃里舒服多了。今天剩余时间里兴奋度会增长得稍快一些。");
        dirty = true;
    }

    /// A met craving, by doing it or by a treat.
    private void CareFromCraving(DateTime now)
    {
        if (save.Paused || !PregnancyBook.IsConfirmed(save.Pregnancy)) return;
        Nurture.Add(save.Pregnancy, Nurture.Craving);
        if (Nurture.IsQueasy(save.Pregnancy, now)) Settle(now);
    }

    /// The glow in the second trimester while watched or in a group scene, and closeness in the third with the father
    /// or a bonded partner.
    private double TrimesterFactor(DateTime now, PeerRecord? partner)
    {
        var p = save.Pregnancy;
        if (!PregnancyBook.IsConfirmed(p)) return 1;
        return PregnancyBook.StageOf(p, now) switch
        {
            PregnancyStage.Second when watchers > 0 || IsGroupScene => PregnancyBook.GlowTickXp,
            PregnancyStage.Third when partner is not null && IsCloseTo(partner.Key) => PregnancyBook.ClosenessTickXp,
            _ => 1,
        };
    }

    /// "Rub your belly": once a UTC day, anywhere. Null when done, otherwise why not.
    public string? RubOwnBelly(DateTime now)
    {
        if (IsExcluded) return SceneCheck.Describe(SceneFailure.Lalafell) + "。";
        var p = save.Pregnancy;
        if (!PregnancyBook.IsConfirmed(p)) return PregnancyBook.NeedsConfirmed;
        if (save.Paused) return "当前已暂停。";
        var today = Nurture.Day(now);
        if (p.SelfRubDay == today) return "你今天已经摸过肚子了。";
        p.SelfRubDay = today;
        Nurture.Add(p, Nurture.SelfRub);
        host.Notify("你轻轻抚摸了自己的肚子。");
        host.BellyRubbed();
        host.SaveProgress();
        return null;
    }

    /// Whether this nearby player has a confirmed pregnancy and stands close enough. Whether they let it happen is
    /// theirs to say.
    public bool CanRub(PeerRecord player)
        => !save.Paused && !save.Hidden && !IsExcluded && save.Setup is not null && bumps.ContainsKey(player.Key)
            && reach.GetValueOrDefault(player.Key, double.MaxValue) <= BellyReachYalms;

    /// Asks to rub a nearby player's belly. Null when the ask went out, otherwise why not. Their own Corruption decides
    /// whether it happens.
    public string? RubOther(DateTime now, PeerRecord player)
    {
        if (IsExcluded) return SceneCheck.Describe(SceneFailure.Lalafell) + "。";
        if (save.Paused) return "当前已暂停。";
        if (save.Hidden) return "当前处于隐藏状态。";
        if (!bumps.ContainsKey(player.Key)) return $"{player.Name} 当前没有已确认的怀孕。";
        if (reach.GetValueOrDefault(player.Key, double.MaxValue) > BellyReachYalms) return $"{player.Name} 离得太远了。";
        if ((now - lastRubAsk).TotalSeconds < RubAskSeconds) return "请稍等片刻。";
        rubAsks = rubAsks % RubTag.MaxCount + 1;
        rubAskTarget = player.Key;
        rubAskCredited = false;
        lastRubAsk = now;
        return null;
    }

    /// Someone nearby asked to rub this character's belly. It happens when they're allowed and close. Each player
    /// counts once a day, and three rubs a day in all.
    private void BeRubbedBy(DateTime now, VisiblePlayer player)
    {
        var p = save.Pregnancy;
        if (!PregnancyBook.IsConfirmed(p) || save.Paused || save.Hidden || IsExcluded) return;
        if (player.Distance > BellyReachYalms) return;
        var key = player.Player.Key;
        var allowed = p.RubbedBy switch
        {
            MilkConsent.Anyone => true,
            MilkConsent.Partners => IsCloseTo(key)
                || (verified && !solo && string.Equals(Status.Partner?.Key, key, StringComparison.OrdinalIgnoreCase)),
            _ => false,
        };
        if (!allowed) return;
        Nurture.Rollover(p, now);
        if (p.RubsToday >= Nurture.RubsADay || !p.RubbedByToday.Add(key)) return;
        p.RubsToday++;
        p.RubsReceived++;
        sessionRubs++;
        Nurture.Add(p, Nurture.Rub);
        host.Notify($"{player.Player.Name} 抚摸了你的肚子。");
        host.SaveProgress();
    }

    /// Settings: whether a push in labour asks Slappy & Grabby for its squirt.
    /// How long labour runs for this character: nothing when they've turned labour off, which makes a due baby simply
    /// be born.
    private double LabourLength => save.Pregnancy.LabourEnabled ? balance.LabourSeconds : 0;

    /// Labour on or off. Turned off in the middle of one, the birth comes at once.
    public void SetLabour(bool on)
    {
        var p = save.Pregnancy;
        if (p.LabourEnabled == on) return;
        p.LabourEnabled = on;
        if (!on && Labour.IsOn(p)) Labour.Finish(p, false);
        host.SaveProgress();
    }

    public void SetShowPush(bool on)
    {
        if (save.Pregnancy.ShowPush == on) return;
        save.Pregnancy.ShowPush = on;
        host.SaveProgress();
    }

    /// Settings: who else may rub this character's belly.
    public void SetRubbedBy(MilkConsent who)
    {
        if (save.Pregnancy.RubbedBy == who) return;
        save.Pregnancy.RubbedBy = who;
        host.SaveProgress();
    }

    /// A Check-up: once a trimester. Null when it was had, otherwise why not.
    private string? HaveCheckUp(DateTime now)
    {
        var p = save.Pregnancy;
        if (PregnancyBook.CheckUpRefusal(p, now) is { } refusal) return refusal;
        if (save.Paused) return "当前已暂停。";
        var learned = PregnancyBook.CheckUp(p, now);
        Nurture.Add(p, Nurture.CheckUp);
        var traits = learned.Select(l => l.Trait).ToList();
        host.Notify(traits.Count == 0 ? "产检一切顺利，状态良好。"
            : PregnancyBook.ExpectsTwins(p) ? $"产检一切顺利。双胞胎遗传了父母的特质：{string.Join("、", traits)}。"
            : $"产检一切顺利。你的孩子遗传了父母的特质：{traits[0]}。");
        return null;
    }

    /// What this character's bump tag says now, or null for nothing to say.
    public BumpTag? OwnBumpAt(DateTime now)
    {
        var p = save.Pregnancy;
        if (!PregnancyBook.IsConfirmed(p) || save.Hidden || save.Setup is null || IsExcluded) return null;
        return BumpTag.Of(sessionKicks, sessionRubs, Labour.IsOn(p));
    }

    /// Written only when it changes, and gone when there's nothing to say.
    private void PublishBump(DateTime now)
    {
        var tag = OwnBumpAt(now)?.Format();
        if (tag == lastBump && bumpPublished == tag is not null) return;
        if (tag is null && !bumpPublished) return;
        if (!host.PublishBumpTag(tag)) return;
        lastBump = tag;
        bumpPublished = tag is not null;
    }

    /// The ask stays up for half a minute, then goes.
    private void PublishRub(DateTime now)
    {
        var asking = rubAskTarget is not null && !save.Paused && !save.Hidden && !IsExcluded
            && (now - lastRubAsk).TotalSeconds < RubTag.Seconds;
        var tag = asking ? new RubTag(BondHashes.Of(rubAskTarget!), rubAsks).Format() : null;
        if (tag == lastRubTag && rubTagPublished == tag is not null) return;
        if (tag is null && !rubTagPublished) return;
        if (!host.PublishRubTag(tag)) return;
        lastRubTag = tag;
        rubTagPublished = tag is not null;
    }

    /// Other players' bumps and asks. A kick is felt, and a rub this character asked for is counted, when the carrier's
    /// number goes up while she's in view; a number that was there when she came into view is no news. An ask to rub
    /// this character's belly has to appear while the asker is in view too.
    private void ReadCare(DateTime now, IReadOnlyList<VisiblePlayer> visible)
    {
        bumps.Clear();
        var mine = selfKey is null ? null : BondHashes.Of(selfKey);
        foreach (var player in visible)
        {
            var key = player.Player.Key;
            var asked = player.Rub?.Count ?? 0;
            if (rubAsksSeen.Changed(key, asked) && asked > 0 && player.Rub!.Value.Target == mine) BeRubbedBy(now, player);
            if (player.Bump is not { } bump) continue;
            bumps[key] = bump;
            var kicksBefore = kicksSeen.Before(key);
            var rubsBefore = rubsSeen.Before(key);
            kicksSeen.Changed(key, bump.Kicks);
            rubsSeen.Changed(key, bump.Rubs);
            var close = player.Distance <= BellyReachYalms;
            if (kicksBefore is { } kicks && bump.Kicks > kicks && close && !save.Paused && save.Setup is not null)
            {
                save.Pregnancy.KicksFelt++;
                host.Notify($"你感受到了 {player.Player.Name} 腹中宝宝的胎动。");
                dirty = true;
            }
            if (rubsBefore is { } rubs && bump.Rubs > rubs && !rubAskCredited && !save.Paused
                && string.Equals(rubAskTarget, key, StringComparison.OrdinalIgnoreCase)
                && (now - lastRubAsk).TotalSeconds <= RubAskCreditSeconds)
            {
                rubAskCredited = true;
                save.Pregnancy.RubsGiven++;
                host.Notify($"你抚摸了 {player.Player.Name} 的肚子。");
                dirty = true;
            }
            if (bump.Labour && close && !labourWatch.ContainsKey(key) && save.Setup is not null)
            {
                labourWatch[key] = (player.Kin?.Born ?? 0, null);
                host.Notify($"{player.Player.Name} 正在分娩。留在对方身边可以提供帮助。");
            }
        }
        rubAsksSeen.End();
        kicksSeen.End();
        rubsSeen.End();
        if (labourWatch.Count > 0) WatchLabours(now, visible);
    }

    /// The carriers this character was told are in labour: told again when their family tag shows the birth.
    private void WatchLabours(DateTime now, IReadOnlyList<VisiblePlayer> visible)
    {
        foreach (var (key, watch) in labourWatch.ToList())
        {
            var index = -1;
            for (var i = 0; i < visible.Count && index < 0; i++)
                if (string.Equals(visible[i].Player.Key, key, StringComparison.OrdinalIgnoreCase)) index = i;
            if (index < 0)
            {
                labourWatch.Remove(key);
                continue;
            }
            var player = visible[index];
            if (player.Bump is { Labour: true })
            {
                if (watch.Ended is not null) labourWatch[key] = (watch.Born, null);
                continue;
            }
            if ((player.Kin?.Born ?? 0) > watch.Born)
            {
                labourWatch.Remove(key);
                host.Notify($"{player.Player.Name} 顺利分娩了。");
                continue;
            }
            // The family tag can be a moment behind the bump tag. After that, the labour ended some other way.
            if (watch.Ended is not { } ended) labourWatch[key] = (watch.Born, now);
            else if ((now - ended).TotalSeconds > BirthNewsSeconds) labourWatch.Remove(key);
        }
    }

    // ── Debug ──────────────────────────────────────────────────────────────────

    /// The Debug page: Nurture set to a value, for a confirmed pregnancy.
    public void DebugNurture(double value)
    {
        if (!PregnancyBook.IsConfirmed(save.Pregnancy)) return;
        save.Pregnancy.Nurture = Math.Clamp(value, 0, Nurture.Max);
        host.SaveProgress();
    }

    /// The Debug page: the pregnancy is due now and labour starts, busy or not.
    public void DebugLabour(DateTime now)
    {
        var p = save.Pregnancy;
        if (!PregnancyBook.IsPregnant(p) || Labour.IsOn(p)) return;
        p.DueUtc = now;
        if (LabourLength > 0)
        {
            PregnancyBook.Confirm(p, now);
            Labour.Start(p, LabourLength);
        }
        host.SaveProgress();
    }

    /// The Debug page's test pregnancy: a new confirmed pregnancy <paramref name="days"/> along, in place of whatever
    /// was there, and already in labour when asked. It throws the old pregnancy state away, so the page only offers it
    /// while nothing is being saved.
    public void DebugPregnancyAt(DateTime now, PeerRecord father, double days, bool labour)
    {
        var breeds = save.Pregnancy.CanBreed;
        save.Pregnancy = new PregnancyState();
        PregnancyBook.Enable(save.Pregnancy, true, breeds, 4, now);
        var p = save.Pregnancy;
        PregnancyBook.Conceive(p, now, father.Key);
        ExpectChildren(father);
        PregnancyBook.Confirm(p, now);
        days = Math.Clamp(days, 0, PregnancyBook.DaysLong);
        p.ConceivedUtc = now.AddDays(-days);
        p.DueUtc = now.AddDays(PregnancyBook.DaysLong - days);
        if (labour && LabourLength > 0) Labour.Start(p, LabourLength);
    }

    /// The Debug page: the pregnancy is due now, and waits to be started as a real one does.
    public void DebugDue(DateTime now)
    {
        var p = save.Pregnancy;
        if (!PregnancyBook.IsPregnant(p) || Labour.IsOn(p)) return;
        p.DueUtc = now;
        host.SaveProgress();
    }

    /// The Debug page: labour's clock moved on to the next contraction opening.
    public void DebugContraction()
    {
        var p = save.Pregnancy;
        if (!Labour.IsOn(p)) return;
        Labour.Advance(p, Labour.UntilOpen(Labour.Elapsed(p)));
    }

    /// The Debug page: a kick now, whatever the day or the limits.
    public void DebugKick(DateTime now)
    {
        if (PregnancyBook.IsConfirmed(save.Pregnancy)) Kick(now);
    }
}
