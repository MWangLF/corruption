using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace Corruption.Windows;

/// One step of the tour: it outlines the control reported under <see cref="Anchor"/>, after bringing its page up. With
/// no anchor it's text alone, in the middle of the main window.
public sealed record TourStep(string Title, string Text, string? Anchor = null, string? Page = null, string? MissingText = null);

/// The keys controls report themselves under. Every card reports as `card:id` and every nav button as `nav:Name`, so
/// most steps need nothing added where the control is drawn.
public static class TourAnchors
{
    public const string Header = "main:header";
    public const string Footer = "main:footer";
    public const string Hud = "hud";
    public const string ActFolders = "acts:folders";
    public const string ActMods = "acts:mods";

    public static string Card(string id) => "card:" + id;
    public static string Nav(string name) => "nav:" + name;
}

/// The guided tour: one control outlined per step, with a bubble beside it saying what it's for. Draw code reports a
/// control with <see cref="Anchor"/> or <see cref="AnchorRect"/> right after drawing it, and <see cref="Draw"/> runs
/// after every window, so the rectangle is from this frame. The tour only opens the main window and turns its pages:
/// it never changes a setting or does anything for the player. The idea and the shape follow Oathbound's tour.
public sealed class TourService : IDisposable
{
    /// Frames to wait for a control to show up before the bubble goes to the middle and says it isn't there.
    private const int MissingAfterFrames = 10;
    private const float BubbleWidth = 340f;
    private const float Gap = 12f;

    public static TourService? Current { get; private set; }

    private readonly Settings settings;
    private readonly MainWindow mainWindow;
    private readonly Func<bool> isSetUp;

    private IReadOnlyList<TourStep>? steps;
    private int stepIndex;
    private int stepStartFrame;
    private bool scrolled;
    private int anchorFrame = -1;
    private Vector2 anchorMin;
    private Vector2 anchorMax;
    private Vector2 lastBubbleSize = new(BubbleWidth, 160f);

    /// <param name="isSetUp">A character is logged in and has finished setup, so the pages the tour shows exist.</param>
    public TourService(Settings settings, MainWindow mainWindow, Func<bool> isSetUp)
    {
        this.settings = settings;
        this.mainWindow = mainWindow;
        this.isSetUp = isSetUp;
        Current = this;
    }

    public bool IsRunning => steps is not null;

    private TourStep? Step => steps is { } s && stepIndex < s.Count ? s[stepIndex] : null;

    /// The control the running tour's step is about, so a page with tabs can bring the right one up. Null for none.
    public static string? Wanted => Current?.Step?.Anchor;

    /// Reports the item just drawn. It's kept only when it's the control the current step is about, and the first
    /// report in a frame wins.
    public static void Anchor(string key)
    {
        if (Current is { Step.Anchor: { } wanted } tour && wanted == key)
            tour.Report(ImGui.GetItemRectMin(), ImGui.GetItemRectMax(), scroll: true);
    }

    /// For an area that isn't one item, like the header. Screen coordinates.
    public static void AnchorRect(string key, Vector2 min, Vector2 max)
    {
        if (Current is { Step.Anchor: { } wanted } tour && wanted == key) tour.Report(min, max, scroll: false);
    }

    private void Report(Vector2 min, Vector2 max, bool scroll)
    {
        var frame = ImGui.GetFrameCount();
        if (anchorFrame == frame) return;
        anchorFrame = frame;
        anchorMin = min;
        anchorMax = max;
        if (scroll && !scrolled)
        {
            scrolled = true;
            ImGuiP.ScrollToItem(ImGuiScrollFlags.KeepVisibleCenterY);
        }
    }

    public void Start()
    {
        if (!isSetUp())
        {
            Notifier.Info("登录角色并完成 Corruption 初始设置后即可开始导览。");
            return;
        }
        steps = TourCatalog.Overview;
        GoTo(0);
    }

    /// Once, after the first setup: finishing, skipping and closing all count as having seen it.
    public void StartIfUnseen()
    {
        if (!settings.HasSeenTour) Start();
    }

    private void GoTo(int index)
    {
        stepIndex = index;
        stepStartFrame = ImGui.GetFrameCount();
        scrolled = false;
        anchorFrame = -1;
        if (Step is not { } step) return;
        mainWindow.IsOpen = true;
        mainWindow.Collapsed = false;
        if (step.Page is { } page) mainWindow.ShowPage(page);
    }

    private void Move(int by)
    {
        if (steps is not { } s) return;
        var next = stepIndex + by;
        if (next < 0) return;
        if (next < s.Count) GoTo(next);
        else End();
    }

    public void End()
    {
        if (steps is null) return;
        steps = null;
        mainWindow.Collapsed = null;
        if (settings.HasSeenTour) return;
        settings.HasSeenTour = true;
        settings.Save();
    }

    /// After every window, each frame.
    public void Draw()
    {
        if (Step is not { } step || steps is not { } all) return;
        // The window is only forced open on the frame a step starts, so the player can still collapse or move it.
        if (mainWindow.Collapsed is not null && ImGui.GetFrameCount() - stepStartFrame > 1) mainWindow.Collapsed = null;
        try
        {
            var frame = ImGui.GetFrameCount();
            var anchored = step.Anchor is not null && anchorFrame == frame;
            if (anchored) DrawOutline();
            var waiting = step.Anchor is not null && !anchored && frame - stepStartFrame < MissingAfterFrames;
            if (!waiting) DrawBubble(all, step, anchored);
        }
        catch (Exception e)
        {
            // A problem in the tour must never take the windows down with it.
            Plugin.Log.Warning(e, "The tour couldn't be drawn, so it ended.");
            steps = null;
        }
    }

    private void DrawOutline()
    {
        var pulse = 0.65f + 0.35f * MathF.Sin((float)ImGui.GetTime() * 5f);
        var pad = new Vector2(4f, 3f) * ImGuiHelpers.GlobalScale;
        ImGui.GetForegroundDrawList().AddRect(anchorMin - pad, anchorMax + pad, ImGui.GetColorU32(Theme.Alpha(Theme.Pink, pulse)),
            6f * ImGuiHelpers.GlobalScale, ImDrawFlags.RoundCornersAll, 3f * ImGuiHelpers.GlobalScale);
    }

    private void DrawBubble(IReadOnlyList<TourStep> all, TourStep step, bool anchored)
    {
        var width = BubbleWidth * ImGuiHelpers.GlobalScale;
        ImGui.SetNextWindowPos(BubblePosition(anchored, width), ImGuiCond.Always);
        ImGui.SetNextWindowSizeConstraints(new Vector2(width, 0), new Vector2(width, float.MaxValue));

        using var colors = ImRaii.PushColor(ImGuiCol.Border, Theme.Pink).Push(ImGuiCol.WindowBg, Theme.Card);
        using var style = ImRaii.PushStyle(ImGuiStyleVar.WindowBorderSize, 2f).Push(ImGuiStyleVar.WindowRounding, 8f * ImGuiHelpers.GlobalScale);
        const ImGuiWindowFlags flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoSavedSettings
            | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoMove;
        if (!ImGui.Begin("##corruptionTour", flags))
        {
            ImGui.End();
            return;
        }
        // Above the other windows, without taking focus from the control being explained.
        ImGuiP.BringWindowToDisplayFront(ImGuiP.GetCurrentWindow());

        ImGui.TextColored(Theme.PinkSoft, step.Title);
        ImGui.SameLine();
        var counter = $"{stepIndex + 1} / {all.Count}";
        ImGui.SetCursorPosX(ImGui.GetWindowContentRegionMax().X - ImGui.CalcTextSize(counter).X);
        ImGui.TextDisabled(counter);
        ImGui.Separator();

        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width - 2 * ImGui.GetStyle().WindowPadding.X);
        ImGui.TextUnformatted(step.Text);
        if (step.Anchor is not null && !anchored)
        {
            ImGui.Spacing();
            ImGui.TextColored(Theme.Warning, step.MissingText ?? "此部分当前未显示在屏幕上，点击「下一步」可继续。");
        }
        ImGui.PopTextWrapPos();

        ImGui.Spacing();
        if (stepIndex > 0)
        {
            if (ImGui.Button("上一步")) Move(-1);
            ImGui.SameLine();
        }
        var last = stepIndex + 1 >= all.Count;
        if (ImGui.Button(last ? "完成" : "下一步")) Move(1);
        if (!last)
        {
            ImGui.SameLine();
            if (ImGui.Button("跳过导览")) End();
        }
        lastBubbleSize = ImGui.GetWindowSize();
        ImGui.End();
    }

    /// Right of the control, else left, else below it, and always on screen. In the middle of the main window when
    /// there's nothing to point at.
    private Vector2 BubblePosition(bool anchored, float width)
    {
        var viewport = ImGui.GetMainViewport();
        var screenMin = viewport.WorkPos;
        var screenMax = viewport.WorkPos + viewport.WorkSize;
        var gap = Gap * ImGuiHelpers.GlobalScale;
        Vector2 pos;
        if (!anchored)
        {
            var center = mainWindow.IsOpen && mainWindow.LastSize.X > 0
                ? mainWindow.LastPosition + mainWindow.LastSize / 2f
                : screenMin + viewport.WorkSize / 2f;
            pos = center - lastBubbleSize / 2f;
        }
        else if (anchorMax.X + gap + width <= screenMax.X) pos = new Vector2(anchorMax.X + gap, anchorMin.Y);
        else if (anchorMin.X - gap - width >= screenMin.X) pos = new Vector2(anchorMin.X - gap - width, anchorMin.Y);
        else pos = new Vector2(anchorMin.X, anchorMax.Y + gap);
        return Vector2.Clamp(pos, screenMin, Vector2.Max(screenMin, screenMax - lastBubbleSize));
    }

    public void Dispose()
    {
        if (Current == this) Current = null;
    }
}

/// What the tour says. Keep it in step with the windows: when a page's cards change, change its steps here.
public static class TourCatalog
{
    private const string Acts = "Acts", Profile = "Profile", Goals = "Goals", Shop = "Shop", Nearby = "Nearby", Nameplate = "Nameplate",
        Settings = "Settings";

    public static readonly IReadOnlyList<TourStep> Overview =
    [
        new("欢迎使用 Corruption",
            "本导览将逐块带你熟悉主窗口。它只会切换页面并高亮说明，不会替你修改任何设置。\n\n点击「下一步」继续，「上一步」返回，随时都可以跳过导览。"),
        new("个人状态一览",
            "这里显示你的堕落层级、等级、升级所需经验以及当前兴奋度。场景会同时增长经验与兴奋度：经验带你晋升堕落层级，兴奋度攒满后触发高潮。选择手动高潮时，保持 90 以上兴奋度会积累边缘蓄力，最高让下次高潮经验翻倍。",
            TourAnchors.Header, Profile),
        new("从这里开始：表演",
            "在任何场景计入收益之前，需要先告诉 Corruption 哪些 Penumbra 动画模组属于成人表演动作。这就是「表演」页，也是唯一必须完成的配置。",
            TourAnchors.Nav(Acts), Acts),
        new("第 1 步：选择文件夹",
            "勾选存放成人动画的 Penumbra 文件夹。下方列表只会显示已勾选文件夹内的模组，即使模组库很庞大也方便管理。",
            TourAnchors.ActFolders, Acts, "Penumbra 当前不可用，因此暂无列表。这里用于勾选存放成人动画的 Penumbra 文件夹。"),
        new("第 2 步：计入的模组",
            "勾选需要计入场景的模组；如果文件夹里全是表演模组，可直接点击「全选」或开启自动计入。已勾选模组中的所有循环动画都会计入。「允许单人」可让模组在单人场景中以较低速率获取收益。",
            TourAnchors.ActMods, Acts, "Penumbra 当前不可用。这里用于勾选计入场景的动画模组。"),
        new("进行场景",
            "当你播放已勾选的动画，且身旁另一位玩家也在播放其选中的动画时，场景便会开始。双方的动画不必相同。此卡片会显示你是否正在场景中，以及还缺少什么条件。按钮是你的安全词，可立即停止一切。",
            TourAnchors.Card("scene"), Profile),
        new("你的档案",
            "这里展示你在初始引导中选定的难度、衰减方式、性格与特质。选定后即锁定，保证同一难度下每个人的等级含金量一致。",
            TourAnchors.Card("profile"), Profile),
        new("目标",
            "每日与每周目标都会提供奖励。下方的成就为一次性解锁，其中部分为隐藏成就，许多成就还会解锁可佩戴的称号。",
            TourAnchors.Card("daily"), Goals),
        new("商店",
            "这里显示你的 Sins 余额以及可购买的道具与称号。已拥有的道具和当前生效中的效果列在页面下方。",
            TourAnchors.Card("wallet"), Shop),
        new("附近",
            "显示周围已与你同步且安装 Corruption 的玩家，以及你与常伴伙伴的羁绊。顶部的「隐藏我」可把你从他人列表中移出；隐藏期间不会获得场景收益。",
            TourAnchors.Card("hide"), Nearby),
        new("名牌",
            "在你的角色名牌下方向其他 Corruption 玩家展示一行文字（例如层级、等级或称号）。可在此自定义内容，并控制是否显示他人的名牌文字。",
            TourAnchors.Nav(Nameplate), Nameplate),
        new("设置：安全词",
            "在此为安全词绑定快捷键。按下后会立即暂停场景经验与兴奋度增长，并告知附近玩家你已暂停。在聊天栏输入 /corr pause 与 /corr resume 效果相同。",
            TourAnchors.Card("safeword"), Settings),
        new("设置：联动插件",
            "Corruption 通过 Slappy & Grabby 或 Cummy（也可两者并用）呈现高潮效果，可在此切换。左侧其他分页包含怀孕、层级外观、Moodles 与玩具设置，均默认关闭。开启怀孕后，「档案」页会显示照料度与照料方式，分娩时也可通过简短产程用力生下宝宝。",
            TourAnchors.Card("climaxEffects"), Settings),
        new("悬浮窗（HUD）",
            "一个小巧的窗口，显示你的等级、兴奋度与场景状态，无需一直打开主窗口。可自由拖动，并在设置中锁定或隐藏，输入 /corr hud 可随时开关。\n\n超过两人？身旁其他正在表演的 Corruption 玩家会自动加入构成多人场景，带来更高收益。若有观众围观，点击「登台表演」也能让他们赚取少量收益。\n\n孕期内的抚摸肚子按钮、以及分娩时的「用力」按钮也会出现在这里。",
            TourAnchors.Hud, null, "悬浮窗当前已隐藏。请在「设置 → 显示」中开启「显示 HUD」，或输入 /corr hud。"),
        new("已连接插件",
            "显示 Corruption 协同工作的各插件状态。Penumbra 与 SimpleHeels 为必需项，悬停可查看用途。右侧按钮可打开 Discord 与支持链接。",
            TourAnchors.Footer, Profile),
        new("导览完成",
            "去「表演」页选好模组，找个伙伴开始吧！标题栏的 ? 按钮可以随时重新开始导览或查看帮助链接，也可以输入 /corr tour 启动。",
            null),
    ];
}
