using System;
using System.Numerics;
using Corruption.Core;
using Corruption.Ipc;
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
        if (PregnancyBook.IsConfirmed(p)) DrawPregnant(engine, now);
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
        DrawLactation(engine, now);
    }

    /// While lactating: the milk, when it ends, and whether it aches.
    private static void DrawLactation(SceneEngine engine, DateTime now)
    {
        if (!engine.IsLactating(now)) return;
        var p = engine.Save.Pregnancy;
        Theme.CardBox("lactating", () =>
        {
            Theme.Heading(FontAwesomeIcon.Tint, Lactation.IsFull(p, now) ? "涨奶" : "泌乳中");
            Theme.MilkBar(engine.MilkLevel(now), p.Aching);
            Theme.MutedText($"还剩 {ProfileTimers.Describe(p.LactatingUntilUtc - now)} 结束。每天挤奶可延长 1 天，最长 {Lactation.MaxDays} 天。");
            if (p.Aching) ImGui.TextColored(Theme.Warning, "涨痛：你涨奶一整天未挤，在挤奶前兴奋度累积 ×0.9。");
            else Theme.MutedText("兴奋度累积 ×1.1。");
            ImGui.BeginDisabled(engine.MilkLevel(now) < Lactation.MilkFrom);
            if (Theme.PrimaryButton(FontAwesomeIcon.Tint, "挤奶") && engine.MilkByHand(now) is { } refusal) Notifier.Info(refusal);
            ImGui.EndDisabled();
            Theme.MutedWrapped($"奶量达到 {Lactation.MilkFrom:0}% 以上时，可随时通过此按钮、悬浮窗或 /corr milk 挤奶。场景中高潮也会自动挤奶。满奶一次可获 {Lactation.SinsWhenFull} Sins。");
        }, stripe: Theme.PinkSoft);
    }

    private void DrawPregnant(SceneEngine engine, DateTime now)
    {
        var save = engine.Save;
        var p = save.Pregnancy;
        var days = PregnancyBook.DaysPregnant(p, now);
        var stage = PregnancyBook.StageOf(p, now);
        var left = (p.DueUtc!.Value - now).TotalDays;

        Theme.CardBox("pregnant", () =>
        {
            BabyIllustration.Draw(150 * Scale, days / PregnancyBook.DaysLong);
            ImGui.SameLine(0, 14 * Scale);
            ImGui.BeginGroup();
            using (Theme.Emphasis.Push())
                ImGui.TextColored(Theme.PinkSoft, Labour.IsOn(p) ? "分娩中" : TrimesterNames[(int)stage]);
            if (Labour.IsOn(p)) Theme.Pill("宝宝快要出生了", Theme.Pink);
            else Theme.Pill(left >= 1 ? $"距离预产期 {Math.Ceiling(left):0} 天" : $"距离预产期 {ProfileTimers.Describe(p.DueUtc.Value - now)}", Theme.Pink);
            Theme.MutedText($"大约相当于 {BabyIllustration.SizeOn(days)}");
            if (PregnancyBook.ExpectsTwins(p)) Theme.Pill("怀有双胞胎", Theme.PinkSoft);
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
                PregnancyStage.Second => "欲望：兴奋度累积 ×1.25。场景经验 ×1.1，被观看或处于多人场景时「孕期光彩」额外 ×1.1。",
                _ => "兴奋度累积 ×1.1。场景经验 ×1.1，与父亲或羁绊伙伴共处场景时「亲密」额外 ×1.15。",
            });
            if (stage == PregnancyStage.First)
            {
                if (Nurture.IsQueasy(p, now))
                    ImGui.TextColored(Theme.Warning, "今天有些孕吐反胃。今天进行 5 分钟场景或满足嘴馋即可缓解。");
                else ImGui.TextColored(Theme.Good, "已舒缓：今天剩余时间里兴奋度累积 ×1.1。");
            }
            if (p.MilkComingTold && p.LactationEnabled) Theme.MutedText("初乳已经开始分泌：分娩后便会有奶水。");
            ImGui.EndGroup();

            if (Labour.IsOn(p)) DrawLabour(engine, p);
            else if (engine.LabourDue) DrawDue(engine);
            DrawNurture(engine, p, now);
            DrawExpected(engine, p);
        }, stripe: Theme.Pink);
    }

    /// In labour: the contraction, the pushes and the time left.
    private string newbornFilter = "";

    /// Whether a newborn slides out in labour, which minion it's drawn as, and how big.
    private void DrawNewbornSettings()
    {
        var show = settings.ShowNewborn;
        if (ImGui.Checkbox("分娩时显示新生儿出生", ref show))
        {
            settings.ShowNewborn = show;
            settings.Save();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("仰躺分娩时，每次用力都会让小家伙滑出更多，出生时完全出来并在几秒后消失。\n默认使用 Corruption 自带的襁褓新生儿（需要 Penumbra），也可任选游戏内的宠物替代。仅你自己屏幕可见。");
        if (!show) return;
        var newborn = bridges.Newborn;
        var current = newborn.ModelFor(settings.NewbornMinion).Name;
        ImGui.SetNextItemWidth(320 * Scale);
        if (ImGui.BeginCombo("外观模型", current.Length > 0 ? current : "未找到可用模型"))
        {
            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##newbornFilter", "搜索宠物", ref newbornFilter, 64);
            if (ImGui.Selectable(Game.NewbornProp.SwaddledName, settings.NewbornMinion.Length == 0))
            {
                settings.NewbornMinion = "";
                settings.Save();
            }
            foreach (var (name, _) in newborn.Minions)
            {
                if (newbornFilter.Length > 0 && !name.Contains(newbornFilter, StringComparison.OrdinalIgnoreCase)) continue;
                if (!ImGui.Selectable(name, string.Equals(name, settings.NewbornMinion, StringComparison.OrdinalIgnoreCase))) continue;
                settings.NewbornMinion = name;
                settings.Save();
            }
            ImGui.EndCombo();
        }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("选择襁褓新生儿或游戏内任意宠物（无需拥有）。可在调试页预览效果。");
        var size = settings.NewbornSize;
        ImGui.SetNextItemWidth(320 * Scale);
        if (ImGui.SliderFloat("新生儿大小", ref size, 0.2f, 3f, "%.2f"))
        {
            settings.NewbornSize = Math.Clamp(size, 0.2f, 3f);
            settings.Save();
        }
        if (newborn.Problem is { } problem) Theme.MutedWrapped(problem);
    }

    /// The baby is due: labour waits for this button.
    private static void DrawDue(SceneEngine engine)
    {
        ImGuiHelpers.ScaledDummy(4f);
        Theme.Heading(FontAwesomeIcon.Heartbeat, "已到预产期");
        if (Theme.PrimaryButton(FontAwesomeIcon.Heartbeat, "开始分娩") && engine.StartLabour(DateTime.UtcNow) is { } notNow) Notifier.Info(notNow);
        Theme.MutedWrapped("分娩只在你主动点击时开始，不会擅自打断，请先选好地点和陪伴的人。副本、战斗、过场动画、骑乘坐骑或播放表情/场景时无法开始。输入 /corr labour 效果相同。");
    }

    private static void DrawLabour(SceneEngine engine, PregnancyState p)
    {
        ImGuiHelpers.ScaledDummy(4f);
        Theme.Heading(FontAwesomeIcon.Heartbeat, "分娩");
        var elapsed = Labour.Elapsed(p);
        var open = Labour.IsOpenAt(elapsed);
        var pushed = p.LabourPushedContraction == Labour.ContractionAt(elapsed);
        var left = p.LabourSecondsLeft ?? 0;
        ImGui.TextColored(open && !pushed ? Theme.Pink : Theme.Muted,
            open ? pushed ? "宫缩：已用力，等待下一次。" : "宫缩：现在用力！" : $"距离下次宫缩还有 {Math.Ceiling(Labour.UntilOpen(elapsed)):0} 秒。");
        if (Theme.PrimaryButton(FontAwesomeIcon.Heartbeat, "用力") && engine.Push(DateTime.UtcNow) is { } refusal) Notifier.Info(refusal);
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted($"已用力 {p.LabourPushes}/{engine.PushesNeeded} 次 · 剩余 {(int)left / 60}:{(int)left % 60:00}");
        Theme.MutedWrapped(engine.LabourCompany switch
        {
            Labour.Close => "亲密的人正陪在你身边，所需用力次数减少 1 次。",
            Labour.Someone => "有人正陪在你身边，所需用力次数减少 1 次。",
            _ => $"每次宫缩来临，在此处、悬浮窗或输入 /corr push 用力一次。错过没有惩罚，倒计时结束宝宝也会自行出生。{Labour.ReachYalms:0} 米内有其他 Corruption 玩家陪伴时，所需用力次数减少 1 次。",
        });
    }

    /// Nurture: the bar, what it has earned and what's next, what raised it today, and the daily belly rub.
    private static void DrawNurture(SceneEngine engine, PregnancyState p, DateTime now)
    {
        ImGuiHelpers.ScaledDummy(4f);
        Theme.NurtureBar(p.Nurture);
        var outcome = Nurture.Outcome(p.Nurture);
        var reached = outcome == BirthOutcome.None ? "分娩暂无额外奖励。" : $"{Nurture.Name(outcome)}：{Nurture.Describe(outcome)}。";
        Theme.MutedWrapped(Nurture.Next(p.Nurture) is { } next
            ? $"{reached} 达到 {next.From:0} 即可晋升「{Nurture.Name(next.Outcome)}」：{Nurture.Describe(next.Outcome)}。"
            : reached);

        var today = p.NurtureDay == Nurture.Day(now);
        var done = new System.Collections.Generic.List<string>
        {
            $"嘴馋：{(p.CravingMet ? "已满足" : "未满足")}",
            $"场景时长：{(today ? p.SceneNurtureToday : 0)}/{Nurture.SceneADay}",
            $"自己摸肚子：{(p.SelfRubDay == Nurture.Day(now) ? "已完成" : "未完成")}",
            $"他人摸肚子：{(today ? p.RubsToday : 0)}/{Nurture.RubsADay}",
        };
        if (PregnancyBook.DaysPregnant(p, now) >= PregnancyBook.KickDay) done.Add($"胎动：{(today ? p.KicksToday : 0)}");
        Theme.MutedWrapped($"今日进度：{string.Join(" · ", done)}。");

        ImGui.BeginDisabled(p.SelfRubDay == Nurture.Day(now));
        if (Theme.PrimaryButton(FontAwesomeIcon.HandHoldingHeart, "抚摸肚子") && engine.RubOwnBelly(now) is { } refusal) Notifier.Info(refusal);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip($"每天可随时抚摸一次：照料度 +{Nurture.SelfRub:0}。悬浮窗也有此按钮，或输入 /corr rub。");
        Theme.MutedWrapped($"照料度来源：满足每日嘴馋（+{Nurture.Craving:0}）、场景时长（每天最多 +{Nurture.SceneADay}，与父亲或羁绊伙伴一起增长最快）、抚摸肚子（自己 +{Nurture.SelfRub:0}，他人每次 +{Nurture.Rub:0} 每日最多 {Nurture.RubsADay} 次）、胎动（+{Nurture.Kick:0}）、商店「产检」（+{Nurture.CheckUp:0}，每个孕期阶段一次）以及分娩时用力。照料度只增不减。");
    }

    /// The children on the way: a name to give each, and what a check-up has shown of them.
    private static void DrawExpected(SceneEngine engine, PregnancyState p)
    {
        if (p.Expecting is not { Count: > 0 } expecting) return;
        ImGuiHelpers.ScaledDummy(4f);
        for (var index = 0; index < expecting.Count; index++)
        {
            var child = expecting[index];
            Theme.Icon(FontAwesomeIcon.Baby, Theme.Pink);
            ImGui.SameLine();
            var name = child.Name;
            ImGui.SetNextItemWidth(170f * Scale);
            if (ImGui.InputTextWithHint($"##expecting{index}", "给孩子起名", ref name, ChildRecord.MaxNameLength)) child.Name = name;
            if (ImGui.IsItemDeactivatedAfterEdit()) engine.NameChild(child, child.Name);
            ImGui.SameLine();
            var known = Math.Min(child.Known, child.Traits.Count);
            Theme.MutedWrapped(known == 0 ? "特质需通过「产检」或分娩后揭晓"
                : string.Join(" · ", child.Traits.GetRange(0, known)) + (known < child.Traits.Count ? " · ?" : ""));
        }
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

    /// A pregnancy to try things on, leaving the real one alone: while it runs nothing is saved, and ending it puts the
    /// save back as it was.
    private void DrawTestPregnancy(SceneEngine engine, DateTime now)
    {
        if (!scene.DebugSandbox)
        {
            if (ImGui.Button("Start a test pregnancy"))
            {
                scene.DebugSandboxStart();
                if (scene.DebugSandbox) TestStage(engine, now, 1, false);
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Sets your real pregnancy aside and starts a scratch one to try each stage, labour and the birth on.\n"
                    + "Nothing is saved until you end the test, and ending it puts everything back.");
            return;
        }

        ImGui.TextColored(Theme.Warning, "Test pregnancy running. Nothing is saved; your real save comes back when you end the test, log out or reload the plugin.");
        if (ImGui.Button("1st trimester")) TestStage(engine, now, 1, false);
        ImGui.SameLine();
        if (ImGui.Button("2nd trimester")) TestStage(engine, now, 6, false);
        ImGui.SameLine();
        if (ImGui.Button("3rd trimester")) TestStage(engine, now, 11, false);
        ImGui.SameLine();
        if (ImGui.Button("Due")) TestStage(engine, now, PregnancyBook.DaysLong, false);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Due and waiting for Start labour, as a real one does.");
        ImGui.SameLine();
        if (ImGui.Button("In labour")) TestStage(engine, now, PregnancyBook.DaysLong, true);
        ImGui.SameLine();
        if (ImGui.Button("Birth"))
        {
            if (!Labour.IsOn(engine.Save.Pregnancy)) TestStage(engine, now, PregnancyBook.DaysLong, true);
            Labour.Finish(engine.Save.Pregnancy, false);
        }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("The birth now, with whatever pushes were made.");
        ImGui.SameLine();
        if (Theme.DangerButton(FontAwesomeIcon.Undo, "End test and restore")) scene.DebugSandboxEnd();
        Theme.MutedText("Each button starts a new scratch pregnancy at that point. The buttons below work on it too.");
    }

    private static void TestStage(SceneEngine engine, DateTime now, double days, bool labour)
        => engine.DebugPregnancyAt(now, new PeerRecord { Name = SceneService.DebugName, World = SceneService.DebugWorld }, days, labour);

    /// Pregnancy runs on real days, so this moves it along. Outside a test pregnancy, everything here changes the real
    /// save.
    private void DrawPregnancyDebug(SceneEngine engine)
    {
        Theme.Heading(FontAwesomeIcon.Seedling, "怀孕");
        var now = DateTime.UtcNow;
        DrawTestPregnancy(engine, now);
        var save = engine.Save;
        var p = save.Pregnancy;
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
            if (ImGui.Button("Conceive now")) engine.DebugConceive(now, new PeerRecord { Name = SceneService.DebugName, World = SceneService.DebugWorld });
            ImGui.SameLine();
            var twins = engine.ForceTwins;
            if (ImGui.Checkbox("Twins next time", ref twins)) engine.ForceTwins = twins;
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
            if (ImGui.Button("Make it due")) engine.DebugDue(now);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("The pregnancy is due now and waits for Start labour, as a real one does.");
            ImGui.SameLine();
            if (ImGui.Button("Go into labour")) engine.DebugLabour(now);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("The pregnancy is due now and labour starts at once, busy or not.");
            ImGui.SameLine();
            if (ImGui.Button("Open a contraction")) engine.DebugContraction();
            ImGui.SameLine();
            if (ImGui.Button("Test push")) SlappyCommands.Squirt();
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Runs Slappy & Grabby's squirt command now, whatever the settings say.");
            ImGui.SameLine();
            if (ImGui.Button("End labour now") && Labour.IsOn(p)) Labour.Finish(p, false);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("As when the five minutes run out: the birth, with no push counted.");

            Theme.MutedText($"Nurture {p.Nurture:0.#} ({Nurture.Outcome(p.Nurture)}). Today: scenes {p.SceneNurtureToday}/{Nurture.SceneADay} (close {p.CloseSceneSecondsToday:0}s, other {p.OtherSceneSecondsToday:0}s), rubs {p.RubsToday}, kicks {p.KicksToday}. Kicks {p.Kicks}, settled {(p.SettledDay.Length > 0 ? p.SettledDay : "never")}, check-ups {string.Join(",", p.CheckUps)}.");
            Theme.MutedText(Labour.IsOn(p)
                ? $"In labour: {Labour.Elapsed(p):0}s in, {p.LabourSecondsLeft:0}s left, pushes {p.LabourPushes}/{engine.PushesNeeded}, missed {p.LabourMissed}, company {engine.LabourCompany}."
                : "Not in labour.");
            foreach (var mark in new[] { 0, 39, 40, 70, 100 })
            {
                if (ImGui.Button($"Nurture {mark}")) engine.DebugNurture(mark);
                ImGui.SameLine();
            }
            if (ImGui.Button("Kick now")) engine.DebugKick(now);
            ImGui.SameLine();
            if (ImGui.Button("Rub again today")) p.SelfRubDay = "";
            ImGui.SameLine();
            if (ImGui.Button("Queasy again")) p.SettledDay = "";
            ImGui.SameLine();
            if (ImGui.Button("Check-up again")) p.CheckUps.Clear();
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
        ImGuiHelpers.ScaledDummy(2f);
        Theme.MutedText(engine.IsLactating(now)
            ? $"Lactating until {p.LactatingUntilUtc:g} UTC, milk {engine.MilkLevel(now):0.0}%, aching {p.Aching}. Milked {p.Milkings}, given {p.MilkingsGiven}, last by {p.LastMilkedBy ?? "nobody"}."
            : $"Not lactating. Milked {p.Milkings}, given {p.MilkingsGiven}.");
        Theme.MutedText($"Expecting: {PregnancyBook.ChildrenExpected(p)}. Children born: {p.ChildrenBorn}. Family tag: {engine.OwnKinAt(now)?.Format() ?? "none"}. Milk command found: {(SlappyCommands.Found ? "yes" : "no")}.");
        foreach (var (who, kin) in engine.Kins)
            Theme.MutedText($"  {NameOf(who)}: born {kin.Born}, fathered {kin.Fathered}, milkings {kin.Milkings}, expecting {kin.Expecting}, milk {kin.Milk}");
        Theme.MutedText($"Bump tag: {engine.OwnBumpAt(now)?.Format() ?? "none"}. Kicks felt {p.KicksFelt}, rubs given {p.RubsGiven}, rubs had {p.RubsReceived}, kicks in all {p.KicksTotal}.");
        foreach (var (who, bump) in engine.Bumps)
            Theme.MutedText($"  {NameOf(who)}: kicks {bump.Kicks}, rubs {bump.Rubs}, labour {bump.Labour}");
        if (ImGui.Button("Start lactation")) engine.DebugLactation(now, false);
        ImGui.SameLine();
        if (ImGui.Button("Stop lactation")) Lactation.Clear(p);
        ImGui.SameLine();
        if (ImGui.Button("Fill the milk")) engine.DebugLactation(now, true);
        ImGui.SameLine();
        if (ImGui.Button("Make aching")) p.Aching = true;
        ImGui.SameLine();
        if (ImGui.Button("Test milk")) SlappyCommands.Milk();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Runs Slappy & Grabby's milk command now, whatever the settings say.");
        if (scene.DebugPartnerActive)
        {
            var theirs = scene.DebugKin ?? new KinTag(0, 0, 0, 0);
            if (ImGui.Button("Simulated player: has a family tag")) scene.DebugKin = scene.DebugKin is null ? new KinTag(1, 0, 0, 0) : null;
            ImGui.SameLine();
            if (ImGui.Button("is milked")) scene.DebugKin = theirs with { Milkings = theirs.Milkings + 1 };
            ImGui.SameLine();
            if (ImGui.Button("expects twins")) scene.DebugKin = theirs with { Expecting = ChildTraits.TwinCount };
            ImGui.SameLine();
            if (ImGui.Button("has milk")) scene.DebugKin = theirs with { Milk = theirs.Milk >= KinTag.MilkReady ? KinTag.MilkNone : KinTag.MilkFull };
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Stand close: the HUD then offers to milk them.");
            ImGui.SameLine();
            if (ImGui.Button("asks to milk me") && engine.SelfKey is { } self)
                scene.DebugMilk = new MilkTag(BondHashes.Of(self), (scene.DebugMilk?.Count ?? 0) % MilkTag.MaxCount + 1);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Goes by \"Who else can milk me\" in Settings, and they have to stand within 5 yalms.");
        }
        if (scene.DebugPartnerActive)
        {
            var bump = scene.DebugBump ?? new BumpTag(0, 0, false);
            if (ImGui.Button("Simulated player: is confirmed pregnant")) scene.DebugBump = scene.DebugBump is null ? new BumpTag(0, 0, false) : null;
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Stand close: the HUD then offers to rub their belly.");
            ImGui.SameLine();
            if (ImGui.Button("kicks")) scene.DebugBump = bump with { Kicks = bump.Kicks + 1 };
            ImGui.SameLine();
            if (ImGui.Button("is rubbed")) scene.DebugBump = bump with { Rubs = bump.Rubs + 1 };
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Within 15 seconds of your asking, it counts as your rub.");
            ImGui.SameLine();
            if (ImGui.Button("in labour")) scene.DebugBump = bump with { Labour = !bump.Labour };
            ImGui.SameLine();
            if (ImGui.Button("asks to rub me") && engine.SelfKey is { } rubbed)
                scene.DebugRub = new RubTag(BondHashes.Of(rubbed), (scene.DebugRub?.Count ?? 0) % RubTag.MaxCount + 1);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Goes by \"Who can rub my belly\" in Settings. Within 5 yalms they also count as company in labour.");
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

    /// A belly that grows through the pregnancy, drawn on the body's own belly bone.
    private void DrawBellyGrowth()
    {
        ImGuiHelpers.ScaledDummy(2f);
        ImGui.TextColored(Theme.Pink, "孕肚实时成长");
        var grow = settings.GrowBelly;
        if (ImGui.Checkbox("孕期内让我的肚子逐渐变大", ref grow))
        {
            settings.GrowBelly = grow;
            settings.Save();
        }
        ImGui.BeginDisabled(!grow);
        var size = settings.BellySize * 100f;
        ImGui.SetNextItemWidth(200 * Scale);
        if (ImGui.SliderFloat("足月尺寸", ref size, 50f, 300f, "%.0f%%")) settings.BellySize = size / 100f;
        if (ImGui.IsItemDeactivatedAfterEdit()) settings.Save();
        ImGui.EndDisabled();
        var clothes = settings.BellyClothes * 100f;
        ImGui.SetNextItemWidth(200 * Scale);
        if (ImGui.SliderFloat("衣物跟随孕肚", ref clothes, 0f, 100f, "%.0f%%")) settings.BellyClothes = clothes / 100f;
        if (ImGui.IsItemDeactivatedAfterEdit()) settings.Save();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("大多数衣物不会跟随腹部骨骼移动，大肚子容易穿模。\n调高：更多隆起由腰部骨骼带动，衣物会随腰部扩张从而减少穿模，但圆润度略降。\n0%：最圆润的孕肚，适合裸身或专为孕肚制作的衣物。此设置对所有可见孕肚生效。");
        var others = settings.ShowOthersBellies;
        if (ImGui.Checkbox("显示其他玩家成长中的孕肚", ref others))
        {
            settings.ShowOthersBellies = others;
            settings.Save();
        }
        if (bridges.Belly.Problem is { } problem) ImGui.TextColored(Theme.Warning, problem);
        else if (bridges.BellyAmount > 0) ImGui.TextColored(Theme.Good, $"当前生效中：足月进度的 {bridges.BellyAmount:P0}（使用骨骼：{bridges.Belly.LastUsed}）。");
        Theme.MutedWrapped("确认怀孕后，孕肚会每天逐渐变大直至分娩，无需额外配置。在带腹部骨骼的体型（如 Eve、Rue 或 YAS）上效果最佳；其他体型会表现为腰部增宽。若衣物穿模，可调高「衣物跟随孕肚」或降低尺寸。由 Corruption 自行绘制，安装 Corruption 的玩家可互相看到彼此孕肚，未安装者不可见。可与下方选择的孕肚设计或模组同时生效。");
    }

    private static readonly string[] MilkConsentNames = ["无人", "场景伙伴与羁绊伙伴", "附近任何人"];

    /// Lactation after a birth, and whether a milking is drawn.
    private void DrawLactationSettings(SceneEngine engine)
    {
        var p = engine.Save.Pregnancy;
        ImGuiHelpers.ScaledDummy(2f);
        ImGui.TextColored(Theme.Pink, "泌乳与挤奶");
        var on = p.LactationEnabled;
        if (ImGui.Checkbox("分娩后进入泌乳期", ref on)) engine.SetLactation(on);
        if (settings.ClimaxEffect != ClimaxEffect.Cummy)
        {
            ImGui.BeginDisabled(!on);
            var show = p.ShowMilk;
            if (ImGui.Checkbox("通过 Slappy & Grabby 展示喷奶效果", ref show)) engine.SetShowMilk(show);
            var grope = p.GropeOnMilk;
            if (ImGui.Checkbox("手动挤奶时将手放到胸部", ref grope)) engine.SetGropeOnMilk(grope);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("调用 Slappy & Grabby 的 Grab Tits 持续几秒：自己挤奶时扶自己胸，\n帮伙伴挤奶时扶对方胸。对方需为已配对且对你开启 Touch 的 Slappy 伙伴。");
            ImGui.EndDisabled();
        }
        var consent = (int)p.MilkedBy;
        ImGui.SetNextItemWidth(260 * Scale);
        if (ImGui.Combo("允许谁为我挤奶", ref consent, MilkConsentNames, MilkConsentNames.Length)) engine.SetMilkedBy((MilkConsent)consent);
        var now = DateTime.UtcNow;
        if (engine.IsLactating(now))
            ImGui.TextColored(Theme.Good, $"当前泌乳中：奶量 {Math.Floor(engine.MilkLevel(now)):0}%，剩余 {ProfileTimers.Describe(p.LactatingUntilUtc - now)}{(p.Aching ? "，涨痛中" : "")}。");
        Theme.MutedWrapped($"分娩后会开启 {Lactation.Days} 天的泌乳期。奶水会在 {Lactation.HoursToFull:0} 小时内涨满，泌乳期间兴奋度累积稍快。场景中高潮会自动挤奶，也可随时通过「档案」页、悬浮窗或 /corr milk 挤奶；每次可获少量 Sins，且每天挤奶可延长 1 天泌乳期（最长 {Lactation.MaxDays} 天）。涨奶满一天未挤会涨痛并减慢兴奋度，直到挤奶为止。若上方允许，附近其他 Corruption 玩家也可从悬浮窗或选中你输入 /corr milk 帮你挤奶。配合 Slappy & Grabby 会展示喷奶效果。关闭此项会立即结束泌乳。");
    }

    private static readonly string[] RubConsentNames = ["无人", "场景伙伴、羁绊伙伴与孩子父亲", "附近任何人"];

    /// Who may rub the belly, and what there is to do during a pregnancy.
    private void DrawCareSettings(SceneEngine engine)
    {
        var p = engine.Save.Pregnancy;
        ImGuiHelpers.ScaledDummy(2f);
        ImGui.TextColored(Theme.Pink, "孕期互动与分娩");
        var consent = (int)p.RubbedBy;
        ImGui.SetNextItemWidth(320 * Scale);
        if (ImGui.Combo("允许谁抚摸我的肚子", ref consent, RubConsentNames, RubConsentNames.Length)) engine.SetRubbedBy((MilkConsent)consent);
        var rubHand = settings.ShowBellyRub;
        if (ImGui.Checkbox("抚摸肚子时做出手抚腹部动作", ref rubHand))
        {
            settings.ShowBellyRub = rubHand;
            settings.Save();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("右手会轻放至腹部画小圈抚摸几秒。\n由 Corruption 自行绘制（与孕肚相同），目前仅在你自己屏幕可见。");
        var labour = p.LabourEnabled;
        if (ImGui.Checkbox("分娩前进入产程", ref labour)) engine.SetLabour(labour);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("开启：到预产期后等待你主动开始分娩，再配合宫缩用力生下宝宝。\n关闭：跳过产程，到预产期直接分娩，无需额外操作。\n分娩中途关闭此项会立即完成分娩。");
        ImGui.BeginDisabled(!labour);
        var lie = settings.LieInLabour;
        if (ImGui.Checkbox("分娩时仰躺姿态", ref lie))
        {
            settings.LieInLabour = lie;
            settings.Save();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("分娩且站立不动时，角色会仰躺并屈膝分开双腿。\n由 Corruption 自行绘制，安装 Corruption 的玩家可见，未安装者不可见。\n播放表情、坐下、骑乘或行走时保持原有动作。");
        DrawNewbornSettings();
        var sounds = settings.LabourSounds;
        if (ImGui.Checkbox("分娩音效", ref sounds))
        {
            settings.LabourSounds = sounds;
            settings.Save();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("宫缩喘息、用力呼气与出生音效，仅自己可听见。\n通过 Windows 音频播放而非游戏音轨，请使用此处滑块调节音量。");
        if (sounds)
        {
            ImGui.SameLine();
            var volume = settings.LabourSoundVolume * 100f;
            ImGui.SetNextItemWidth(160 * Scale);
            if (ImGui.SliderFloat("##labourVolume", ref volume, 0f, 100f, "音量 %.0f%%")) settings.LabourSoundVolume = Math.Clamp(volume / 100f, 0f, 1f);
            if (ImGui.IsItemDeactivatedAfterEdit())
            {
                settings.Save();
                bridges.Sounds.Play(Game.LabourSounds.Sound.Push, settings.LabourSoundVolume);
            }
        }
        if (settings.ClimaxEffect != ClimaxEffect.Cummy)
        {
            var push = p.ShowPush;
            if (ImGui.Checkbox("每次用力通过 Slappy & Grabby 触发身体绷紧效果", ref push)) engine.SetShowPush(push);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("分娩每次用力时会触发 Slappy & Grabby 的喷射动作以表现身体用力，其他 Slappy 用户也可看到。\n需在 Slappy & Grabby 的 Configure Holes 中配置好阴道部位并开启 Cum。");
        }
        ImGui.EndDisabled();
        // About other players, so it doesn't depend on your own labour being on.
        var othersLie = settings.ShowOthersLabour;
        if (ImGui.Checkbox("显示其他玩家分娩时的仰躺姿态", ref othersLie))
        {
            settings.ShowOthersLabour = othersLie;
            settings.Save();
        }
        Theme.MutedWrapped($"照料度：确认怀孕后拥有 0–{Nurture.Max:0} 的照料度，只增不减。每日嘴馋、场景时长、摸肚子、胎动、商店「产检」与分娩用力均可提升；分娩按此结算奖励：{Nurture.CaredForFrom:0} 起「细心照料」（Sins ×1.25），{Nurture.CherishedFrom:0} 起「倍加珍爱」（Sins ×1.5 且泌乳期延长 1 天），满 {Nurture.Max:0} 为「悉心呵护」（Sins ×2、泌乳期延长 2 天、每个孩子额外获得第 3 项特质）。可在「档案」页查看。");
        Theme.MutedWrapped($"摸肚子与胎动：每天可在「档案」页、悬浮窗或输入 /corr rub 摸自己肚子一次。若上方允许，{Labour.ReachYalms:0} 米内其他 Corruption 玩家也可从悬浮窗或选中你输入 /corr rub 抚摸（每人每天计 1 次，每日最多 3 次）。第 {PregnancyBook.KickDay:0} 天起场景中会不时出现胎动，身旁玩家也能感受到。");
        Theme.MutedWrapped($"孕期阶段加成：孕早期每天初起会有些反胃，进行 5 分钟场景或满足嘴馋即可舒缓并提升当日兴奋度累积；孕中期在被观看或多人场景时获得「孕期光彩」（经验 ×{PregnancyBook.GlowTickXp:0.##}）；孕晚期与父亲或羁绊伙伴共处场景时获得「亲密」（经验 ×{PregnancyBook.ClosenessTickXp:0.##}），且第 {PregnancyBook.MilkComingDay:0} 天起开始分泌初乳。");
        Theme.MutedWrapped($"分娩：到达预产期后会收到提醒，并在你从「档案」页、悬浮窗或输入 /corr labour 开始分娩前一直等待。每 {Labour.Every:0} 秒出现一次宫缩；点击「用力」或输入 /corr push 完成 {Labour.Pushes} 次即可生下宝宝（约 1 分钟），身旁有 Corruption 玩家陪伴时只需 {Labour.PushesWithCompany} 次。开始分娩后不做操作也会在 5 分钟后自行出生。关闭上方「分娩前进入产程」即可恢复为到期自动分娩。");
    }

    /// The whole-pregnancy belly, which goes on once a pregnancy is confirmed whether or not tier visuals are on.
    private void DrawBellyPicker(PregnancyState p)
    {
        ImGuiHelpers.ScaledDummy(2f);
        ImGui.TextColored(Theme.Pink, "怀孕腹部");
        var slot = new VisualSlot(p.Visuals, PregnancyVisualPlan.BellyKey, "孕肚", Theme.Pink);
        p.Visuals.TryGetValue(slot.Key, out var choice);
        ImGui.SameLine();
        Theme.MutedWrapped(VisualSet.Describe(choice));
        Theme.MutedWrapped("可同时组合 1 个 Glamourer 设计和任意数量的 Penumbra 模组；确认怀孕后整个孕期开启，分娩时卸下。开启层级外观时，某个孕期的专属外观会在该孕期取代它。已同步的玩家看到它，就像看到你外观的其他变化一样。");

        ImGui.PushID("belly");
        if (Theme.Choice("bellyKind", VisualKindNames, ref bellyKind)) bellyFilter = "";
        switch (bellyKind)
        {
            case 0:
                if (choice is not null && ImGui.Button("清除孕肚的全部外观选择")) SetVisual(slot, null);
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
                Theme.MutedWrapped($"×1 为正常值：排卵日最高 {CycleClock.PhaseOf(5).ConceptionChance:P0}。只有伙伴的内射才能让你怀孕，每次判定一次。使用 Slappy & Grabby 时需要已连接 Slappy 并在设置中保持开启「接受内射：阴道」。使用 Cummy 时需要开启「伙伴高潮时获得叠层」、Cummy 插件 API 6 且未在 Cummy 中屏蔽「内射：阴道」；直接从 Cummy 菜单发出的内射也会判定，每个伙伴每分钟最多一次。射在外面不会受孕，射进后穴只有在开启下方选项时才会受孕。");
                var untagged = p.AllowUntaggedBreeders;
                if (ImGui.Checkbox("未安装 Corruption 的伙伴也能让我怀孕", ref untagged))
                {
                    p.AllowUntaggedBreeders = untagged;
                    scene.SaveProgress();
                }
                Theme.MutedWrapped("关闭：只有自身 Corruption 启用了「我可以播种」的伙伴才能让你受孕。开启：未安装 Corruption 的伙伴也会按你的几率判定（例如通过 Slappy 链接射入你体内的伙伴）。对方只会在你本机记录为父亲，不会向其发送任何数据。");
                var anal = p.AnalCanConceive;
                if (ImGui.Checkbox("后穴内射也能让我怀孕", ref anal))
                {
                    p.AnalCanConceive = anal;
                    scene.SaveProgress();
                }
                Theme.MutedWrapped("关闭：只有阴道内射会触发受孕判定。开启：后穴内射也会按相同几率判定。");
                if (settings.ClimaxEffect == ClimaxEffect.Cummy)
                {
                    if (!cummy.HasV6)
                        ImGui.TextColored(Theme.Warning, cummy.IsAvailable
                            ? "你的 Cummy 版本太旧，不支持内射，更新之前无法受孕。"
                            : "Cummy 未连接，安装并更新之前无法受孕。");
                }
                // With both chosen, Cummy's creampies are enough on their own.
                else if (settings.ClimaxEffect == ClimaxEffect.Both && cummy.HasV6) { }
                else if (!slappy.IsAvailable) SlappyNotice.Draw(slappy, settings, "pregnancy");
                else if (!settings.TakePussyCreampies)
                    ImGui.TextColored(Theme.Warning, anal && settings.TakeAssCreampies
                        ? "你在「设置 → 联动」中关闭了阴道内射，目前只有后穴内射能让你怀孕。"
                        : "你在「设置 → 联动」中关闭了阴道内射，目前无法受孕。");
                DrawBellyPicker(p);
                DrawBellyGrowth();
                DrawLactationSettings(engine);
                DrawCareSettings(engine);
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
