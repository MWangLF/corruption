using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Bridges;
using Corruption.Core;
using Corruption.Game;
using Corruption.Ipc;
using Corruption.Mods;
using Corruption.Plate;
using Corruption.Scene;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace Corruption.Windows;

public sealed partial class MainWindow : Window
{
    private enum Page { Profile, Goals, Shop, Nearby, Acts, Nameplate, Settings, Debug }

    private static readonly string[] HudSizes = ["小", "中", "大"];

    /// What the scene needs, in the order the check tests it.
    private static readonly (SceneFailure Failure, string Text)[] Conditions =
    [
        (SceneFailure.NoKnownAct, "你正在演已知的表演"),
        (SceneFailure.NoPartner, "附近有人装了 Corruption"),
        (SceneFailure.PartnerTooFar, "你在 3 米以内"),
        (SceneFailure.NoPartnerDeclaration, "他们正在演已知的表演"),
        (SceneFailure.PartnerEmoteMismatch, "你能看到他们在演这个"),
    ];


    private readonly Settings settings;
    private readonly Balance balance;
    private readonly SceneService scene;
    private readonly ActsService acts;
    private readonly PenumbraIpc penumbra;
    private readonly SimpleHeelsIpc heels;
    private readonly CummyBridge cummy;
    private readonly SlappyBridge slappy;
    private readonly BridgeHub bridges;
    private readonly PlateRenderer plateRenderer;
    private readonly ActDetector detector;
    private readonly RewardPopup popup;

    private Page page = Page.Profile;
    private string filter = "";
    private bool confirmingReset;
    private int rowsVersion = -1;
    private string rowsFilter = "";
    private List<ModRow> rows = [];
    private int newCount;
    private bool helpDrawn;

    public MainWindow(Settings settings, Balance balance, SceneService scene, ActsService acts, PenumbraIpc penumbra,
        SimpleHeelsIpc heels, CummyBridge cummy, SlappyBridge slappy, BridgeHub bridges, PlateRenderer plateRenderer, ActDetector detector, RewardPopup popup)
        : base("Corruption###CorruptionMain")
    {
        this.bridges = bridges;
        this.settings = settings;
        this.balance = balance;
        this.scene = scene;
        this.acts = acts;
        this.penumbra = penumbra;
        this.heels = heels;
        this.cummy = cummy;
        this.slappy = slappy;
        this.plateRenderer = plateRenderer;
        this.detector = detector;
        this.popup = popup;
        Size = new Vector2(660, 640);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(520, 420), MaximumSize = new Vector2(1400, 1600) };
        TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.QuestionCircle,
            Click = _ => HelpLinks.RequestOpen(),
            ShowTooltip = () => ImGui.SetTooltip("帮助与问题反馈"),
        });
        TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.Scroll,
            Click = _ => OpenChangelog?.Invoke(),
            ShowTooltip = () => ImGui.SetTooltip("新内容"),
        });
    }

    private static float Scale => ImGuiHelpers.GlobalScale;

    /// Where the window was last drawn, for the tour's bubble when it has nothing to point at.
    public Vector2 LastPosition { get; private set; }
    public Vector2 LastSize { get; private set; }

    /// Turns to a page by its name on the nav bar. The tour's way around; an unknown name does nothing.
    public void ShowPage(string name)
    {
        if (Enum.TryParse<Page>(name, out var target)) page = target;
    }

    public override void Draw()
    {
        using var content = Theme.Content();
        LastPosition = ImGui.GetWindowPos();
        LastSize = ImGui.GetWindowSize();
        fileDialog.Draw();
        HelpLinks.Draw();
        helpDrawn = true;
        if (scene.Engine is not { } engine)
        {
            Theme.MutedText("登录角色后才能使用。");
            return;
        }

        if (engine.IsExcluded)
        {
            DrawExcluded(engine);
            return;
        }

        var headerTop = ImGui.GetCursorScreenPos();
        var headerWidth = ImGui.GetContentRegionAvail().X;
        DrawHeader(engine);
        TourService.AnchorRect(TourAnchors.Header, headerTop, new Vector2(headerTop.X + headerWidth, ImGui.GetCursorScreenPos().Y - ImGui.GetStyle().ItemSpacing.Y));
        if (engine.Save.Setup is null)
        {
            ImGui.BeginChild("##setup", Vector2.Zero);
            DrawSetup();
            DrawBackup(engine, beforeSetup: true);
            ImGui.EndChild();
            return;
        }
        DrawNav();

        // The page leaves room for the integrations footer below it.
        var integrations = Integrations();
        var footer = FooterLines(integrations) * ImGui.GetFrameHeightWithSpacing() + ImGui.GetStyle().ItemSpacing.Y;
        ImGui.BeginChild("##page", new Vector2(0, -footer));
        switch (page)
        {
            case Page.Profile: DrawProfile(engine); break;
            case Page.Goals: DrawGoals(engine); break;
            case Page.Shop: DrawShop(engine); break;
            case Page.Nearby: DrawNearby(); break;
            case Page.Acts: DrawActs(); break;
            case Page.Nameplate: DrawNameplate(engine); break;
            case Page.Settings: DrawSettings(engine); break;
#if DEBUG
            case Page.Debug: DrawDebug(engine); break;
#endif
        }
        ImGui.EndChild();
        var footerTop = ImGui.GetCursorScreenPos();
        DrawFooter(integrations);
        TourService.AnchorRect(TourAnchors.Footer, footerTop, LastPosition + LastSize - ImGui.GetStyle().WindowPadding);
    }

    /// A collapsed window skips Draw, so its help popup is drawn here, after the window, with the spacing it has inside
    /// it. An expanded window keeps it in Draw: a popup from inside the window keeps the window focused, so Esc closes it.
    public override void PostDraw()
    {
        if (!helpDrawn)
        {
            using var content = Theme.Content();
            HelpLinks.Draw();
        }
        helpDrawn = false;
    }

    public override void OnClose()
    {
        HelpLinks.DropRequest();
        // The tour is about this window: closing it ends the tour.
        TourService.Current?.End();
    }

    /// What a Lalafell sees instead of everything else. Their progress is kept, so they can still back it up.
    private void DrawExcluded(SceneEngine engine)
    {
        Theme.CardBox("excluded", () => Theme.MutedWrapped(ExcludedNotice), stripe: Theme.Muted);
        DrawBackup(engine, beforeSetup: engine.Save.Setup is null);
    }

    public const string ExcludedNotice = "Corruption 是一款成人插件，不对拉拉菲尔族开放。"
        + "本角色的进度会保留，改变种族后会恢复。";

    /// Every integration: its name, whether it's there, whether Corruption needs it, and what that means.
    private (string Name, bool Ok, bool Required, string Detail)[] Integrations() =>
    [
        ("Penumbra", penumbra.IsAvailable, true, penumbra.IsAvailable ? "已连接" : "不可用。检测表演需要它。"),
        ("SimpleHeels", heels.IsAvailable, true, heels.IsAvailable ? "已连接" : "不可用。找到其他玩家需要它。"),
        // The integration chosen in Settings is needed; one that isn't chosen isn't used even when it's installed.
        settings.ClimaxEffect == ClimaxEffect.Slappy
            ? ("Cummy", true, false, "未使用：当前联动已设为 Slappy & Grabby")
            : ("Cummy", cummy.IsAvailable, true, cummy.IsAvailable ? cummy.Status : $"{cummy.Status}。这是当前所选联动，叠层、内射和怀孕需要它。"),
        settings.ClimaxEffect == ClimaxEffect.Cummy
            ? ("Slappy & Grabby", true, false, "未使用：当前联动已设为 Cummy")
            : ("Slappy & Grabby", slappy.IsAvailable, true, slappy.IsAvailable ? slappy.Status : $"{slappy.Status}。这是当前所选联动，高潮、内射和怀孕需要它。"),
        ("Glamourer", bridges.Glamourer.IsAvailable, false, bridges.Glamourer.IsAvailable ? "已连接，用于层级视觉" : "未安装。只有层级外观需要它。"),
        ("Moodles", bridges.Moodles.IsAvailable, false, bridges.Moodles.IsAvailable ? "已连接，用于状态图标" : "未安装。只有状态需要它。"),
        ("名牌", plateRenderer.IsAvailable, false, plateRenderer.IsAvailable ? "名牌覆盖层正在运行" : "覆盖层无法启动，本次会话已关闭"),
    ];

    private static float PillWidth(string name) => ImGui.CalcTextSize(name).X + 30f * Scale;

    private static float FooterGap => 6f * Scale;

    /// The support buttons sit at the right of the footer's first line, so pills there wrap short of them.
    private static float FooterSupportReserve => SupportLinks.Width + ImGui.GetStyle().ItemSpacing.X;

    /// Lines the footer takes at the current width, so the page above leaves room for all of them.
    private int FooterLines((string Name, bool Ok, bool Required, string Detail)[] items)
    {
        var avail = ImGui.GetContentRegionAvail().X;
        var lines = 1;
        var used = 0f;
        foreach (var item in items)
        {
            var width = PillWidth(item.Name);
            var limit = lines == 1 ? avail - FooterSupportReserve : avail;
            if (used > 0 && used + FooterGap + width > limit)
            {
                lines++;
                used = 0;
            }
            used += (used > 0 ? FooterGap : 0) + width;
        }
        return lines;
    }

    /// Every integration at a glance, on every page. Required ones are red when missing, optional ones just grey.
    private void DrawFooter((string Name, bool Ok, bool Required, string Detail)[] items)
    {
        ImGui.Separator();
        var start = ImGui.GetCursorPos();
        ImGui.SetCursorPosX(ImGui.GetContentRegionMax().X - SupportLinks.Width);
        SupportLinks.Draw();
        ImGui.SetCursorPos(start);

        var first = true;
        var firstLine = true;
        foreach (var (name, ok, required, detail) in items)
        {
            if (!first)
            {
                ImGui.SameLine(0, FooterGap);
                var room = ImGui.GetContentRegionAvail().X - (firstLine ? FooterSupportReserve : 0);
                if (room < PillWidth(name))
                {
                    ImGui.NewLine();
                    firstLine = false;
                }
            }
            first = false;
            Theme.StatusPill(name, ok ? Theme.Good : required ? Theme.Danger : Theme.Faint);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(detail);
        }
    }

    // ── Header and navigation ────────────────────────────────────────────────

    private void DrawHeader(SceneEngine engine)
    {
        var save = engine.Save;
        var tier = Progression.TierOf(save.Level);
        var status = engine.Status;

        var start = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var pad = new Vector2(14f, 11f) * Scale;
        var dl = ImGui.GetWindowDrawList();

        dl.ChannelsSplit(2);
        dl.ChannelsSetCurrent(1);
        ImGui.SetCursorScreenPos(start + pad);
        ImGui.BeginGroup();

        var inner = width - pad.X * 2f;
        using (Theme.HeadingFont.Push())
            ImGui.TextColored(Theme.TierColor(tier), Progression.TierName(tier));
        ImGui.SameLine();
        Theme.Pill($"等级 {save.Level}", Theme.Violet);
        if (save.Prestige > 0)
        {
            ImGui.SameLine();
            Theme.Pill(PrestigeRules.Label(save.Prestige, balance.StarsWithBonus), Theme.Warning);
        }
        if (save.Setup is not null)
        {
            ImGui.SameLine();
            Theme.Pill($"♦ {save.Wallet.Sins} Sins", Theme.PinkSoft);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("在商店里花掉。通过每日签到、场景、等级、目标和成就获得。");
        }

        var moon = engine.MoonAt(DateTime.UtcNow);
        ImGui.SameLine();
        Theme.Pill(EorzeaMoon.Name(moon.Phase), moon.IsEvent ? Theme.VioletSoft : Theme.Muted);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(moon.IsEvent
                ? $"{EorzeaMoon.Effect(moon.Phase, balance)}。剩余 {Left(moon.PhaseEndsUtc - DateTime.UtcNow)}。"
                : $"距离 {EorzeaMoon.Name(moon.NextEvent)} 还有 {Left(moon.NextEventUtc - DateTime.UtcNow)}：{EorzeaMoon.Effect(moon.NextEvent, balance)}。");

        var stateName = Theme.StateName(status.State);
        ImGui.SameLine(MathF.Max(inner - Theme.StatusPillWidth(stateName), ImGui.GetCursorPosX() - start.X) + 0f);
        Theme.StatusPill(stateName, Theme.StateColor(status.State));

        Theme.XpBar(save.Xp, Progression.XpToNext(save.Level, balance), width: inner);
        Theme.GradientBar((float)(save.Arousal / 100), Theme.PinkDeep, Theme.Pink,
            $"兴奋度 {PlateComposer.ArousalNumber(save.Arousal)}", width: inner - Theme.HeartsWidth() - 10f * Scale);
        ImGui.SameLine(0, 10f * Scale);
        ImGui.AlignTextToFramePadding();
        Theme.Hearts(save.Arousal);
        DrawHeaderCycle(save, inner);

        ImGui.EndGroup();
        var end = new Vector2(start.X + width, ImGui.GetItemRectMax().Y + pad.Y);

        dl.ChannelsSetCurrent(0);
        Theme.GradientRect(start, end, Theme.Alpha(Theme.VioletDeep, 0.55f), Theme.Alpha(Theme.PinkDeep, 0.40f), 10f * Scale);
        dl.ChannelsMerge();

        ImGui.SetCursorScreenPos(start);
        ImGui.Dummy(end - start);
    }

    /// A time left, like "2h 10m" or "45m".
    public static string Left(TimeSpan span)
        => span.TotalHours >= 1 ? $"{(int)span.TotalHours} 小时 {span.Minutes} 分" : $"{Math.Max(0, span.Minutes)} 分";

    private void DrawNav()
    {
        Nav(FontAwesomeIcon.Heart, "档案", Page.Profile);
        Nav(FontAwesomeIcon.Trophy, "目标", Page.Goals);
        Nav(FontAwesomeIcon.Store, "商店", Page.Shop);
        Nav(FontAwesomeIcon.UserFriends, "附近", Page.Nearby);
        Nav(FontAwesomeIcon.Fire, "表演", Page.Acts);
        Nav(FontAwesomeIcon.Tag, "名牌", Page.Nameplate);
        Nav(FontAwesomeIcon.Cog, "设置", Page.Settings);
#if DEBUG
        Nav(FontAwesomeIcon.Bug, "调试", Page.Debug);
#endif
        ImGui.NewLine();
        ImGuiHelpers.ScaledDummy(1f);
    }

    /// One nav button, wrapping to the next line when it wouldn't fit on this one.
    private void Nav(FontAwesomeIcon icon, string text, Page target)
    {
        if (ImGui.GetContentRegionAvail().X < Theme.NavButtonWidth(icon, text)) ImGui.NewLine();
        if (Theme.NavButton(icon, text, page == target)) page = target;
        TourService.Anchor(TourAnchors.Nav(target.ToString()));
        ImGui.SameLine(0, 4f * Scale);
    }

    // ── First-time setup ─────────────────────────────────────────────────────

    /// Opens the welcome window. Set by the plugin once both windows exist.
    public Action? OpenWelcome { get; set; }
    public Action? OpenChangelog { get; set; }

    /// Before setup, the main window only points to the welcome window, which holds the setup.
    private void DrawSetup()
    {
        Theme.CardBox("intro", () =>
        {
            Theme.Heading(FontAwesomeIcon.Star, "设置你的档案");
            Theme.MutedWrapped("几步就能选好难度、衰减、高潮与兴奋度增长、你的身体构造、怀孕，以及 Corruption 的显示方式。完成前场景无法获得收益。");
            if (Theme.PrimaryButton(FontAwesomeIcon.ArrowRight, "完成设置")) OpenWelcome?.Invoke();
        }, stripe: Theme.Pink);
    }

    /// Minutes from 0 to 100 arousal at Pure with nobody watching.
    private double ClimaxMinutes(double gain) => 100 / (balance.ArousalPerTick * gain) * balance.TickSeconds / 60;
}
