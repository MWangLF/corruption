using System;
using System.Numerics;
using Corruption.Core;
using Corruption.Scene;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace Corruption.Windows;

/// The optional at-a-glance view. Hidden in cutscenes and GPose along with the rest of the UI, by Dalamud.
public sealed class HudWindow : Window
{
    private const ImGuiWindowFlags BaseFlags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.AlwaysAutoResize
        | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoSavedSettings;

    private const float BaseWidth = 230f;

    private static readonly float[] Scales = [0.85f, 1f, 1.25f];

    private readonly Settings settings;
    private readonly SceneService scene;
    private readonly Balance balance;
    /// Opened and closed by the menu button.
    private readonly Window mainWindow;

    public HudWindow(Settings settings, SceneService scene, Balance balance, Window mainWindow) : base("Corruption 悬浮窗###CorruptionHud", BaseFlags)
    {
        this.settings = settings;
        this.scene = scene;
        this.balance = balance;
        this.mainWindow = mainWindow;
        RespectCloseHotkey = false;
        IsOpen = true;
        Position = new Vector2(settings.HudX, settings.HudY);
        PositionCondition = ImGuiCond.Appearing;
    }

    /// Shown when turned on, and during a scene with a partner if that's chosen. A scene counts from its first verified
    /// tick until it has ended, so a brief interruption doesn't make the HUD blink. Labour always shows it, since the
    /// Push button is on it and labour only lasts a few minutes.
    public override bool DrawConditions()
        => scene.Engine is { } engine
           && (settings.ShowHud || engine.InLabour || settings.HudDuringScenes && engine.Status.SceneStartedUtc is not null);

    public override void PreDraw()
        => Flags = settings.HudLocked ? BaseFlags | ImGuiWindowFlags.NoMove : BaseFlags;

    public override void Draw()
    {
        using var content = Theme.Content();
        TourService.AnchorRect(TourAnchors.Hud, ImGui.GetWindowPos(), ImGui.GetWindowPos() + ImGui.GetWindowSize());
        if (scene.Engine is not { } engine) return;
        if (engine.IsExcluded)
        {
            Theme.MutedText(SceneCheck.Describe(SceneFailure.Lalafell));
            return;
        }
        var size = Scales[Math.Clamp(settings.HudSize, 0, Scales.Length - 1)];
        var font = size < 1f ? Theme.Compact : size > 1f ? Theme.Emphasis : null;
        using var hudFont = font?.Push();
        var width = BaseWidth * size * ImGuiHelpers.GlobalScale;

        var save = engine.Save;
        var status = engine.Status;
        var tier = Progression.TierOf(save.Level);
        var stateColor = Theme.StateColor(status.State);
        var spacing = ImGui.GetStyle().ItemSpacing.X;

        // Row 1: who you are on the left, the menu on the right. The HUD widens rather than letting them overlap.
        var label = $"{Progression.TierName(tier)} ♥ {save.Level} 级";
        if (save.Prestige > 0) label += $" {PrestigeRules.Label(save.Prestige, balance.StarsWithBonus)}";
        var buttonWidth = Theme.IconOnlyButtonWidth(FontAwesomeIcon.Bars);
        width = MathF.Max(width, Theme.PillWidth(label) + spacing * 2 + buttonWidth);
        var left = ImGui.GetCursorScreenPos().X;
        ImGui.Dummy(new Vector2(width, 0));

        Theme.Pill(label, Theme.TierColor(tier));
        ImGui.SameLine();
        ImGui.SetCursorScreenPos(new Vector2(left + width - buttonWidth, ImGui.GetItemRectMin().Y));
        if (ImGuiComponents.IconButton(FontAwesomeIcon.Bars)) mainWindow.Toggle();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(mainWindow.IsOpen ? "关闭 Corruption" : "打开 Corruption");

        // The title, and a moon event while one is on.
        var title = TitleBook.Equipped(save);
        var moon = engine.MoonAt(DateTime.UtcNow);
        if (title is not null)
            ImGui.TextColored(new Vector4(PlateComposer.TitleColor(title), 1f), title.Name);
        if (moon.IsEvent)
        {
            if (title is not null) ImGui.SameLine();
            Theme.Icon(FontAwesomeIcon.Moon, Theme.VioletSoft);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip($"{EorzeaMoon.Name(moon.Phase)}：{EorzeaMoon.Effect(moon.Phase, balance)}。剩余 {MainWindow.Left(moon.PhaseEndsUtc - DateTime.UtcNow)}。");
        }

        // Row 2: the bars, exactly the HUD's width.
        Theme.XpBar(save.Xp, Progression.XpToNext(save.Level, balance), width: width);
        Theme.ArousalBar(save.Arousal, width: width);
        Theme.EdgeBar(engine.EdgeFraction, engine.EdgeDraining, width);
        if (engine.IsLactating(DateTime.UtcNow)) Theme.MilkBar(engine.MilkLevel(DateTime.UtcNow), save.Pregnancy.Aching, width);

        // Row 3: the scene state, and why it isn't earning, wrapped to the HUD.
        // Everything below wraps at the HUD's edge, so a long name or message can't stretch it.
        ImGui.PushTextWrapPos(left + width - ImGui.GetWindowPos().X);
        Theme.StatusPill(Theme.StateName(status.State), stateColor);
        if (status.State is SceneState.Waiting or SceneState.Paused) ImGui.TextColored(stateColor, SceneCheck.Describe(status.Failure));

        if (status.Partner is { } partner) Line(FontAwesomeIcon.UserFriends, partner.Name, Theme.PinkSoft);
        else if (status.Act is { Solo: true })
        {
            var soloLeft = engine.SoloSecondsLeft(DateTime.UtcNow);
            Line(FontAwesomeIcon.User, soloLeft > 0 ? $"单人，剩余 {Math.Ceiling(soloLeft / 60):0} 分钟" : "单人，今天已无时长",
                soloLeft > 0 ? Theme.VioletSoft : Theme.Warning);
        }
        if (status.Act is { } act) Line(FontAwesomeIcon.Fire, act.DisplayName, Theme.VioletSoft);
        if (engine.IsPentUp)
            Line(FontAwesomeIcon.Fire, $"积压，剩余 {Math.Ceiling(save.PentUpSecondsLeft / 60):0} 分钟", Theme.Warning);
        if (engine.IsGroupScene) Line(FontAwesomeIcon.Users, $"{engine.GroupSize} 人多人场景", Theme.PinkSoft);
        if (status.Watchers > 0) Line(FontAwesomeIcon.Eye, status.Watchers == 1 ? "1 人观看" : $"{status.Watchers} 人观看", Theme.Pink);
        if (status.SceneStartedUtc is { } started)
        {
            var elapsed = DateTime.UtcNow - started;
            var line = $"{(int)elapsed.TotalMinutes}:{elapsed.Seconds:00}";
            if (status.Fatigue < 1) line += $"  疲劳 {status.Fatigue:P0}";
            Line(FontAwesomeIcon.Clock, line, Theme.Muted);
        }

        FinishControls.Cum(engine);
        FinishControls.Draw(engine, settings, width, compact: true);
        DrawStage(engine);
        DrawMilk(engine);
        DrawMilkOther(engine);
        DrawLabour(engine);
        DrawRub(engine);

        ImGui.PopTextWrapPos();

        DrawBaby(save, width);
        DrawEffects(save);
        SavePosition();
    }

    /// Watching a performer, and the switch for being one. The switch only shows where it makes sense: in an act, or
    /// while already on stage.
    private static void DrawStage(SceneEngine engine)
    {
        if (engine.Audience is { } audience)
        {
            var left = audience.SecondsLeft;
            Line(FontAwesomeIcon.TheaterMasks,
                left > 0 ? $"观众席：{audience.Performer.Name}，今日剩余 {Math.Ceiling(left / 60):0} 分钟"
                    : $"观众席：{audience.Performer.Name}。今日观众时长已用完。",
                left > 0 ? Theme.VioletSoft : Theme.Warning);
        }
        if (engine.OnStage) Line(FontAwesomeIcon.TheaterMasks, "登台表演中", Theme.Pink);
        if (!engine.OnStage && engine.Status.Act is null) return;
        if (ImGui.SmallButton(engine.OnStage ? "离开舞台" : "登台表演")) Notifier.Info(engine.ToggleStage());
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("登台后，观看你的 Corruption 玩家将作为观众获得少量收益。\n这不会影响你自己的场景。输入 /corr stage 效果相同。");
    }

    /// The Milk button while lactating. It says why when it can't.
    private static void DrawMilk(SceneEngine engine)
    {
        var now = DateTime.UtcNow;
        if (!engine.IsLactating(now)) return;
        if (ImGui.SmallButton("挤奶") && engine.MilkByHand(now) is { } refusal) Notifier.Info(refusal);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip($"奶量达到 {Lactation.MilkFrom:0}% 以上时可随时挤空并赚取少量 Sins。\n场景中高潮也会自动挤奶。输入 /corr milk 效果相同。");
    }

    /// In labour: whether a contraction is open, the pushes counted, the time left, and the Push button.
    private static void DrawLabour(SceneEngine engine)
    {
        if (engine.LabourDue)
        {
            Line(FontAwesomeIcon.Heartbeat, "已到预产期", Theme.Pink);
            if (ImGui.SmallButton("开始分娩") && engine.StartLabour(DateTime.UtcNow) is { } notNow) Notifier.Info(notNow);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("分娩只在你主动开启时开始，不会擅自打断。整个用力过程约需一分钟。\n副本、战斗、过场动画、骑乘坐骑或播放表情/场景时无法开始。输入 /corr labour 效果相同。");
        }
        if (!engine.InLabour) return;
        var p = engine.Save.Pregnancy;
        var elapsed = Labour.Elapsed(p);
        var open = Labour.IsOpenAt(elapsed);
        var pushed = p.LabourPushedContraction == Labour.ContractionAt(elapsed);
        Line(FontAwesomeIcon.Heartbeat,
            open ? pushed ? "宫缩：已用力" : "宫缩：现在用力！" : $"下次宫缩还剩 {Math.Ceiling(Labour.UntilOpen(elapsed)):0} 秒",
            open && !pushed ? Theme.Pink : Theme.Muted);
        if (ImGui.SmallButton($"用力 {p.LabourPushes}/{engine.PushesNeeded}") && engine.Push(DateTime.UtcNow) is { } refusal) Notifier.Info(refusal);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip($"每次宫缩用力一次。共需 {Labour.Pushes} 次完成分娩，身旁有 Corruption 玩家陪伴时只需 {Labour.PushesWithCompany} 次。\n错过没有惩罚，倒计时结束也会自行出生。输入 /corr push 效果相同。");
        ImGui.SameLine();
        var left = p.LabourSecondsLeft ?? 0;
        Theme.MutedText($"剩余 {(int)left / 60}:{(int)left % 60:00}");
    }

    /// Belly rubs: your own once a day, and one for a confirmed carrier close by: your target first, then your partner.
    private void DrawRub(SceneEngine engine)
    {
        var now = DateTime.UtcNow;
        var p = engine.Save.Pregnancy;
        var own = PregnancyBook.IsConfirmed(p) && p.SelfRubDay != Nurture.Day(now);
        if (own)
        {
            if (ImGui.SmallButton("摸肚子") && engine.RubOwnBelly(now) is { } refusal) Notifier.Info(refusal);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"每天可随时抚摸一次：照料度 +{Nurture.SelfRub:0}。输入 /corr rub 效果相同。");
        }
        var who = scene.TargetPeer() is { } target && engine.CanRub(target) ? target
            : engine.Status.Partner is { } partner && engine.CanRub(partner) ? partner : null;
        if (who is null) return;
        if (own) ImGui.SameLine();
        if (ImGui.SmallButton($"摸 {who.Name.Split(' ')[0]} 的肚子") && engine.RubOther(now, who) is { } why) Notifier.Info(why);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip($"{who.Name} 已怀孕。点击发送抚摸请求，是否生效由对方设置决定。\n选中对方输入 /corr rub 效果相同。");
    }

    /// A button to milk someone else: your target when they have milk and stand close, otherwise your scene partner.
    private void DrawMilkOther(SceneEngine engine)
    {
        var who = scene.TargetPeer() is { } target && engine.CanMilk(target) ? target
            : engine.Status.Partner is { } partner && engine.CanMilk(partner) ? partner : null;
        if (who is null) return;
        if (ImGui.SmallButton($"帮 {who.Name.Split(' ')[0]} 挤奶") && engine.MilkOther(DateTime.UtcNow, who) is { } refusal) Notifier.Info(refusal);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip($"{who.Name} 当前可以挤奶。点击发送请求，是否生效由对方设置决定。\n选中对方输入 /corr milk 效果相同。");
    }

    /// A small growing baby while pregnant, with the days to go beside it.
    private static void DrawBaby(CharacterSave save, float width)
    {
        var p = save.Pregnancy;
        if (!PregnancyBook.IsConfirmed(p)) return;
        var now = DateTime.UtcNow;
        var days = PregnancyBook.DaysPregnant(p, now);
        BabyIllustration.Draw(MathF.Min(64 * ImGuiHelpers.GlobalScale, width * 0.3f), days / PregnancyBook.DaysLong);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip($"大约相当于 {BabyIllustration.SizeOn(days)}");
        ImGui.SameLine();
        ImGui.BeginGroup();
        var labour = Labour.IsOn(p);
        ImGui.TextColored(Theme.PinkSoft, labour ? "分娩中" : PregnancyBook.ExpectsTwins(p) ? "怀有双胞胎" : "已怀孕");
        var left = Math.Ceiling((p.DueUtc!.Value - now).TotalDays);
        if (!labour) Theme.MutedText(left <= 1 ? "今日预产期" : $"距预产期 {left:0} 天");
        var outcome = Nurture.Outcome(p.Nurture);
        Theme.MutedText($"照料度 {Math.Floor(p.Nurture):0}{(outcome == BirthOutcome.None ? "" : $" · {Nurture.Name(outcome)}")}");
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("本次怀孕获得的照料程度。分娩奖励按此结算：可在「档案」页查看提升方式。");
        if (p.Craving is { } craving && !p.CravingMet) Theme.MutedText($"嘴馋：{CravingBook.Describe(craving)}");
        ImGui.EndGroup();
    }

    /// One icon per item working now, with what's left on hover.
    private static void DrawEffects(CharacterSave save)
    {
        var now = DateTime.UtcNow;
        var first = true;
        foreach (var (id, effect) in save.Effects)
        {
            if (!ItemBook.IsActive(save, id, now) || ItemCatalog.Find(id) is not { } item) continue;
            if (!first) ImGui.SameLine();
            first = false;
            Theme.Icon(ItemIcons.Of(id), Theme.PinkSoft);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"{item.Name}: {ItemIcons.Remaining(effect, now)}\n{item.Effect}");
        }
    }

    private static void Line(FontAwesomeIcon icon, string text, Vector4 color)
    {
        Theme.Icon(icon, color);
        ImGui.SameLine();
        ImGui.TextColored(color, text);
    }

    private void SavePosition()
    {
        if (settings.HudLocked) return;
        var pos = ImGui.GetWindowPos();
        if ((pos.X != settings.HudX || pos.Y != settings.HudY) && !ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            settings.HudX = pos.X;
            settings.HudY = pos.Y;
            settings.Save();
        }
    }
}
