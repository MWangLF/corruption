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
            storyOpen = ImGui.CollapsingHeader("Your story");
            if (!storyOpen) return;

            var current = engine.Status.SceneStartedUtc is { } started ? (now - started).TotalSeconds : 0;
            Section(FontAwesomeIcon.Fire, "Scenes", Theme.Pink,
                (Duration(Stat(GoalKind.SceneSeconds)), "in scenes"),
                (Duration(Math.Max(save.LongestSceneSeconds, current)), "longest scene"),
                (Stat(GoalKind.ActiveDays).ToString(), "days with a scene"),
                (save.SeenPartners.Count.ToString(), "partners met"),
                (save.SeenActs.Count.ToString(), "animations tried"));

            Section(FontAwesomeIcon.Heart, "Climaxes", Theme.PinkSoft,
                (Stat(GoalKind.Climaxes).ToString(), "climaxes"),
                (Stat(GoalKind.PartnerClimaxes).ToString(), "partners' climaxes"),
                (Stat(GoalKind.ClimaxesTogether).ToString(), "together"),
                (Duration(Stat(GoalKind.EdgedSeconds)), "edged at 100"),
                (save.ChargedClimaxes.ToString(), "edged climaxes"),
                (save.FullChargeClimaxes.ToString(), "at full charge"),
                ($"{save.BestCharge * 100:0}%", "best edge"));

            Section(FontAwesomeIcon.Tint, "Loads", Theme.VioletSoft,
                (Stat(GoalKind.LayersReceived).ToString(), "loads taken"),
                (Stat(GoalKind.Climaxes).ToString(), "loads given"),
                (engine.LayersWorn.ToString(), "layers worn now"));
            DrawLayeredNow();

            Section(FontAwesomeIcon.Eye, "Watched", Theme.Violet,
                (Duration(Stat(GoalKind.WatchedSeconds)), "watched"),
                (Duration(Stat(GoalKind.CrowdSeconds)), "by a crowd of 3+"));

            if (save.PeakGroup > 0 || save.SharedMoments > 0 || save.AudienceSeconds > 0)
                Section(FontAwesomeIcon.Users, "Company", Theme.PinkSoft,
                    (Duration(Stat(GoalKind.GroupSeconds)), "in group scenes"),
                    (save.PeakGroup == 0 ? "-" : save.PeakGroup.ToString(), "largest group"),
                    (save.GroupClimaxes.ToString(), "climaxes beside you"),
                    (save.SharedMoments.ToString(), "shared moments"),
                    (save.PeakShared == 0 ? "-" : $"{save.PeakShared} others", "largest moment"),
                    (Duration(save.AudienceSeconds), "in the audience"),
                    (save.Performers.Count.ToString(), "performers watched"));

            var p = save.Pregnancy;
            if (p.Enabled || p.Births > 0 || p.Fathered > 0)
            {
                Section(FontAwesomeIcon.Baby, "Family", Theme.Pink,
                    (p.Conceptions.ToString(), "conceptions"),
                    (p.Births.ToString(), p.Births == 1 ? "birth" : "births"),
                    (p.ChildrenBorn.ToString(), p.ChildrenBorn == 1 ? "child born" : "children born"),
                    (p.Fathered.ToString(), "children fathered"),
                    (p.Milkings.ToString(), "times milked"),
                    (p.MilkingsGiven.ToString(), "milkings given"),
                    (p.KicksTotal.ToString(), "kicks"),
                    (p.KicksFelt.ToString(), "kicks felt"),
                    (p.RubsGiven.ToString(), "belly rubs given"),
                    (Stat(GoalKind.CravingsSatisfied).ToString(), "cravings met"));
                DrawBirthLog(engine, p);
            }

            Section(FontAwesomeIcon.Gem, "Sins", Theme.PinkSoft,
                (save.Wallet.Sins.ToString(), "now"),
                (save.Wallet.EarnedTotal.ToString(), "earned"),
                (save.Wallet.SpentTotal.ToString(), "spent"),
                (Stat(GoalKind.ItemsUsed).ToString(), "items used"),
                (save.Wallet.CheckInStreak.ToString(), "check-in streak"));

            var earned = GoalCatalog.Achievements.Count(a => save.Goals.Achievements.Contains(a.Id));
            Section(FontAwesomeIcon.Trophy, "Progress", Theme.Warning,
                (save.Level.ToString(), Progression.TierOf(save.Level).ToString()),
                (save.Prestige == 0 ? "0" : PrestigeRules.Label(save.Prestige, balance.StarsWithBonus), "stars"),
                ($"{earned}/{GoalCatalog.Achievements.Count}", "achievements"),
                (save.StreakDays.ToString(), "day streak"),
                (engine.Bonds.Level == 0 ? "-" : engine.Bonds.Level.ToString(), "bond level"));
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
            var father = birth.FatherKey.Length > 0 ? birth.FatherKey.Split('@')[0] : "unknown";
            ImGui.TextUnformatted($"{birth.BornUtc.ToLocalTime():d MMM yyyy}");
            ImGui.SameLine();
            Theme.MutedWrapped($"{(birth.ChildCount >= ChildTraits.TwinCount ? "twins, " : "")}father {father}, after {(birth.BornUtc - birth.ConceivedUtc).TotalDays:0} days{(birth.Outcome == BirthOutcome.None ? "" : $", {Nurture.Name(birth.Outcome).ToLowerInvariant()}")}");
            // A birth from before children were kept has none to name.
            for (var child = 0; child < birth.Children.Count; child++)
            {
                var record = birth.Children[child];
                ImGui.Indent(22f * Scale);
                var name = record.Name;
                ImGui.SetNextItemWidth(170f * Scale);
                if (ImGui.InputTextWithHint($"##child{index}_{child}", "Name them", ref name, ChildRecord.MaxNameLength)) record.Name = name;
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
        ImGui.SetWindowFontScale(1.25f);
        var valueWidth = ImGui.CalcTextSize(value).X;
        ImGui.SetWindowFontScale(1f);
        return MathF.Max(valueWidth, ImGui.CalcTextSize(label).X);
    }

    private static void Tile(string value, string label, Vector4 color, Vector2 size)
    {
        var dl = ImGui.GetWindowDrawList();
        var at = ImGui.GetCursorScreenPos();
        dl.AddRectFilled(at, at + size, ImGui.GetColorU32(Theme.Alpha(color, 0.12f)), 8f * Scale);
        dl.AddRect(at, at + size, ImGui.GetColorU32(Theme.Alpha(color, 0.35f)), 8f * Scale);

        ImGui.SetWindowFontScale(1.25f);
        var valueSize = ImGui.CalcTextSize(value);
        dl.AddText(ImGui.GetFont(), ImGui.GetFontSize(), at + new Vector2((size.X - valueSize.X) / 2f, 5f * Scale), ImGui.GetColorU32(Theme.Text), value);
        ImGui.SetWindowFontScale(1f);
        var labelSize = ImGui.CalcTextSize(label);
        dl.AddText(at + new Vector2((size.X - labelSize.X) / 2f, size.Y - labelSize.Y - 5f * Scale), ImGui.GetColorU32(Theme.Muted), label);
        ImGui.Dummy(size);
    }

    /// Like 3h 12m, or 0m.
    private static string Duration(double seconds)
    {
        var span = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return span.TotalHours >= 1 ? $"{(int)span.TotalHours}h {span.Minutes}m" : $"{span.Minutes}m";
    }
}
