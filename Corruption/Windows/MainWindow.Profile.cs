using System;
using System.Collections.Generic;
using System.Numerics;
using Corruption.Core;
using Corruption.Game;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;

namespace Corruption.Windows;

/// The Profile page: the scene card, your profile and safeword name.
public sealed partial class MainWindow
{
    private void DrawProfile(SceneEngine engine)
    {
        DrawSceneCard(engine);
        DrawLastSceneCard(engine);
        DrawTitleCard(engine);
        DrawStatusCard(engine);
        DrawPregnancyCard(engine);
        DrawProfileCard(engine);
        DrawPrestigeCard(engine);
        DrawStory(engine);
    }

    /// One glance: what's happening, and only what's worth saying about it.
    private void DrawSceneCard(SceneEngine engine)
    {
        var save = engine.Save;
        var status = engine.Status;
        var color = Theme.StateColor(status.State);

        Theme.CardBox("scene", () =>
        {
            var button = engine.IsPaused ? "继续" : "停止";
            var icon = engine.IsPaused ? FontAwesomeIcon.Play : FontAwesomeIcon.HandPaper;

            ImGui.AlignTextToFramePadding();
            Theme.Icon(status.State == SceneState.Earning ? FontAwesomeIcon.Fire : status.State == SceneState.Paused ? FontAwesomeIcon.HandPaper : FontAwesomeIcon.Heart, color);
            ImGui.SameLine();
            ImGui.TextColored(color, status.State switch
            {
                SceneState.Earning => status.Solo ? "单人场景中" : status.Partner is { } with ? $"在场景中与 {with.Name}" : "场景中",
                SceneState.Paused => "已暂停",
                SceneState.Waiting => SceneCheck.Describe(status.Failure),
                _ => "当前没有场景",
            });

            Theme.AlignRight(Theme.IconButtonWidth(icon, button));
            if (engine.IsPaused)
            {
                if (Theme.PrimaryButton(icon, button)) engine.Resume();
            }
            else if (Theme.DangerButton(icon, button))
            {
                scene.Pause();
            }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(engine.IsPaused ? "继续。" : $"安全词：同时停止经验值和兴奋度（{SafewordName()}）。");

            if (status.State == SceneState.Idle)
                Theme.MutedText("播放所选 mod 里的动画，并靠近同样在播放的人。");
            if (!penumbra.IsAvailable)
                ImGui.TextColored(Theme.Warning, "Penumbra 不可用，无法检测任何表演。");

            if (status.Act is { } act)
            {
                Theme.Pill(act.DisplayName, Theme.Violet);
                if (status.SceneStartedUtc is { } started)
                {
                    var elapsed = DateTime.UtcNow - started;
                    Theme.NextPill($"{(int)elapsed.TotalMinutes}:{elapsed.Seconds:00}", Theme.Muted);
                }
                if (status.Fatigue < 1)
                {
                    Theme.NextPill($"疲劳 {status.Fatigue:P0}", Theme.Warning);
                }
                if (Arousal.InRefractory(save, DateTime.UtcNow))
                {
                    Theme.NextPill("恢复中", Theme.PinkSoft);
                }
                if (act.Solo)
                {
                    var left = engine.SoloSecondsLeft(DateTime.UtcNow);
                    Theme.NextPill(left > 0 ? $"{Math.Ceiling(left / 60):0} 分钟单人时间剩余" : "今天没有单人时间了",
                        left > 0 ? Theme.VioletSoft : Theme.Warning);
                    if (ImGui.IsItemHovered())
                        ImGui.SetTooltip("此 mod 单独计入：经验值减半，受每日单人时长限制。有伙伴时按常规计入。");
                }
            }

            DrawExcludeCurrent(engine);
            if (status.Act is null && status.Excluded is null && detector.NotServed is { } notServed)
            {
                ImGui.TextColored(Theme.Warning, "没有检测到你的动画。");
                Theme.MutedWrapped(notServed);
            }
            if (status.State != SceneState.Earning)
            {
                if (ImGui.SmallButton("复制详情"))
                {
                    ImGui.SetClipboardText(detector.Details(PoseReader.Describe(Plugin.ObjectTable.LocalPlayer)));
                    Notifier.Info("已复制。随你的 bug 报告一起发送。");
                }
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip("不计入？播放动画后复制这条：它会说明 Corruption 看到什么，可用于写 bug 报告。");
            }
            DrawLickClean(engine, null);
            if (status.State == SceneState.Earning) DrawContact(status);
            FinishControls.Cum(engine);
            FinishControls.Draw(engine, settings, -1, compact: false);
            if (status.State == SceneState.Earning) DrawBonuses(engine);
            if (status.State == SceneState.Waiting && status.Failure == SceneFailure.SoloBudgetSpent)
                Theme.MutedWrapped("正在表演的伙伴若装了 Corruption，仍可与其构成场景，按全额计算。");
            if (status.State == SceneState.Waiting && ImGui.TreeNode("场景检查"))
            {
                DrawConditions(status);
                ImGui.TreePop();
            }
        }, stripe: color);
    }

    /// Who is in whom, how deep and how fast. Nothing while there's no contact, or the bodies have no bones to tell by.
    private void DrawContact(SceneStatus status)
    {
        if (!settings.ShowContact || scene.Contact is not { Contact: { } contact } state) return;
        ImGui.TextColored(Theme.PinkSoft, ContactText.Line(state, status.Partner?.Name));
        // Known only from a Slappy link: these bodies have no bones to measure depth by, so there's no bar to draw.
        if (!contact.Measured)
        {
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("来自你的 Slappy & Grabby 链接。当前体型缺少用于测量深度和节奏的骨骼，\n因此不显示深度条，但共处时长仍会正常计入。");
            return;
        }
        Theme.GradientBar((float)contact.Depth, Theme.VioletDeep, Theme.Pink, $"深度 {contact.Depth:P0}");
    }

    /// Only the bonuses in effect, so a plain scene stays plain.
    private void DrawBonuses(SceneEngine engine)
    {
        var save = engine.Save;
        var status = engine.Status;
        // The last tick's factors, which include the bond, layers and prestige.
        var factors = status.Factors;

        var perTick = balance.TickXp * factors.Total * (save.Setup?.XpMultiplier ?? 1);
        Theme.Pill($"{perTick:0.#} 经验/跳", Theme.Pink);
        Bonus("你的层级", factors.Level, Theme.Violet);
        Bonus("伙伴层级", factors.Partner, Theme.PinkSoft);
        Bonus(status.Watchers == 1 ? "1 人观看" : $"{status.Watchers} 人观看", factors.Watchers, Theme.Pink);
        Bonus($"{engine.GroupSize} 人多人", factors.Group, Theme.PinkSoft);
        Bonus($"连续 {save.StreakDays} 天", factors.Streak, Theme.Good);
        Bonus("羁绊", factors.Bonded, Theme.Pink);
        var layers = $"{engine.LayersWorn} 层";
        // Slappy doesn't count layers: it only says there's fluid on or in the character.
        if (engine.SlappyOnly) Bonus(engine.DrippingHoles.Count > 0 ? "已灌满" : "沾染痕迹", factors.Marked, Theme.PinkSoft);
        else Bonus(engine.DrippingHoles.Count > 0 ? $"{layers}，滴落中" : layers, factors.Marked, Theme.PinkSoft);
        Bonus(PrestigeRules.Label(save.Prestige, balance.StarsWithBonus), factors.Prestige, Theme.Warning);
        Bonus($"增益 {save.IndulgenceRank}", factors.Indulgence, Theme.Pink);
        Bonus(PregnancyBook.StageOf(save.Pregnancy, DateTime.UtcNow) == PregnancyStage.Third ? "亲密" : "孕期光彩", factors.Trimester, Theme.Pink);
        Bonus(TitleBook.Equipped(save)?.Name ?? "称号", factors.Title, Theme.Warning);
        // A title whose bonus isn't scene XP still shows, so the player can see it's working.
        if (TitleBook.Equipped(save) is { IsCosmetic: false } title && factors.Title <= 1)
        {
            Theme.NextPill(title.Name, Theme.Warning);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(title.Effect);
        }
        if (status.Partner is { } partner && engine.HasChemistryWith(partner))
        {
            Theme.NextPill($"契合度 ×{PersonaCatalog.ChemistryXp:0.##}", Theme.Pink);
        }
        if (engine.IsPentUp)
        {
            Theme.NextPill($"积压，剩余 {Math.Ceiling(save.PentUpSecondsLeft / 60):0} 分钟", Theme.Warning);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"一天没有场景会触发「积压」：场景经验 ×{PersonaCatalog.PentUpXp:0.##}，直到你在场景中累计足够时长。");
        }
        if (engine.LastRhythmFactor > 1)
        {
            Theme.NextPill($"节奏 兴奋度 +{engine.LastRhythmFactor - 1:P0}", Theme.Pink);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"从每分钟 {balance.RhythmFrom:0} 次抽插起，兴奋度增长速度提升；从每分钟 {balance.RhythmFull:0} 次起达到最快。");
        }
        var moon = engine.MoonAt(DateTime.UtcNow);
        if (moon.IsEvent)
        {
            Theme.NextPill(EorzeaMoon.Name(moon.Phase), Theme.VioletSoft);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(EorzeaMoon.Effect(moon.Phase, balance));
        }
    }

    /// The last scene's totals, kept until the next one ends.
    private void DrawLastSceneCard(SceneEngine engine)
    {
        if (engine.Save.LastScene is not { } last || engine.Status.SceneStartedUtc is not null) return;
        Theme.CardBox("lastScene", () =>
        {
            Theme.Heading(FontAwesomeIcon.History, "上次场景");
            foreach (var line in SceneSummaries.Lines(last)) ImGui.TextUnformatted(line);
            Theme.MutedText($"结束于 {Ago(DateTime.UtcNow - last.EndedUtc)}");
        });
    }

    private static string Ago(TimeSpan span)
        => span.TotalMinutes < 1 ? "刚刚"
            : span.TotalHours < 1 ? $"{(int)span.TotalMinutes} 分钟前"
            : span.TotalDays < 1 ? $"{(int)span.TotalHours} 小时前"
            : $"{(int)span.TotalDays} 天前";

    private static void Bonus(string label, double factor, Vector4 color)
    {
        if (factor <= 1) return;
        Theme.NextPill($"{label} x{factor:0.##}", color);
    }

    private void DrawProfileCard(SceneEngine engine)
    {
        var save = engine.Save;
        if (save.Setup is not { } setup) return;

        Theme.CardBox("profile", () =>
        {
            Theme.Heading(FontAwesomeIcon.Star, "你的档案");

            Theme.Pill(ProfileSetup.Name(setup.Difficulty), Theme.Pink);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            Theme.MutedWrapped(ProfileSetup.Describe(setup.Difficulty));

            Theme.Pill($"衰减：{ProfileSetup.Name(setup.Decay)}", Theme.Violet);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            Theme.MutedWrapped(ProfileSetup.Describe(setup.Decay));

            DrawPersona(save);

            ImGuiHelpers.ScaledDummy(2f);
            Theme.Icon(FontAwesomeIcon.Lock, Theme.Faint);
            ImGui.SameLine();
            Theme.MutedWrapped("这些会被锁定，直到你在设置里重置档案。");

            // Climax mode and arousal gain aren't locked: change them whenever.
            ImGuiHelpers.ScaledDummy(4f);
            Theme.Icon(FontAwesomeIcon.SlidersH, Theme.PinkSoft);
            ImGui.SameLine();
            ImGui.TextColored(Theme.PinkSoft, "随时可改");

            ImGui.AlignTextToFramePadding();
            Theme.MutedText("高潮");
            ImGui.SameLine(110 * Scale);
            var climax = setup.AutoClimax ? 0 : 1;
            if (Theme.Choice("profileClimax", ["100 时自动", "仅手动"], ref climax)) engine.SetAutoClimax(climax == 0);
            Theme.MutedWrapped(setup.AutoClimax
                ? "兴奋度到 100 时会自动高潮，也可用 /corr climax 提前。自动高潮不会积累边缘蓄力。"
                : "只有 /corr climax（需 70 兴奋度）或达到 100 兴奋度时出现的高潮按钮能触发。在此之前兴奋度会停留在 100，边缘控制目标正需要这个。场景中保持 90 以上兴奋度会积累边缘蓄力，持续 5 分钟后下次高潮最高可获双倍经验。");

            ImGui.AlignTextToFramePadding();
            Theme.MutedText("兴奋度增益");
            ImGui.SameLine(110 * Scale);
            var gain = (float)setup.ArousalGain;
            ImGui.SetNextItemWidth(200 * Scale);
            ImGui.SliderFloat("##profileGain", ref gain, (float)ProfileSetup.MinArousalGain, (float)ProfileSetup.MaxArousalGain, "%.2fx");
            if (ImGui.IsItemDeactivatedAfterEdit()) engine.SetArousalGain(gain);
            else if (ImGui.IsItemActive()) setup.ArousalGain = Math.Round(gain, 2);
            Theme.MutedWrapped($"在安静场景中约需 {ClimaxMinutes(setup.ArousalGain):0.#} 分钟达到高潮。");

            ImGuiHelpers.ScaledDummy(2f);
            Theme.Pill($"{save.SeenPartners.Count} 位伙伴相遇", Theme.PinkSoft);
            Theme.NextPill($"{save.SeenActs.Count} 个动画已尝试", Theme.Violet);
            Theme.NextPill(save.StreakDays == 1 ? "1 天连续" : $"{save.StreakDays} 连续天数", Theme.Good);
        });
    }

    /// The personality and traits, each with what it does. A trait missing its pregnancy role says so.
    private static void DrawPersona(CharacterSave save)
    {
        ImGuiHelpers.ScaledDummy(2f);
        var personality = PersonaBook.Personality(save);
        Theme.Pill(save.Setup?.Personality is null ? "性格：还没选择" : $"性格：{personality.Name}", Theme.Violet);
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        Theme.MutedWrapped(personality.Upside.Length == 0
            ? save.Setup?.Personality is null ? "在你于欢迎窗口选择之前，按「随和」运行。" : "没有加成也没有惩罚"
            : $"{personality.Upside}。{personality.Downside}。");
        foreach (var trait in PersonaBook.Traits(save))
        {
            var active = PersonaBook.IsActive(save, trait);
            Theme.Pill(trait.Name, active ? Theme.PinkSoft : Theme.Faint);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            Theme.MutedWrapped(active ? $"{trait.Upside}。{trait.Downside}。"
                : trait.Role == ItemRole.Carry ? "需要携带方角色：在设置里以携带方身份开启怀孕。"
                : "需要播种方角色：在设置里以播种方身份开启怀孕。");
        }
    }

    /// Each condition passes until the check's first failure, which is the one to fix. Later ones aren't known yet.
    private static void DrawConditions(SceneStatus status)
    {
        if (status.Failure == SceneFailure.Paused)
        {
            Theme.Icon(FontAwesomeIcon.HandPaper, Theme.Danger);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Danger, "已暂停");
            return;
        }

        var failedAt = Array.FindIndex(Conditions, c => c.Failure == status.Failure);
        for (var i = 0; i < Conditions.Length; i++)
        {
            var passed = failedAt < 0 || i < failedAt;
            var failed = i == failedAt;
            Theme.Icon(passed ? FontAwesomeIcon.CheckCircle : failed ? FontAwesomeIcon.TimesCircle : FontAwesomeIcon.Circle,
                passed ? Theme.Good : failed ? Theme.Warning : Theme.Faint);
            ImGui.SameLine();
            ImGui.TextColored(passed ? Theme.Text : failed ? Theme.Warning : Theme.Faint, Conditions[i].Text);
        }

        // A solo act can also earn without the partner conditions, while there's solo time left today.
        if (status.Act?.Solo != true) return;
        var spent = status.Failure == SceneFailure.SoloBudgetSpent;
        Theme.Icon(spent ? FontAwesomeIcon.TimesCircle : FontAwesomeIcon.CheckCircle, spent ? Theme.Warning : Theme.Good);
        ImGui.SameLine();
        ImGui.TextColored(spent ? Theme.Warning : Theme.Text, "或者独自进行，今天还有单人时长");
    }

    private string SafewordName()
    {
        var parts = new List<string>();
        if (settings.SafewordCtrl) parts.Add("Ctrl");
        if (settings.SafewordShift) parts.Add("Shift");
        if (settings.SafewordAlt) parts.Add("Alt");
        parts.Add(settings.SafewordKey.ToString());
        return string.Join("+", parts);
    }
}
