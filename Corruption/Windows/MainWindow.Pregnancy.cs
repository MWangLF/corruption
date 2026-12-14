using System;
using System.Numerics;
using Corruption.Core;
using Corruption.Scene;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;

namespace Corruption.Windows;

/// The cycle and pregnancy on Profile, and the Pregnancy section in Settings.
public sealed partial class MainWindow
{
    private bool draftCarry = true;
    private bool draftBreed;
    private int draftCycleDay = PregnancyBook.DefaultStartDay;
    private bool confirmingPregnancyOff;
    private int bellyKind;
    private string bellyFilter = "";

    private static readonly string[] TrimesterNames = ["", "孕早期", "孕中期", "孕晚期"];

    private static Vector4 PhaseColor(CyclePhase phase) => phase switch
    {
        CyclePhase.Period => Theme.Danger,
        CyclePhase.Fertile => Theme.Pink,
        CyclePhase.Ovulation => Theme.Warning,
        _ => Theme.VioletSoft,
    };

    // ── Profile ──────────────────────────────────────────────────────────────

    private void DrawPregnancyCard(SceneEngine engine)
    {
        var save = engine.Save;
        var p = save.Pregnancy;
        if (!p.Enabled) return;
        var now = DateTime.UtcNow;

        // A secret pregnancy shows nothing here; the header cycle carries on as if it weren't there.
        if (PregnancyBook.IsConfirmed(p)) DrawPregnant(save, now);
        else if (PregnancyBook.IsRecovering(p, now))
            Theme.CardBox("recovering", () =>
            {
                Theme.Heading(FontAwesomeIcon.Heart, "恢复中");
                Theme.MutedText($"你的周期距离重启还有 {ProfileTimers.Describe(p.RecoveryUntilUtc - now)}。在那之前兴奋度积累得稍慢一些。");
            }, stripe: Theme.PinkSoft);
        else if (!PregnancyBook.ShowsCycle(p, now))
            Theme.CardBox("breeder", () =>
            {
                Theme.Heading(FontAwesomeIcon.Seedling, "怀孕");
                Theme.MutedWrapped(ItemBook.Virile(save, now)
                    ? "你能播种，且你的壮阳补剂正在生效：能怀的伙伴因你的高潮而受孕的几率更高。"
                    : "你能播种：在与你同伴的场景里，你的高潮计入时，能携带的伙伴可能受孕。");
            }, stripe: Theme.Violet);
    }

    private void DrawPregnant(CharacterSave save, DateTime now)
    {
        var p = save.Pregnancy;
        var days = PregnancyBook.DaysPregnant(p, now);
        var stage = PregnancyBook.StageOf(p, now);
        var left = (p.DueUtc!.Value - now).TotalDays;

        Theme.CardBox("pregnant", () =>
        {
            BabyIllustration.Draw(150 * Scale, days / PregnancyBook.DaysLong);
            ImGui.SameLine(0, 14 * Scale);
            ImGui.BeginGroup();
            ImGui.SetWindowFontScale(1.2f);
            ImGui.TextColored(Theme.PinkSoft, TrimesterNames[(int)stage]);
            ImGui.SetWindowFontScale(1f);
            Theme.Pill(left >= 1 ? $"距离预产期 {Math.Ceiling(left):0} 天" : $"距离预产期 {ProfileTimers.Describe(p.DueUtc.Value - now)}", Theme.Pink);
            Theme.MutedText($"大约相当于 {BabyIllustration.SizeOn(days)}");
            if (p.FatherKey is { } father) Theme.MutedText($"父亲：{NameOf(father)}");

            ImGuiHelpers.ScaledDummy(4f);
            if (p.Craving is { } craving)
            {
                Theme.Icon(p.CravingMet ? FontAwesomeIcon.CheckCircle : FontAwesomeIcon.Cookie, p.CravingMet ? Theme.Good : Theme.Warning);
                ImGui.SameLine();
                ImGui.TextUnformatted(p.CravingMet ? $"嘴馋已满足：{CravingBook.Describe(craving)}" : $"嘴馋：{CravingBook.Describe(craving)}");
            }
            if (p.Unsatisfied) ImGui.TextColored(Theme.Warning, "未满足：在满足一次嘴馋之前，兴奋度积累更慢。");
            Theme.MutedText(stage switch
            {
                PregnancyStage.First => "兴奋度累积稍慢。场景经验 ×1.1。",
                PregnancyStage.Second => "欲望：兴奋度累积 ×1.25。场景经验 ×1.1。",
                _ => "兴奋度累积 ×1.1。场景经验 ×1.1。",
            });
            ImGui.EndGroup();
        }, stripe: Theme.Pink);
    }

    /// The cycle in the header, under arousal, in its own section: the week as seven dots, today's phase and chance.
    private void DrawHeaderCycle(CharacterSave save, float width)
    {
        var p = save.Pregnancy;
        var now = DateTime.UtcNow;
        if (!PregnancyBook.ShowsCycle(p, now)) return;

        var day = CycleClock.DayAt(p.CycleStartUtc, now);
        var phase = CycleClock.PhaseOf(day);
        var chance = PregnancyBook.ShownConceptionChance(save, now, false, 0, false);

        ImGuiHelpers.ScaledDummy(2f);
        var y = ImGui.GetCursorScreenPos().Y;
        var x = ImGui.GetCursorScreenPos().X;
        ImGui.GetWindowDrawList().AddLine(new Vector2(x, y), new Vector2(x + width, y), ImGui.GetColorU32(Theme.Alpha(Theme.Violet, 0.35f)), 1f);
        ImGuiHelpers.ScaledDummy(4f);

        DrawCycleStrip(day);
        ImGui.SameLine(0, 10f * Scale);
        ImGui.BeginGroup();
        ImGui.TextColored(PhaseColor(phase.Phase), $"第 {day} 天 · {CycleClock.PhaseName(phase.Phase)}");
        Theme.MutedText(ItemBook.PreventsConception(save, now)
            ? "避孕生效中"
            : $"{chance:P0} ／受孕 · 下个阶段还有 {ProfileTimers.Describe(CycleClock.NextPhaseAt(p.CycleStartUtc, now) - now)}");
        ImGui.EndGroup();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip($"今天的兴奋度倍率 ×{phase.ArousalFactor:0.##}。只有播种方内射进你的阴道才能让你怀孕。");
    }

    /// Seven dots, one per day, coloured by phase, with today ringed.
    private static void DrawCycleStrip(int today)
    {
        var dl = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        var radius = 7f * Scale;
        var gap = 22f * Scale;
        for (var day = 1; day <= CycleClock.Length; day++)
        {
            var at = start + new Vector2(radius + (day - 1) * gap, radius + 2 * Scale);
            var color = PhaseColor(CycleClock.PhaseOf(day).Phase);
            dl.AddCircleFilled(at, radius, ImGui.GetColorU32(day == today ? color : Theme.Alpha(color, 0.35f)), 20);
            if (day == today) dl.AddCircle(at, radius + 3 * Scale, ImGui.GetColorU32(Theme.Text), 20, 1.5f);
        }
        ImGui.Dummy(new Vector2(CycleClock.Length * gap, radius * 2 + 6 * Scale));
    }

#if DEBUG
    // ── Debug ────────────────────────────────────────────────────────────────

    private int debugCycleDay = 4;

    /// Pregnancy runs on real days, so this moves it along. Everything here changes the real save.
    private void DrawPregnancyDebug(SceneEngine engine)
    {
        Theme.Heading(FontAwesomeIcon.Seedling, "怀孕");
        var save = engine.Save;
        var p = save.Pregnancy;
        var now = DateTime.UtcNow;
        if (!p.Enabled)
        {
            Theme.MutedText("Off. Turn it on in Settings, or:");
            ImGui.SameLine();
            if (ImGui.SmallButton("Carrier and breeder now")) engine.EnablePregnancy(true, true, 4, now);
            return;
        }

        var stage = PregnancyBook.StageOf(p, now);
        Theme.MutedText($"Roles: {(p.CanCarry ? "carry " : "")}{(p.CanBreed ? "breed" : "")}  Stage: {stage}  Births: {p.Births}  Conceptions: {p.Conceptions}  Fathered: {p.Fathered}");
        if (PregnancyBook.IsSecret(p))
        {
            Theme.MutedText($"Secret pregnancy (from {p.ConceivedSource ?? "?"}): nothing shows until a test or day {PregnancyBook.RevealDay:0}.");
            ImGui.SameLine();
            if (ImGui.SmallButton("Confirm now")) PregnancyBook.Confirm(p, now);
        }
        if (PregnancyBook.HasCycle(p, now))
        {
            var day = CycleClock.DayAt(p.CycleStartUtc, now);
            var chance = PregnancyBook.ConceptionChance(save, now, false, 0, false);
            Theme.MutedText($"Cycle day {day} ({CycleClock.PhaseOf(day).Phase}), chance now {chance:P0} with slider ×{p.ChanceFactor:0.##}, arousal ×{PregnancyBook.ArousalFactor(p, now):0.##}");
            ImGui.SetNextItemWidth(120 * Scale);
            ImGui.SliderInt("##debugCycleDay", ref debugCycleDay, 1, CycleClock.Length, "Day %d");
            ImGui.SameLine();
            if (ImGui.Button("Set cycle day")) p.CycleStartUtc = now.Date.AddDays(-(debugCycleDay - 1));
            ImGui.SameLine();
            if (ImGui.Button("Conceive now")) PregnancyBook.Conceive(p, now, $"{SceneService.DebugName}@{SceneService.DebugWorld}");
        }
        if (PregnancyBook.IsPregnant(p))
        {
            var days = PregnancyBook.DaysPregnant(p, now);
            Theme.MutedText($"Day {days:0.0} of {PregnancyBook.DaysLong:0}, due {p.DueUtc:g} UTC, father {p.FatherKey}");
            Theme.MutedText($"嘴馋: {p.Craving?.ToString() ?? "none"} (day {p.CravingDay}), met {p.CravingMet}, unsatisfied {p.Unsatisfied}, scene seconds {p.CravingSeconds:0}");
            if (ImGui.Button("-1 day")) Shift(p, 1);
            ImGui.SameLine();
            if (ImGui.Button("+1 day")) Shift(p, -1);
            ImGui.SameLine();
            if (ImGui.Button("Next trimester")) Shift(p, -(stage == PregnancyStage.First ? 5 - days : stage == PregnancyStage.Second ? 10 - days : 0));
            ImGui.SameLine();
            if (ImGui.Button("Give birth now")) p.DueUtc = now;
            if (ImGui.Button("New craving")) p.CravingDay = "";
            ImGui.SameLine();
            if (ImGui.Button("Make unsatisfied")) p.Unsatisfied = true;
            ImGui.SameLine();
            if (ImGui.Button("End without birth")) PregnancyBook.MorningAfter(p, p.ConceivedUtc!.Value);

            ImGuiHelpers.ScaledDummy(2f);
            for (var preview = 0; preview <= 4; preview++)
            {
                if (preview > 0) ImGui.SameLine();
                BabyIllustration.Draw(70 * Scale, preview / 4.0);
            }
            Theme.MutedText("The baby at days 0, 3.5, 7, 10.5 and 14.");
        }
        if (PregnancyBook.IsRecovering(p, now))
        {
            Theme.MutedText($"Recovering until {p.RecoveryUntilUtc:g} UTC");
            ImGui.SameLine();
            if (ImGui.SmallButton("End recovery")) p.RecoveryUntilUtc = now;
        }
        if (ImGui.Button("Save pregnancy changes")) scene.SaveProgress();
    }

    /// Moves the pregnancy as if <paramref name="days"/> fewer had passed; negative moves it forward.
    private static void Shift(PregnancyState p, double days)
    {
        p.ConceivedUtc = p.ConceivedUtc!.Value.AddDays(days);
        p.DueUtc = p.DueUtc!.Value.AddDays(days);
    }
#endif

    // ── Settings ─────────────────────────────────────────────────────────────

    /// The whole-pregnancy belly, which goes on once a pregnancy is confirmed whether or not tier visuals are on.
    private void DrawBellyPicker(PregnancyState p)
    {
        ImGuiHelpers.ScaledDummy(2f);
        ImGui.TextColored(Theme.Pink, "怀孕腹部");
        var slot = new VisualSlot(p.Visuals, PregnancyVisualPlan.BellyKey, "孕肚", Theme.Pink);
        p.Visuals.TryGetValue(slot.Key, out var choice);
        ImGui.SameLine();
        Theme.MutedWrapped(choice is null ? "无" : $"{(choice.Kind == VisualKind.Glamourer ? "设计" : "模组")}：{choice.Name}{OptionsText(choice)}");
        Theme.MutedWrapped("确认怀孕后整个孕期开启，分娩时卸下。开启层级外观时，某个孕期的专属外观会在该孕期取代它。已同步的玩家看到它，就像看到你外观的其他变化一样。");

        ImGui.PushID("belly");
        if (Theme.Choice("bellyKind", VisualKindNames, ref bellyKind)) bellyFilter = "";
        switch (bellyKind)
        {
            case 0:
                if (choice is not null && ImGui.Button("清空腹部")) SetVisual(slot, null);
                break;
            case 1:
                DrawDesignPicker(slot, ref bellyFilter);
                break;
            default:
                DrawModPicker(slot, ref bellyFilter);
                break;
        }
        ImGui.PopID();
    }

    private void DrawPregnancySettings(SceneEngine engine)
    {
        var p = engine.Save.Pregnancy;
        Theme.CardBox("pregnancy", () =>
        {
            Theme.Heading(FontAwesomeIcon.Seedling, "怀孕");
            if (!p.Enabled)
            {
                Theme.MutedWrapped("已关闭。开启后有 7 天周期、场景受孕、带嘴馋的 14 天孕期，以及商店里的怀孕道具。除已同步的 Corruption 玩家（以及你启用的 Moodles 状态）外，其他人看不到任何相关信息。");
                ImGui.Checkbox("我可怀孕", ref draftCarry);
                ImGui.SameLine();
                ImGui.Checkbox("我可播种", ref draftBreed);
                if (draftCarry)
                {
                    ImGui.SetNextItemWidth(160 * Scale);
                    ImGui.SliderInt("今天的周期日", ref draftCycleDay, 1, CycleClock.Length);
                    ImGui.SameLine();
                    Theme.MutedWrapped(CycleClock.PhaseName(CycleClock.PhaseOf(draftCycleDay).Phase));
                }
                if (Theme.PrimaryButton(FontAwesomeIcon.Check, "开启")
                    && engine.EnablePregnancy(draftCarry, draftBreed, draftCycleDay, DateTime.UtcNow) is { } refusal)
                    Notifier.Info(refusal);
                return;
            }

            Theme.Pill(p.CanCarry && p.CanBreed ? "可怀可播种" : p.CanCarry ? "可怀" : "可播种", Theme.Pink);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            Theme.MutedWrapped($"目前已分娩 {p.Births} 次");
            if (p.CanCarry)
            {
                var factor = (float)p.ChanceFactor;
                ImGui.SetNextItemWidth(200 * Scale);
                if (ImGui.SliderFloat("受孕几率", ref factor, (float)PregnancyBook.MinChanceFactor, (float)PregnancyBook.MaxChanceFactor, "×%.2f",
                        ImGuiSliderFlags.Logarithmic))
                {
                    p.ChanceFactor = Math.Round(factor, 2);
                    scene.SaveProgress();
                }
                if (ImGui.IsItemDeactivatedAfterEdit()) scene.SaveProgress();
                Theme.MutedWrapped($"×1 为正常值：排卵日最高 {CycleClock.PhaseOf(5).ConceptionChance:P0}。只有伙伴射进你阴道的精液才能让你怀孕，每次内射判定一次（来自场景高潮，或直接从 Cummy 菜单发出，每个伙伴每分钟最多判定一次）。因此需要 Cummy 插件 API 6、开启「伙伴高潮时叠层」，且未在 Cummy 中屏蔽「内射：阴道」。射在外面（哪怕射在胯部）或射进后穴都不会受孕。");
                if (!cummy.HasV6)
                    ImGui.TextColored(Theme.Warning, cummy.IsAvailable
                        ? "你的 Cummy 版本太旧，不支持内射，更新之前无法受孕。"
                        : "Cummy 未连接，安装并更新之前无法受孕。");
                DrawBellyPicker(p);
            }
            // Breeding can change any time. Carrying is locked during a confirmed pregnancy, since turning it off would
            // end it; a secret pregnancy can't lock it, or the lock would give it away.
            {
                var pregnant = PregnancyBook.IsConfirmed(p);
                var carry = p.CanCarry;
                var breed = p.CanBreed;
                ImGui.BeginDisabled(pregnant);
                var carryChanged = ImGui.Checkbox("我可以怀##now", ref carry);
                ImGui.EndDisabled();
                if (pregnant && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    ImGui.SetTooltip("怀孕期间锁定。关闭怀孕会终止本次怀孕。");
                if (carryChanged | ImGui.Checkbox("我可以播种##now", ref breed))
                {
                    if (engine.EnablePregnancy(carry, breed, carry && !p.CanCarry ? PregnancyBook.DefaultStartDay
                            : CycleClock.DayAt(p.CycleStartUtc, DateTime.UtcNow), DateTime.UtcNow) is { } refusal)
                        Notifier.Info(refusal);
                }
            }

            if (!confirmingPregnancyOff)
            {
                if (ImGui.Button("关闭怀孕")) confirmingPregnancyOff = true;
                return;
            }
            ImGui.TextColored(Theme.Warning, PregnancyBook.IsConfirmed(p)
                ? "这会终止你的怀孕且不触发分娩，并停止你的周期。"
                : "这会停止你的周期和嘴馋。");
            if (Theme.DangerButton(FontAwesomeIcon.Ban, "是，关闭它"))
            {
                engine.DisablePregnancy();
                confirmingPregnancyOff = false;
            }
            ImGui.SameLine();
            if (ImGui.Button("取消##pregnancyOff")) confirmingPregnancyOff = false;
        }, stripe: p.Enabled ? Theme.Pink : null);
    }
}
