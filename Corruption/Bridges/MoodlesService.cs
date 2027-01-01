using System;
using System.Collections.Generic;
using System.Linq;
using Corruption.Core;
using Dalamud.Game;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Plugin.Ipc;
using Lumina.Excel.Sheets;
using MoodleTuple = (int Version, System.Guid Id, int IconId, string Title, string Description, string CustomVfxPath,
    long ExpireTicks, int Type, int Stacks, int StackSteps, uint Modifiers, System.Guid ChainedStatus, int ChainTrigger,
    string Applier, string Dispeller, bool Permanent);

namespace Corruption.Bridges;

/// Corruption's statuses on the local player through Moodles, applied from data so nothing is added to the player's
/// Moodles library. Only statuses with Corruption's fixed IDs are ever touched. Framework thread.
public sealed class MoodlesService
{
    /// Moodles' status tuple version this matches, as in Oathbound.
    private const int TupleVersion = 2;

    private const int Positive = 0;
    private const int Negative = 1;
    private const int Special = 2;

    private static readonly Dictionary<MoodleKind, Guid> Ids = new()
    {
        [MoodleKind.Aroused] = new Guid("c0aa7105-0000-4c0e-9a11-000000000001"),
        [MoodleKind.Marked] = new Guid("c0aa7105-0000-4c0e-9a11-000000000002"),
        [MoodleKind.Watched] = new Guid("c0aa7105-0000-4c0e-9a11-000000000003"),
        [MoodleKind.Bonded] = new Guid("c0aa7105-0000-4c0e-9a11-000000000004"),
        [MoodleKind.Refractory] = new Guid("c0aa7105-0000-4c0e-9a11-000000000005"),
        [MoodleKind.Fading] = new Guid("c0aa7105-0000-4c0e-9a11-000000000006"),
        [MoodleKind.Fertile] = new Guid("c0aa7105-0000-4c0e-9a11-000000000007"),
        [MoodleKind.Pregnant] = new Guid("c0aa7105-0000-4c0e-9a11-000000000008"),
        [MoodleKind.Craving] = new Guid("c0aa7105-0000-4c0e-9a11-000000000009"),
        [MoodleKind.Unsatisfied] = new Guid("c0aa7105-0000-4c0e-9a11-00000000000a"),
        [MoodleKind.Recovering] = new Guid("c0aa7105-0000-4c0e-9a11-00000000000b"),
        [MoodleKind.Dripping] = new Guid("c0aa7105-0000-4c0e-9a11-00000000000c"),
        [MoodleKind.Lactating] = new Guid("c0aa7105-0000-4c0e-9a11-00000000000d"),
        [MoodleKind.InLabour] = new Guid("c0aa7105-0000-4c0e-9a11-00000000000e"),
    };

    /// Game statuses whose icons fit, in order of preference, looked up by English name.
    private static readonly Dictionary<MoodleKind, string[]> IconNames = new()
    {
        [MoodleKind.Aroused] = ["Seduced", "Infatuated", "Fervor", "Haste"],
        [MoodleKind.Marked] = ["Prey", "Vulnerability Up", "Weakness"],
        [MoodleKind.Watched] = ["Spotlight", "Watchful Eye", "Haste"],
        [MoodleKind.Bonded] = ["Dance Partner", "Closed Position", "Kardion"],
        [MoodleKind.Refractory] = ["Weakness", "Heavy", "Slow"],
        [MoodleKind.Fading] = ["Lethargy", "Slow", "Weakness"],
        [MoodleKind.Fertile] = ["Fertile", "Bloom", "Regen"],
        [MoodleKind.Pregnant] = ["Well Fed", "Protect", "Regen"],
        [MoodleKind.Craving] = ["Hungry", "Food Craving", "Haste"],
        [MoodleKind.Unsatisfied] = ["Weakness", "Heavy", "Slow"],
        [MoodleKind.Recovering] = ["Regen", "Rest", "Well Fed"],
        [MoodleKind.Lactating] = ["Well Fed", "Regen", "Protect"],
        [MoodleKind.InLabour] = ["Doom", "Countdown", "Well Fed"],
        [MoodleKind.Dripping] = ["Dropsy", "Soaked", "Wet", "Doused", "Water Resistance Down", "Sludge"],
    };

    private readonly ICallGateSubscriber<MoodleTuple, IPlayerCharacter, object> addByData;
    private readonly ICallGateSubscriber<Guid, IPlayerCharacter, object> remove;
    private readonly ICallGateSubscriber<List<MoodleTuple>> clientStatuses;
    /// What's on now: the level, and the extra text that can change without it (the Pregnant status's father).
    private readonly Dictionary<MoodleKind, (int Level, string? Extra)> applied = [];
    private Dictionary<MoodleKind, int>? icons;
    private bool checkedOnce;
    private DateTime lastResync;

    /// How often to look for statuses Moodles took off by itself, as it does entering a duty.
    private static readonly TimeSpan ResyncEvery = TimeSpan.FromSeconds(5);

    public MoodlesService()
    {
        var pi = Plugin.PluginInterface;
        addByData = pi.GetIpcSubscriber<MoodleTuple, IPlayerCharacter, object>("Moodles.AddOrUpdateMoodleByDataByPlayerV2");
        remove = pi.GetIpcSubscriber<Guid, IPlayerCharacter, object>("Moodles.RemoveMoodleByPlayerV2");
        clientStatuses = pi.GetIpcSubscriber<List<MoodleTuple>>("Moodles.GetClientStatusManagerInfoV2");
    }

    public bool IsAvailable
    {
        get
        {
            try { clientStatuses.InvokeFunc(); return true; }
            catch { return false; }
        }
    }

    /// Why statuses aren't showing, for Settings. Null when they are, or nothing has been tried.
    public string? Problem { get; private set; }

    public int AppliedCount => applied.Count;

    /// Sends only what changed between the plan and what's on now. Only the level counts, so the Aroused percentage
    /// doesn't re-send every tick, except that a new father re-sends the Pregnant status.
    public void Update(IReadOnlyDictionary<MoodleKind, int> plan, string applier, double arousal, int layers, string? father)
    {
        if (plan.Count == 0 && applied.Count == 0) return;
        if (Plugin.ObjectTable.LocalPlayer is not { } me) return;

        try
        {
            Resync();
            foreach (var kind in applied.Keys.Where(k => !plan.ContainsKey(k)).ToList())
            {
                remove.InvokeAction(Ids[kind], me);
                applied.Remove(kind);
            }
            var added = false;
            foreach (var (kind, level) in plan)
            {
                var extra = kind == MoodleKind.Pregnant ? father : null;
                if (applied.TryGetValue(kind, out var was) && was == (level, extra)) continue;
                addByData.InvokeAction(Tuple(kind, level, applier, arousal, layers, father), me);
                applied[kind] = (level, extra);
                added = true;
            }
            if (added && !checkedOnce) CheckAccepted();
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning($"Moodles 调用失败：{ex.Message}");
            Problem = "Moodles 不可用，或是 Corruption 不认识的版本。";
            applied.Clear();
        }
    }

    /// Puts one of Corruption's statuses on with a chosen icon, for the Debug tab's icon browser. The next plan update
    /// replaces it with the real one, or takes it off if it doesn't apply.
    public void Preview(MoodleKind kind, int level, int icon, string applier)
    {
        if (Plugin.ObjectTable.LocalPlayer is not { } me) return;
        try
        {
            addByData.InvokeAction(Tuple(kind, level, applier, 0, level, null, icon), me);
            applied[kind] = (-1, null);
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning($"Moodles 预览失败：{ex.Message}");
        }
    }

    /// Moodles takes statuses off by itself, such as in duties, without telling us. Outside a duty, forget any of ours
    /// it no longer has, so this update puts them back. Inside one, leave them off rather than fight it.
    private void Resync()
    {
        if (applied.Count == 0 || !checkedOnce) return;
        var now = DateTime.UtcNow;
        if (now - lastResync < ResyncEvery) return;
        lastResync = now;
        if (Plugin.Condition[ConditionFlag.BoundByDuty] || Plugin.Condition[ConditionFlag.BetweenAreas]) return;
        var active = clientStatuses.InvokeFunc().Select(s => s.Id).ToHashSet();
        foreach (var kind in applied.Keys.Where(k => !active.Contains(Ids[k])).ToList())
        {
            Plugin.Log.Debug($"Moodles 中已没有 {kind}，正在重新应用。");
            applied.Remove(kind);
        }
    }

    /// Moodles drops statuses quietly when other plugins aren't allowed, so look once after the first apply.
    private void CheckAccepted()
    {
        checkedOnce = true;
        var active = clientStatuses.InvokeFunc().Select(s => s.Id).ToHashSet();
        if (applied.Keys.Any(k => active.Contains(Ids[k])))
        {
            Problem = null;
            return;
        }
        Problem = "Moodles 没有接受 Corruption 的状态。在 Moodles 设置里开启「允许其他插件应用 Moodles」。";
        applied.Clear();
    }

    /// Statuses with Corruption's IDs left from an earlier session, such as after a crash or a logout that came too late
    /// to remove them.
    public void RemoveLeftovers()
    {
        if (Plugin.ObjectTable.LocalPlayer is not { } me) return;
        try
        {
            var ours = Ids.Values.ToHashSet();
            foreach (var id in clientStatuses.InvokeFunc().Select(s => s.Id).Where(ours.Contains))
                remove.InvokeAction(id, me);
        }
        catch (Exception ex) { Plugin.Log.Debug($"Moodles 残留检查失败： {ex.Message}"); }
    }

    /// Takes off every status Corruption put on, and nothing else.
    public void RemoveAll()
    {
        checkedOnce = false;
        if (applied.Count == 0 || Plugin.ObjectTable.LocalPlayer is not { } me)
        {
            applied.Clear();
            return;
        }
        foreach (var kind in applied.Keys)
        {
            try { remove.InvokeAction(Ids[kind], me); }
            catch (Exception ex) { Plugin.Log.Debug($"Moodles 移除失败： {ex.Message}"); }
        }
        applied.Clear();
    }

    private MoodleTuple Tuple(MoodleKind kind, int level, string applier, double arousal, int layers, string? father,
        int? icon = null)
    {
        var (title, description, type) = kind switch
        {
            MoodleKind.Aroused => ($"兴奋 {Roman(level)}", $"兴奋度达 {PlateComposer.ArousalNumber(arousal)}%.", Special),
            MoodleKind.Marked => AsSpecial(CumStatusText.Layers(layers)),
            MoodleKind.Watched => ("被观看", "有人正在看着这个场景。", Positive),
            MoodleKind.Bonded => ("羁绊", "正与羁绊伙伴处于场景中。", Positive),
            MoodleKind.Refractory => ("不应期", "高潮后正在恢复。", Negative),
            MoodleKind.Fading => ("消退中", "堕落正在消退。", Negative),
            MoodleKind.Fertile => ("易孕期", "身体已准备好受孕。", Special),
            MoodleKind.Pregnant => ($"已怀孕：{(level == 1 ? "孕早期" : level == 2 ? "孕中期" : "孕晚期")}", MoodlesPlan.PregnantDescription(father), Positive),
            MoodleKind.InLabour => ("分娩中", "宝宝快要出生了。", Special),
            MoodleKind.Craving => ("嘴馋", "渴望只有场景才能给予的东西。", Special),
            MoodleKind.Unsatisfied => ("未满足", "昨天的嘴馋没有满足。", Negative),
            MoodleKind.Dripping => AsSpecial(CumStatusText.Creampie(level)),
            MoodleKind.Lactating => level >= MoodlesPlan.MilkFull
                ? ("涨奶", "胸部已经胀满，等待挤奶。", Special)
                : ("泌乳中", "产后正在泌乳。", Positive),
            _ => ("恢复中", "分娩后正在恢复。", Positive),
        };
        return (TupleVersion, Ids[kind], icon ?? IconFor(kind), title, description, "", -1L, type, 1, 0, 0u, Guid.Empty, 0,
            applier, "", false);
    }

    private static (string, string, int) AsSpecial((string Title, string Description) text) => (text.Title, text.Description, Special);

    private static string Roman(int step) => step switch { 1 => "I", 2 => "II", 3 => "III", 4 => "IV", _ => "V" };

    private int IconFor(MoodleKind kind)
    {
        icons ??= ResolveIcons();
        return icons.TryGetValue(kind, out var icon) ? icon : 0;
    }

    /// The game status icons picked by eye for the two cum statuses, with the Debug tab's icon browser. 0 means not
    /// picked yet, so the name candidates apply. Every client sends the same id, so everyone sees the same icon.
    private static readonly Dictionary<MoodleKind, int> PinnedIcons = new()
    {
        // "Honey-glazed": thick golden goo dripping down.
        [MoodleKind.Marked] = 215583,
        // "Drenched": a water droplet with a splash.
        [MoodleKind.Dripping] = 215814,
    };

    /// A pinned icon when the game still has it, else, as Oathbound's ResolveIconIds, the first named status that
    /// exists, falling back to any status with an icon. Many statuses share a name with different icons, which is why
    /// the cum statuses are pinned.
    private static Dictionary<MoodleKind, int> ResolveIcons()
    {
        var result = new Dictionary<MoodleKind, int>();
        try
        {
            var sheet = Plugin.DataManager.GetExcelSheet<Status>(ClientLanguage.English);
            var byName = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
            var all = new HashSet<uint>();
            foreach (var row in sheet)
            {
                if (row.Icon == 0) continue;
                all.Add(row.Icon);
                byName.TryAdd(row.Name.ExtractText(), row.Icon);
            }
            var fallback = byName.Values.FirstOrDefault();
            foreach (var (kind, names) in IconNames)
            {
                if (PinnedIcons.GetValueOrDefault(kind) is > 0 and var pinned)
                {
                    if (all.Contains((uint)pinned))
                    {
                        result[kind] = pinned;
                        continue;
                    }
                    Plugin.Log.Warning($"Moodles：固定的 {kind} icon {pinned} 已不再是状态图标；改用它的名称列表。在调试页的图标浏览器里另选一个。");
                }
                var icon = names.Select(n => byName.GetValueOrDefault(n)).FirstOrDefault(i => i != 0);
                result[kind] = (int)(icon != 0 ? icon : fallback);
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning($"没能读取状态图标： {ex.Message}");
        }
        return result;
    }
}
