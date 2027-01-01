using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Core;
using Corruption.Scene;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;

namespace Corruption.Windows;

/// Status and timers, prestige, bonds and the bridges.
public sealed partial class MainWindow
{
    private static readonly string[] VisualKindNames = ["清除", "Glamourer 设计", "Penumbra 模组"];
    private static readonly Tier[] VisualTiers = Enum.GetValues<Tier>().Where(t => t != Tier.Pure).ToArray();

    private bool confirmingPrestige;
    private int visualTier;
    private int visualKind;
    private string visualFilter = "";
    private Dictionary<string, string>? modList;
    private DateTime modListRead = DateTime.MinValue;

    // ── Profile: status and timers ───────────────────────────────────────────

    private void DrawStatusCard(SceneEngine engine)
    {
        var save = engine.Save;
        var now = DateTime.UtcNow;
        var status = ProfileTimers.StatusOf(save, engine.Status.State, now);
        var times = ProfileTimers.Compute(save, now);
        var (name, color) = status switch
        {
            ProfileStatus.Earning => ("收益中", Theme.Good),
            ProfileStatus.Waiting => ("等待中", Theme.Warning),
            ProfileStatus.Paused => ("已暂停", Theme.Danger),
            ProfileStatus.Hidden => ("隐藏中", Theme.Muted),
            ProfileStatus.Fading => ("消退中", Theme.Warning),
            ProfileStatus.NeedsSetup => ("需要设置", Theme.Muted),
            _ => ("空闲", Theme.VioletSoft),
        };

        Theme.CardBox("status", () =>
        {
            Theme.Heading(FontAwesomeIcon.Clock, "状态");
            ImGui.SameLine();
            Theme.StatusPill(name, color);

            Theme.Icon(FontAwesomeIcon.Heart, Theme.PinkSoft);
            ImGui.SameLine();
            if (times.SinceLastScene is { } since) ImGui.TextUnformatted($"上次场景：{ProfileTimers.Describe(since)}前");
            else Theme.MutedText("设置后还没有场景");

            Theme.Icon(FontAwesomeIcon.HourglassHalf, times.Fading ? Theme.Warning : Theme.Violet);
            ImGui.SameLine();
            if (times.DecayOff) Theme.MutedText("衰减已关闭：你的堕落永不消退");
            else if (times.Fading && times.UntilNextFade is { } next)
                ImGui.TextColored(Theme.Warning, $"消退中。距下次消退还有 {ProfileTimers.Describe(next)}，进行场景会中断消退。");
            else if (times.UntilDecay is { } until) ImGui.TextUnformatted($"衰减还剩 {ProfileTimers.Describe(until)}");
            else Theme.MutedText("衰减从你第一次场景之后开始");
            if (times.AbsolvedFor is { } absolved)
            {
                Theme.Icon(FontAwesomeIcon.Dove, Theme.Good);
                ImGui.SameLine();
                ImGui.TextColored(Theme.Good, $"赦免剩余 {ProfileTimers.Describe(absolved)}：期间不会消退");
            }

            var wallet = save.Wallet;
            Theme.Icon(FontAwesomeIcon.Gem, Theme.PinkSoft);
            ImGui.SameLine();
            ImGui.TextUnformatted($"{wallet.Sins} Sins");
            ImGui.SameLine();
            Theme.MutedWrapped(wallet.CheckInStreak > 1
                ? $"已连续签到 {wallet.CheckInStreak} 天。场景每分钟给予 1 Sins。"
                : "场景每分钟给予 1 Sins。");
        }, stripe: color);
    }

    // ── Profile: prestige ────────────────────────────────────────────────────

    private void DrawPrestigeCard(SceneEngine engine)
    {
        var save = engine.Save;
        var atCap = save.Level >= balance.LevelCap;
        if (save.Prestige == 0 && !atCap) return;

        Theme.CardBox("prestige", () =>
        {
            Theme.Heading(FontAwesomeIcon.Star, "转生");
            if (save.Prestige > 0)
            {
                Theme.Pill(PrestigeRules.Label(save.Prestige, balance.StarsWithBonus), Theme.Warning);
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
                var bonus = PrestigeRules.Factor(save.Prestige, balance) - 1;
                Theme.MutedText(save.Prestige > balance.StarsWithBonus
                    ? $"+{bonus:P0} 经验值，已是星星能给的上限。其余只是装饰。"
                    : $"每跳经验永久 +{bonus:P0}。");
            }
            if (!atCap) return;

            Theme.MutedWrapped("回到 1 级重来，清空经验值和兴奋度，换一颗星和永久 +5% 经验值。你的统计、成就、连续天数、设置和羁绊都保留。");
            if (!confirmingPrestige)
            {
                if (Theme.PrimaryButton(FontAwesomeIcon.Star, "转生")) confirmingPrestige = true;
                return;
            }
            ImGui.TextColored(Theme.Warning, "现在回到 1 级？");
            if (Theme.DangerButton(FontAwesomeIcon.Star, "是的，转生"))
            {
                if (engine.Prestige(DateTime.UtcNow) is { } refusal) Notifier.Info(refusal);
                confirmingPrestige = false;
            }
            ImGui.SameLine();
            if (ImGui.Button("取消##prestige")) confirmingPrestige = false;
        }, stripe: Theme.Warning);
    }

    // ── Nearby: bonds ────────────────────────────────────────────────────────

    private static string NameOf(string key) => key.Split('@')[0];

    /// Every bond and request, even when they aren't nearby. Each levels on its own.
    private void DrawBondCard(SceneEngine engine)
    {
        var entries = engine.Bonds.Entries;
        if (entries.Count == 0) return;

        Theme.CardBox("bond", () =>
        {
            Theme.Heading(FontAwesomeIcon.Link, $"羁绊 ({entries.Count}/{BondBook.MaxBonds})");
            foreach (var bond in entries.ToList())
            {
                ImGui.PushID(bond.Key);
                ImGui.AlignTextToFramePadding();
                if (bond.Formed)
                {
                    ImGui.TextColored(Theme.PinkSoft, NameOf(bond.Key));
                    ImGui.SameLine();
                    Theme.Pill($"羁绊等级 {bond.Level}", Theme.Pink);
                }
                else ImGui.TextUnformatted($"等待 {NameOf(bond.Key)} 回应羁绊");
                var label = bond.Formed ? "解除羁绊" : "撤回";
                Theme.AlignRight(Theme.IconButtonWidth(FontAwesomeIcon.Unlink, label));
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Unlink, label)) engine.Unbond(bond.Key);
                if (bond.Formed)
                {
                    for (var unlocked = 1; unlocked <= bond.Level; unlocked++)
                    {
                        Theme.Icon(FontAwesomeIcon.Heart, Theme.Pink);
                        ImGui.SameLine();
                        ImGui.TextUnformatted(BondLevels.QuirkOf(unlocked));
                    }
                    if (BondLevels.UntilNext(bond.Seconds) is { } next)
                    {
                        Theme.Icon(FontAwesomeIcon.Lock, Theme.Faint);
                        ImGui.SameLine();
                        Theme.MutedWrapped($"再一起经历 {ProfileTimers.Describe(next)} 的共同场景即可升至 {bond.Level + 1} 级：{BondLevels.QuirkOf(bond.Level + 1)}");
                    }
                }
                ImGui.PopID();
            }
            Theme.MutedWrapped("每个羁绊按共处时间单独升级，其效果只对对应伙伴生效。");
        }, stripe: Theme.Pink);
    }

    private void DrawBondRow(SceneEngine engine, VisiblePlayer nearby)
    {
        var key = nearby.Player.Key;
        var bonds = engine.Bonds;
        if (bonds.IsBondedWith(key))
        {
            Theme.Pill(nearby.Extra is null ? "羁绊（对方的 Corruption 无法显示羁绊）" : "已结羁绊", Theme.Pink);
            return;
        }
        if (bonds.IsRequesting(key))
        {
            Theme.Pill("已请求羁绊，等待中", Theme.PinkSoft);
            return;
        }
        if (nearby.Extra is null) return;

        var wants = bonds.WantsToBond.Contains(key);
        if (wants)
        {
            ImGui.TextColored(Theme.PinkSoft, "想和你结羁绊");
            ImGui.SameLine();
        }
        if (bonds.IsFull)
        {
            Theme.MutedText($"你已有 {BondBook.MaxBonds} 个羁绊或请求");
            return;
        }
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Link, wants ? $"回应羁绊##{key}" : $"结为羁绊##{key}")
            && engine.RequestBond(nearby.Player) is { } refusal)
            Notifier.Info(refusal);
    }

    // ── Settings: bridges ────────────────────────────────────────────────────

    /// What other plugins may do through Corruption's plugin API, per character, and who has tried this session.
    private void DrawOtherPlugins(SceneEngine engine)
    {
        var consent = engine.Save.PluginConsent;
        Theme.CardBox("otherPlugins", () =>
        {
            Theme.Heading(FontAwesomeIcon.Plug, "其他插件");
            Theme.MutedWrapped("其他插件始终可以通过 Corruption 的 plugin API 读取你的等级、兴奋度、场景、周期和怀孕。开启此项后它们也能对你起作用。默认关闭，仅对本角色生效。");
            var allowed = consent.Allowed;
            if (ImGui.Checkbox("允许其他插件控制 Corruption", ref allowed))
            {
                consent.Allowed = allowed;
                scene.SaveProgress();
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("插件可以像指定玩家那样播种你、让伙伴的高潮总是内射你的阴道、改变你的兴奋度（每次最多 25，每分钟 60），也可以让你像 /corr climax 那样高潮。你的怀孕设置、道具和 Cummy 屏蔽仍然起决定作用。");

            if (engine.ForcesCreampies)
                ImGui.TextColored(Theme.Warning, $"始终开启内射，按 {string.Join(", ", engine.CreampieForcers)}：你在场景中的高潮会灌满伙伴的阴道，并可能让其怀孕。");

            var calls = engine.PluginCalls;
            if (calls.Count == 0)
            {
                Theme.MutedText("本次会话没有任何插件尝试过。");
                return;
            }
            Theme.MutedText("本次会话：");
            foreach (var call in calls)
                Theme.MutedText($"{call.AtUtc.ToLocalTime():HH:mm:ss}  {call.Plugin}: {call.Call}, {call.Outcome}");
        });
    }

    private void DrawTierVisuals(SceneEngine engine)
    {
        var save = engine.Save;
        Theme.CardBox("visuals", () =>
        {
            Theme.Heading(FontAwesomeIcon.Magic, "层级外观");
            var enabled = settings.TierVisualsEnabled;
            if (ImGui.Checkbox("更改我在各层级的外观", ref enabled)) bridges.SetTierVisualsEnabled(enabled);
            ImGui.SameLine();
            var paused = settings.RemoveVisualWhilePaused;
            if (ImGui.Checkbox("暂停时移除", ref paused))
            {
                settings.RemoveVisualWhilePaused = paused;
                settings.Save();
            }
            Theme.MutedWrapped("已同步的玩家看到这些，就像看到你外观的其他变化一样，无论他们有没有装 Corruption。");

            var visuals = bridges.Visuals;
            if (visuals.Problem is { } problem) ImGui.TextColored(Theme.Warning, problem);
            else if (visuals.Applied is not null)
                Theme.MutedText(visuals.Superseded
                    ? $"当前: {visuals.AppliedText}。此后有别的东西改了你的外观，所以 Corruption 不会撤销它。"
                    : $"当前: {visuals.AppliedText}");

            var slots = VisualSlots(save);
            foreach (var slot in slots)
            {
                slot.Store.TryGetValue(slot.Key, out var choice);
                ImGui.TextColored(slot.Color, slot.Label);
                ImGui.SameLine(150 * Scale);
                Theme.MutedWrapped(VisualSet.Describe(choice));
            }
            if (save.Pregnancy.Enabled && save.Pregnancy.CanCarry)
                Theme.MutedWrapped("某个孕期的外观会在你处于该孕期时叠在层级外观之上，取代怀孕设置里的孕肚，分娩时卸下。");

            ImGuiHelpers.ScaledDummy(2f);
            var names = slots.Select(slot => slot.Label).ToArray();
            ImGui.SetNextItemWidth(160 * Scale);
            if (ImGui.Combo("要更改的外观", ref visualTier, names, names.Length)) visualFilter = "";
            var editing = slots[Math.Clamp(visualTier, 0, slots.Count - 1)];
            if (Theme.Choice("visualKind", VisualKindNames, ref visualKind)) visualFilter = "";

            switch (visualKind)
            {
                case 0:
                    if (editing.Store.ContainsKey(editing.Key) && ImGui.Button($"清除「{editing.Label}」的全部外观选择"))
                        SetVisual(editing, null);
                    Theme.MutedWrapped("每个外观槽位都可以同时组合 1 个 Glamourer 设计和任意数量的 Penumbra 模组。");
                    break;
                case 1:
                    DrawDesignPicker(editing, ref visualFilter);
                    break;
                default:
                    DrawModPicker(editing, ref visualFilter);
                    break;
            }
        });
    }

    /// Somewhere a visual can be chosen: a tier, or a trimester.
    private sealed record VisualSlot(Dictionary<string, TierVisual> Store, string Key, string Label, Vector4 Color);

    private static List<VisualSlot> VisualSlots(CharacterSave save)
    {
        var slots = VisualTiers.Select(t => new VisualSlot(save.TierVisuals, t.ToString(), Progression.TierName(t), Theme.TierColor(t))).ToList();
        if (save.Pregnancy.Enabled && save.Pregnancy.CanCarry)
            foreach (var trimester in PregnancyVisualPlan.Keys)
                slots.Add(new VisualSlot(save.Pregnancy.Visuals, trimester, trimester switch { "First" => "孕早期", "Second" => "孕中期", _ => "孕晚期" }, Theme.Pink));
        return slots;
    }

    private void SetVisual(VisualSlot slot, TierVisual? visual)
    {
        if (visual is null) slot.Store.Remove(slot.Key);
        else slot.Store[slot.Key] = visual;
        scene.SaveProgress();
    }

    /// One design at a time: picking another replaces it, and picking the chosen one again takes it off. The slot's
    /// mods stay.
    private void DrawDesignPicker(VisualSlot slot, ref string filter)
    {
        if (!bridges.Glamourer.IsAvailable)
        {
            ImGui.TextColored(Theme.Warning, "Glamourer 不可用。已保存的选择会保留，等它恢复后使用。");
            return;
        }
        slot.Store.TryGetValue(slot.Key, out var set);
        var current = VisualSet.Design(set);
        Theme.MutedWrapped(current is null
            ? "选择一个设计，它会与该外观槽位已选中的所有模组一起生效。"
            : $"已启用：{current.Name}。再次点击可取消；该外观已选的模组会保留。");
        ImGui.SetNextItemWidth(220 * Scale);
        ImGui.InputTextWithHint("##designFilter", "搜索设计", ref filter, 64);
        if (!ImGui.BeginListBox("##designs", new Vector2(-1, 140 * Scale))) return;
        foreach (var design in bridges.Glamourer.Designs())
        {
            if (filter.Length > 0 && !design.Path.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
            var selected = current is not null && current.DesignId == design.Id;
            if (ImGui.Selectable($"{design.Path}##{design.Id}", selected))
                SetVisual(slot, VisualSet.WithDesign(set, selected ? null : new TierVisual { Kind = VisualKind.Glamourer, DesignId = design.Id, Name = design.Name }));
        }
        ImGui.EndListBox();
    }

    /// Any number of mods: clicking one adds it, and clicking a chosen one takes it off. Each chosen mod has its own
    /// options below the list. The slot's design stays.
    private void DrawModPicker(VisualSlot slot, ref string filter)
    {
        if (!penumbra.IsAvailable)
        {
            ImGui.TextColored(Theme.Warning, "Penumbra 不可用。已保存的选择会保留，等它恢复后使用。");
            return;
        }
        if (modList is null || DateTime.UtcNow - modListRead > TimeSpan.FromSeconds(30))
        {
            modList = penumbra.TryGetModList() ?? [];
            modListRead = DateTime.UtcNow;
        }

        slot.Store.TryGetValue(slot.Key, out var set);
        var chosen = VisualSet.Mods(set);
        Theme.MutedWrapped("点击模组即可添加，点击已选中的模组即可移除。可以同时选择多个模组，并与设计一同生效。");
        ImGui.SetNextItemWidth(220 * Scale);
        ImGui.InputTextWithHint("##modFilter", "搜索模组", ref filter, 64);
        var changed = false;
        if (ImGui.BeginListBox("##mods", new Vector2(-1, 140 * Scale)))
        {
            foreach (var (directory, name) in modList.OrderBy(m => m.Value, StringComparer.OrdinalIgnoreCase))
            {
                if (filter.Length > 0 && !name.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
                var selected = chosen.Any(m => m.ModDirectory == directory);
                if (!ImGui.Selectable($"{name}##{directory}", selected)) continue;
                SetVisual(slot, selected
                    ? VisualSet.WithoutMod(set, directory)
                    : VisualSet.WithMod(set, new TierVisual { Kind = VisualKind.Penumbra, ModDirectory = directory, Name = name }));
                changed = true;
                break;
            }
            ImGui.EndListBox();
        }
        // The set just changed: what's below would draw the old one, so it waits for the next frame.
        if (changed) return;

        foreach (var mod in chosen)
        {
            ImGui.PushID(mod.ModDirectory);
            ImGuiHelpers.ScaledDummy(2f);
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(slot.Color, mod.Name);
            ImGui.SameLine();
            var removed = ImGui.SmallButton("移除");
            if (removed) SetVisual(slot, VisualSet.WithoutMod(set, mod.ModDirectory));
            else DrawModOptions(slot, set, mod);
            ImGui.PopID();
            if (removed) return;
        }
    }

    /// One chosen mod's option groups.
    private void DrawModOptions(VisualSlot slot, TierVisual? set, TierVisual mod)
    {
        if (penumbra.TryGetGroups(mod.ModDirectory) is not { } groups) return;
        if (groups.Count == 0) Theme.MutedText("此 mod 没有选项：直接开启即可。");
        foreach (var (group, options) in groups)
        {
            if (options.Length == 0) continue;
            mod.Options.TryGetValue(group, out var picked);
            ImGui.SetNextItemWidth(220 * Scale);
            if (!ImGui.BeginCombo(group, picked ?? "(保持现状)")) continue;
            if (ImGui.Selectable("(保持现状)", picked is null))
            {
                var copy = VisualSet.Alone(mod);
                copy.Options.Remove(group);
                SetVisual(slot, VisualSet.WithMod(set, copy));
            }
            foreach (var option in options)
            {
                if (!ImGui.Selectable(option, option == picked)) continue;
                var copy = VisualSet.Alone(mod);
                copy.Options[group] = option;
                SetVisual(slot, VisualSet.WithMod(set, copy));
            }
            ImGui.EndCombo();
        }
    }

    private static readonly string[] AnatomyNames = ["未设置", "阴茎", "阴道", "两者"];

    private static readonly string[] ClimaxEffectNames = ["Slappy & Grabby", "Cummy", "两者并用"];

    /// Which of the two plugins Corruption works with, or both, and their own settings.
    private void DrawClimaxEffectSettings(SceneEngine engine)
    {
        Theme.CardBox("climaxEffects", () =>
        {
            Theme.Heading(FontAwesomeIcon.Heart, "联动插件");
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("Corruption 联动对象");
            ImGui.SameLine();
            var effect = (int)settings.ClimaxEffect;
            if (Theme.Choice("climaxEffect", ClimaxEffectNames, ref effect))
            {
                settings.ClimaxEffect = (ClimaxEffect)effect;
                settings.Save();
            }
            Theme.MutedWrapped("Slappy & Grabby 会在角色身上展示高潮与内射，Corruption 负责判断伙伴高潮是否在体内，且 Slappy 链接会计入场景。Cummy 会在伙伴高潮落点为你叠层，支持舔净、全身涂满与自身内射判定。「两者并用」同时启用两者：由 Slappy & Grabby 展示高潮并计入链接场景，由 Cummy 负责叠层与内射判定（仅在 Cummy 不可用时由 Corruption 自行判定）。未选择的联动即便已安装也不会被调用。");
            if (settings.ClimaxEffect != ClimaxEffect.Slappy)
                ImGui.TextColored(cummy.CanLayerSelf ? Theme.Good : Theme.Warning, $"Cummy：{cummy.Status}");
            if (settings.ClimaxEffect == ClimaxEffect.Cummy) return;
            ImGui.TextColored(slappy.IsAvailable ? Theme.Good : Theme.Warning, $"Slappy & Grabby：{slappy.Status}");
            SlappyNotice.Draw(slappy, settings, "settings");

            ImGuiHelpers.ScaledDummy(2f);
            var links = settings.StartSlappyLinks;
            if (ImGui.Checkbox("场景中自动发起 Slappy 链接", ref links))
            {
                settings.StartSlappyLinks = links;
                settings.Save();
            }
            Theme.MutedWrapped("当你进入场景伙伴体内时，Corruption 会向 Slappy 请求在该部位建立一次链接，并在场景结束或触发安全词时结束。对方需为你已配对的 Slappy 伙伴，且仍受 Slappy 自身权限约束。建立链接也会告知对方的 Corruption 你的高潮落在哪个部位。");
            if (slappy.LastRefusal is { } refusal) ImGui.TextColored(Theme.Warning, $"Slappy 上次回复：{refusal}");

            ImGuiHelpers.ScaledDummy(2f);
            var linkScenes = settings.CountSlappyLinks;
            if (ImGui.Checkbox("将 Slappy 链接计入场景", ref linkScenes))
            {
                settings.CountSlappyLinks = linkScenes;
                settings.Save();
            }
            Theme.MutedWrapped("与其他玩家保持中的 Slappy 链接会直接算作你的场景，不限表情动作，对方也无需安装 Corruption。当对方射入你体内且 Slappy 显示已灌满时，会判定为对方高潮；再次内射需先排出或清理才会被识别。对方需同样运行 Corruption 才会获得收益。");

            ImGuiHelpers.ScaledDummy(2f);
            ImGui.TextUnformatted("接受内射部位");
            var pussy = settings.TakePussyCreampies;
            if (ImGui.Checkbox("阴道##takePussy", ref pussy))
            {
                settings.TakePussyCreampies = pussy;
                settings.Save();
            }
            ImGui.SameLine();
            var ass = settings.TakeAssCreampies;
            if (ImGui.Checkbox("后穴##takeAss", ref ass))
            {
                settings.TakeAssCreampies = ass;
                settings.Save();
            }
            Theme.MutedWrapped("关闭某个部位即可拒绝该部位内射：不会获得内射经验，也不会因此受孕。");

            ImGuiHelpers.ScaledDummy(2f);
            var choose = settings.ChooseClimaxLanding;
            if (ImGui.Checkbox("选择高潮内射部位", ref choose))
            {
                settings.ChooseClimaxLanding = choose;
                settings.Save();
            }
            Theme.MutedWrapped("在可能处于伙伴体内时高潮后，可在 10 秒内选择射入的部位。对方是否接受仍由对方设置决定。未选择则按双方身体位置自动落点。");
            DrawAnatomyChoice(engine);
        });
    }

    private void DrawAnatomyChoice(SceneEngine engine)
    {
        ImGuiHelpers.ScaledDummy(2f);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("你的生理");
        ImGui.SameLine();
        var anatomy = (int)engine.Save.Anatomy;
        if (Theme.Choice("anatomy", AnatomyNames, ref anatomy)) engine.SetAnatomy((Anatomy)anatomy);
        Theme.MutedWrapped("你高潮时，伙伴的客户端从这里瞄准：你的阴茎顶端或你的阴道。选「两者」时都由阴茎射出。未设置则按你骨架的骨骼来猜，而骨架可能同时带有两者，即使你的身体只显示一种。");
    }

    /// Cummy's own settings, only while it's chosen.
    private void DrawCummySettings(SceneEngine engine)
    {
        if (settings.ClimaxEffect == ClimaxEffect.Slappy) return;
        Theme.CardBox("cummy", () =>
        {
            Theme.Heading(FontAwesomeIcon.Tint, "Cummy");
            var layer = settings.LayerOnPartnerClimax;
            if (ImGui.Checkbox("伙伴高潮时获得叠层", ref layer))
            {
                settings.LayerOnPartnerClimax = layer;
                settings.Save();
            }
            Theme.MutedWrapped("你自己的 Cummy 会在场景伙伴的高潮计入时，按伙伴选择的位置叠层；对方没有选择时，落在其身体当时所在的位置。无需配对，你在 Cummy 里屏蔽的部位仍会被跳过。");
            var choose = settings.ChooseClimaxLanding;
            if (ImGui.Checkbox("选择高潮落点", ref choose))
            {
                settings.ChooseClimaxLanding = choose;
                settings.Save();
            }
            Theme.MutedWrapped("高潮后，你可以在 10 秒内选择落在伙伴身上或体内的位置。由对方自己的 Cummy 执行，因此对方的屏蔽仍然生效。未选择或对方版本较旧时，落点取决于你们身体当时的位置。");
            var self = settings.LayerSelfWhenAlone;
            if (ImGui.Checkbox("独自高潮时给自己叠层", ref self))
            {
                settings.LayerSelfWhenAlone = self;
                settings.Save();
            }
            Theme.MutedWrapped("单人场景里，你的高潮会落在你自己身上：有阴道则落在胯部，否则落在最靠近性器的部位，通常是手。");
            if (!cummy.CanLayerSelf) ImGui.TextColored(Theme.Warning, cummy.Status);
            DrawAnatomyChoice(engine);
        });
    }

    private void DrawToys()
    {
        var toys = bridges.Toys;
        Theme.CardBox("toys", () =>
        {
            Theme.Heading(FontAwesomeIcon.Heartbeat, "玩具");
            var enabled = settings.ToysEnabled;
            if (ImGui.Checkbox("场景中振动玩具", ref enabled)) bridges.SetToysEnabled(enabled);
            Theme.MutedWrapped("通过 Intiface Central。场景中每台玩具可以跟随你的兴奋度、你与伙伴的动作或两者中较强的一项，高潮时会接管 3 秒。安全词会立刻让它们停下。");

            var address = settings.IntifaceAddress;
            ImGui.SetNextItemWidth(220 * Scale);
            if (ImGui.InputText("Intiface 地址", ref address, 128))
            {
                settings.IntifaceAddress = address.Trim();
                settings.Save();
            }

            var max = settings.ToyMaxIntensity * 100f;
            ImGui.SetNextItemWidth(220 * Scale);
            if (ImGui.SliderFloat("最大强度", ref max, 5f, 100f, "%.0f%%"))
            {
                settings.ToyMaxIntensity = max / 100f;
                settings.Save();
            }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("不超过每台玩具自身的量程：任何输出都不会超过该上限。");

            ImGui.AlignTextToFramePadding();
            Theme.MutedText("高潮模式");
            ImGui.SameLine(110 * Scale);
            var climax = (int)settings.ToyClimax;
            if (Theme.Choice("toyClimax", ToyClimaxNames, ref climax))
            {
                settings.ToyClimax = (ToyClimax)climax;
                settings.Save();
            }
            var combat = settings.ToysPauseInCombat;
            if (ImGui.Checkbox("战斗中停止玩具", ref combat))
            {
                settings.ToysPauseInCombat = combat;
                settings.Save();
            }

            if (!settings.ToysEnabled) return;
            if (toys.IsConnected)
            {
                Theme.StatusPill("已连接", Theme.Good);
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
                Theme.MutedWrapped($"{(toys.Toys.Count == 0 ? "没有可振动的玩具。请在 Intiface Central 中开启一个并重新扫描。" : toys.Toys.Count == 1 ? "1 台玩具" : $"{toys.Toys.Count} 台玩具")}");
                foreach (var (name, _) in toys.Toys) DrawToy(name);
            }
            else if (toys.IsConnecting)
            {
                Theme.StatusPill("连接中", Theme.Warning);
            }
            else
            {
                Theme.StatusPill("无法连接", Theme.Danger);
                ImGui.SameLine();
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Redo, "重试")) toys.Connect(settings.IntifaceAddress);
                Theme.MutedWrapped(toys.LastError is { } error
                    ? $"Intiface Central 在运行吗？服务器启动了吗？（{error}）"
                    : "Intiface Central 在运行吗？服务器启动了吗？");
            }
        });
    }

    private static readonly string[] ToyClimaxNames = ["持续", "脉冲"];
    private static readonly string[] ToySourceNames = ["兴奋度", "动作", "两者"];
    private static readonly string[] ToyDirectionNames = ["任意方向", "被进入", "进入"];
    private static readonly string[] ToyCurveNames = ["柔和", "均匀", "强烈"];

    /// One toy: what it does now, and its own settings, saved under its name the first time one changes.
    private void DrawToy(string name)
    {
        var toy = bridges.SettingsOf(name);
        var changed = false;
        ImGui.PushID(name);

        var enabled = toy.Enabled;
        if (ImGui.Checkbox(name, ref enabled)) (toy.Enabled, changed) = (enabled, true);
        ImGui.SameLine();
        Theme.MutedText($"当前 {bridges.ToyIntensity(name):P0}");
        ImGui.SameLine();
        if (ImGui.SmallButton("测试")) bridges.TestToy(name);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("仅让这台玩具以自身最大强度运行一秒。");

        if (toy.Enabled)
        {
            ImGui.Indent();
            var source = (int)toy.Source;
            ImGui.SetNextItemWidth(110 * Scale);
            if (ImGui.Combo("跟随", ref source, ToySourceNames, ToySourceNames.Length)) (toy.Source, changed) = ((ToySource)source, true);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("动作指的是你与伙伴进入的深度和速度，需要双方都有 IVCS 骨骼。\n「两者」会跟随较强的一项。");
            if (toy.Source != ToySource.Arousal)
            {
                ImGui.SameLine();
                var direction = (int)toy.Direction;
                ImGui.SetNextItemWidth(130 * Scale);
                if (ImGui.Combo("##direction", ref direction, ToyDirectionNames, ToyDirectionNames.Length)) (toy.Direction, changed) = ((ToyDirection)direction, true);
                if (bridges.ToyFallsBack(name))
                    ImGui.TextColored(Theme.Warning, "暂时跟随兴奋度：你或伙伴的一方没有可用于识别动作的 IVCS 骨骼。");
            }
            var curve = (int)toy.Curve;
            ImGui.SetNextItemWidth(110 * Scale);
            if (ImGui.Combo("响应", ref curve, ToyCurveNames, ToyCurveNames.Length)) (toy.Curve, changed) = ((ToyCurve)curve, true);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("柔和会在末端才升高；强烈会提前升高。");
            ImGui.SameLine();
            var (low, high) = (toy.Min * 100f, toy.Max * 100f);
            ImGui.SetNextItemWidth(170 * Scale);
            if (ImGui.DragFloatRange2("范围", ref low, ref high, 1f, 0f, 100f, "%.0f%%", "%.0f%%", ImGuiSliderFlags.AlwaysClamp))
                (toy.Min, toy.Max, changed) = (low / 100f, high / 100f, true);
            ImGui.Unindent();
        }

        ImGui.PopID();
        if (!changed) return;
        settings.Toys[name] = toy;
        settings.Save();
    }

    private void DrawMoodles()
    {
        var moodles = bridges.Moodles;
        Theme.CardBox("moodles", () =>
        {
            Theme.Heading(FontAwesomeIcon.Smile, "Moodles");
            var enabled = settings.MoodlesEnabled;
            if (ImGui.Checkbox("在我的角色上显示状态", ref enabled)) bridges.SetMoodlesEnabled(enabled);
            Theme.MutedWrapped("兴奋、标记、被观看、羁绊、不应期和消退，以及开启怀孕后的：易孕、已怀孕、分娩中、嘴馋、未满足、泌乳中/涨奶和恢复中，各在其生效期间显示。已同步且装了 Moodles 的玩家能看到，「已怀孕」会写出父亲的名字。你的其他 Moodles 永远不会被改动。");
            if (!settings.MoodlesEnabled) return;
            if (!moodles.IsAvailable) ImGui.TextColored(Theme.Warning, "Moodles 不可用。");
            else if (moodles.Problem is { } problem) ImGui.TextColored(Theme.Warning, problem);
            else Theme.MutedText(moodles.AppliedCount == 1 ? "1 个状态生效" : $"{moodles.AppliedCount} 个状态正生效");
        });
    }

#if DEBUG
    // ── Debug: the simulated player's extra tag ──────────────────────────────

    private int debugStars;

    private int debugPersona;

    private void DrawSimulatedExtra(SceneEngine engine)
    {
        // The simulated player's personality, for chemistry and the Nearby card. "None" is a client without personas.
        var names = PersonaCatalog.Personalities.Select(p => p.Name).Prepend("None").ToArray();
        ImGui.SetNextItemWidth(160 * Scale);
        if (ImGui.Combo("Their personality", ref debugPersona, names, names.Length))
            scene.DebugPersona = debugPersona == 0 ? null : new PersonaTag(PersonaCatalog.Personalities[debugPersona - 1].Id, [PersonaIds.Sensitive]);
        var extra = scene.DebugExtra;
        var has = extra is not null;
        if (ImGui.Checkbox("Has the extra tag", ref has)) extra = has ? new ExtraTag(0, null) : null;
        if (extra is { } tag)
        {
            ImGui.SameLine();
            ImGui.SetNextItemWidth(100 * Scale);
            debugStars = tag.Stars;
            if (ImGui.SliderInt("Stars", ref debugStars, 0, 15)) tag = tag with { Stars = debugStars };
            ImGui.SameLine();
            var namesMe = tag.BondHash is not null;
            if (ImGui.Checkbox("Names me", ref namesMe) && Plugin.ObjectTable.LocalPlayer is { } me)
                tag = tag with { BondHash = namesMe ? BondHashes.Of($"{me.Name.TextValue}@{me.HomeWorld.Value.Name.ExtractText()}") : null };
            extra = tag;
        }
        scene.DebugExtra = extra;
        var bondList = string.Join(", ", engine.Bonds.Entries.Select(b => $"{b.Key}{(b.Formed ? $" (level {b.Level})" : " (asked)")}"));
        Theme.MutedText($"Bonds: {(bondList.Length == 0 ? "none" : bondList)}; layers worn {engine.LayersWorn}");

        var breeds = scene.DebugBody is { CanBreed: true };
        if (ImGui.Checkbox("Simulated player can breed", ref breeds))
            scene.DebugBody = new BodyTag(breeds ? BodyFlags.CanBreed : BodyFlags.None, PregnancyStage.None, null);

        if (ImGui.Button("+100 Sins")) engine.Save.Wallet.Sins += 100;
    }
#endif
}
