using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;

namespace Corruption.Windows;

/// Everything this character has done, as tiles on the Profile page.
public sealed partial class MainWindow
{
    private bool storyOpen = true;

    private void DrawStory(SceneEngine engine)
    {
        var save = engine.Save;
        var now = DateTime.UtcNow;
        long Stat(GoalKind kind) => save.Goals.Stats.GetValueOrDefault(kind.ToString());

        Theme.CardBox("story", () =>
        {
            ImGui.SetNextItemOpen(storyOpen, ImGuiCond.Once);
            storyOpen = ImGui.CollapsingHeader("你的故事");
            if (!storyOpen) return;

            var current = engine.Status.SceneStartedUtc is { } started ? (now - started).TotalSeconds : 0;
            Section(FontAwesomeIcon.Fire, "场景", Theme.Pink,
                (Duration(Stat(GoalKind.SceneSeconds)), "场景内"),
                (Duration(Math.Max(save.LongestSceneSeconds, current)), "最长场景"),
                (Stat(GoalKind.ActiveDays).ToString(), "有场景的天数"),
                (save.SeenPartners.Count.ToString(), "伙伴相遇"),
                (save.SeenActs.Count.ToString(), "已尝试动画数"));

            Section(FontAwesomeIcon.Heart, "高潮数", Theme.PinkSoft,
                (Stat(GoalKind.Climaxes).ToString(), "高潮次数"),
                (Stat(GoalKind.PartnerClimaxes).ToString(), "伙伴的高潮"),
                (Stat(GoalKind.ClimaxesTogether).ToString(), "一起高潮"),
                (Duration(Stat(GoalKind.EdgedSeconds)), "100 兴奋度持续"),
                (save.ChargedClimaxes.ToString(), "边缘蓄力高潮"),
                (save.FullChargeClimaxes.ToString(), "满层蓄力高潮"),
                ($"{save.BestCharge * 100:0}%", "最高边缘蓄力"));

            Section(FontAwesomeIcon.Tint, "精液", Theme.VioletSoft,
                (Stat(GoalKind.LayersReceived).ToString(), "承受次数"),
                (Stat(GoalKind.Climaxes).ToString(), "射出次数"),
                (engine.LayersWorn.ToString(), "当前穿着层数"));
            DrawLayeredNow();

            Section(FontAwesomeIcon.Eye, "被观看", Theme.Violet,
                (Duration(Stat(GoalKind.WatchedSeconds)), "被观看时长"),
                (Duration(Stat(GoalKind.CrowdSeconds)), "被 3+ 人围观"));

            if (save.PeakGroup > 0 || save.SharedMoments > 0 || save.AudienceSeconds > 0)
                Section(FontAwesomeIcon.Users, "同伴", Theme.PinkSoft,
                    (Duration(Stat(GoalKind.GroupSeconds)), "多人场景时长"),
                    (save.PeakGroup == 0 ? "-" : save.PeakGroup.ToString(), "最多参与人数"),
                    (save.GroupClimaxes.ToString(), "身旁高潮次数"),
                    (save.SharedMoments.ToString(), "共享时刻"),
                    (save.PeakShared == 0 ? "-" : $"{save.PeakShared} 位伙伴", "最大共享时刻"),
                    (Duration(save.AudienceSeconds), "观众席时长"),
                    (save.Performers.Count.ToString(), "观看表演者数"));

            var p = save.Pregnancy;
            if (p.Enabled || p.Births > 0 || p.Fathered > 0)
            {
                Section(FontAwesomeIcon.Baby, "家庭", Theme.Pink,
                    (p.Conceptions.ToString(), "受孕次数"),
                    (p.Births.ToString(), "分娩次数"),
                    (p.ChildrenBorn.ToString(), "所生孩子数"),
                    (p.Fathered.ToString(), "播种孩子数"),
                    (p.Milkings.ToString(), "被挤奶次数"),
                    (p.MilkingsGiven.ToString(), "帮挤奶次数"),
                    (p.KicksTotal.ToString(), "胎动次数"),
                    (p.KicksFelt.ToString(), "感受他人胎动"),
                    (p.RubsGiven.ToString(), "抚摸他人孕肚"),
                    (Stat(GoalKind.CravingsSatisfied).ToString(), "满足嘴馋"));
                DrawBirthLog(engine, p);
            }

            Section(FontAwesomeIcon.Gem, "Sins", Theme.PinkSoft,
                (save.Wallet.Sins.ToString(), "当前"),
                (save.Wallet.EarnedTotal.ToString(), "累计获得"),
                (save.Wallet.SpentTotal.ToString(), "累计花费"),
                (Stat(GoalKind.ItemsUsed).ToString(), "已用物品"),
                (save.Wallet.CheckInStreak.ToString(), "签到连续天数"));

            var earned = GoalCatalog.Achievements.Count(a => save.Goals.Achievements.Contains(a.Id));
            Section(FontAwesomeIcon.Trophy, "进度", Theme.Warning,
                (save.Level.ToString(), Progression.TierName(Progression.TierOf(save.Level))),
                (save.Prestige == 0 ? "0" : PrestigeRules.Label(save.Prestige, balance.StarsWithBonus), "星星"),
                ($"{earned}/{GoalCatalog.Achievements.Count}", "成就"),
                (save.StreakDays.ToString(), "连续天数"),
                (engine.Bonds.Level == 0 ? "-" : engine.Bonds.Level.ToString(), "羁绊等级"));
        });
    }

    /// Every birth, newest first, with the father, how long it took, and each child with a name to give and what
    /// they take after.
    private static void DrawBirthLog(SceneEngine engine, PregnancyState p)
    {
        if (p.BirthLog.Count == 0) return;
        for (var index = p.BirthLog.Count - 1; index >= 0; index--)
        {
            var birth = p.BirthLog[index];
            Theme.Icon(FontAwesomeIcon.Baby, Theme.Pink);
            ImGui.SameLine();
            var father = birth.FatherKey.Length > 0 ? birth.FatherKey.Split('@')[0] : "未知";
            ImGui.TextUnformatted($"{birth.BornUtc.ToLocalTime():yyyy-MM-dd}");
            ImGui.SameLine();
            Theme.MutedWrapped($"{(birth.ChildCount >= ChildTraits.TwinCount ? "双胞胎，" : "")}父亲：{father}，历时 {(birth.BornUtc - birth.ConceivedUtc).TotalDays:0} 天{(birth.Outcome == BirthOutcome.None ? "" : $"，{Nurture.Name(birth.Outcome)}")}");
            // A birth from before children were kept has none to name.
            for (var child = 0; child < birth.Children.Count; child++)
            {
                var record = birth.Children[child];
                ImGui.Indent(22f * Scale);
                var name = record.Name;
                ImGui.SetNextItemWidth(170f * Scale);
                if (ImGui.InputTextWithHint($"##child{index}_{child}", "给孩子起名", ref name, ChildRecord.MaxNameLength)) record.Name = name;
                if (ImGui.IsItemDeactivatedAfterEdit()) engine.NameChild(record, record.Name);
                if (record.Traits.Count > 0)
                {
                    ImGui.SameLine();
                    Theme.MutedWrapped(string.Join(" · ", record.Traits));
                }
                ImGui.Unindent(22f * Scale);
            }
        }
        ImGuiHelpers.ScaledDummy(4f);
    }

    /// A heading and a row of tiles that wraps to the window.
    private static void Section(FontAwesomeIcon icon, string title, Vector4 color, params (string Value, string Label)[] tiles)
    {
        ImGuiHelpers.ScaledDummy(2f);
        Theme.Icon(icon, color);
        ImGui.SameLine();
        ImGui.TextColored(color, title);

        // Every tile in a section is as wide as its widest label or value needs, so a long label like "partners'
        // climaxes" fits and the row still lines up. Never wider than the window.
        var available = ImGui.GetContentRegionAvail().X;
        var width = MathF.Min(available, MathF.Max(104f * Scale, tiles.Max(t => TileContentWidth(t.Value, t.Label)) + 16f * Scale));
        var height = 46f * Scale;
        var gap = 6f * Scale;
        var startX = ImGui.GetCursorPosX();
        for (var i = 0; i < tiles.Length; i++)
        {
            if (i > 0)
            {
                var nextX = ImGui.GetItemRectMax().X - ImGui.GetWindowPos().X + gap;
                if (nextX + width <= startX + available) ImGui.SameLine(nextX);
            }
            Tile(tiles[i].Value, tiles[i].Label, color, new Vector2(width, height));
        }
    }

    /// The width a tile's text needs: its label, or its value at the value's larger size.
    private static float TileContentWidth(string value, string label)
    {
        float valueWidth;
        using (Theme.Emphasis.Push())
            valueWidth = ImGui.CalcTextSize(value).X;
        return MathF.Max(valueWidth, ImGui.CalcTextSize(label).X);
    }

    private static void Tile(string value, string label, Vector4 color, Vector2 size)
    {
        var dl = ImGui.GetWindowDrawList();
        var at = ImGui.GetCursorScreenPos();
        dl.AddRectFilled(at, at + size, ImGui.GetColorU32(Theme.Alpha(color, 0.12f)), 8f * Scale);
        dl.AddRect(at, at + size, ImGui.GetColorU32(Theme.Alpha(color, 0.35f)), 8f * Scale);

        using (Theme.Emphasis.Push())
        {
            var valueSize = ImGui.CalcTextSize(value);
            dl.AddText(ImGui.GetFont(), ImGui.GetFontSize(), at + new Vector2((size.X - valueSize.X) / 2f, 5f * Scale), ImGui.GetColorU32(Theme.Text), value);
        }
        var labelSize = ImGui.CalcTextSize(label);
        dl.AddText(at + new Vector2((size.X - labelSize.X) / 2f, size.Y - labelSize.Y - 5f * Scale), ImGui.GetColorU32(Theme.Muted), label);
        ImGui.Dummy(size);
    }

    /// Like 3h 12m, or 0m.
    private static string Duration(double seconds)
    {
        var span = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return span.TotalHours >= 1 ? $"{(int)span.TotalHours} 小时 {span.Minutes} 分" : $"{span.Minutes} 分钟";
    }
}
