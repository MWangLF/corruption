using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Mods;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;

namespace Corruption.Windows;

/// The Acts page: folders and the mods that count.
public sealed partial class MainWindow
{
    /// Why the bulk buttons wait: the list still shows what the folders held before a change.
    private const string ListReadingHint = "The list is being read again. If it doesn't update, click Refresh.";

    /// Of the listed mods that can count: how many are ticked, and how many aren't. Counted when the list is rebuilt.
    private int rowsPicked;
    private int rowsUnpicked;

    /// What "Yes, untick" takes away: the ticked mods listed when "Untick all" was clicked. Null while nothing asks. Any
    /// change to the list takes the question back, so it can't act on another list than the one it asked about.
    private List<string>? untickTargets;

    private void DrawActs()
    {
        if (!penumbra.IsAvailable)
        {
            ImGui.TextColored(Theme.Warning, "Penumbra is unavailable.");
            return;
        }

        var foldersOpen = ImGui.CollapsingHeader("Step 1: Folders that hold your acts", acts.File.Folders.Count == 0 ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None);
        TourService.Anchor(TourAnchors.ActFolders);
        if (foldersOpen)
        {
            ImGui.BeginChild("##folders", new Vector2(0, 170 * Scale), true);
            foreach (var folder in acts.AllFolders)
            {
                var ticked = acts.File.Folders.Contains(folder, StringComparer.OrdinalIgnoreCase);
                if (ImGui.Checkbox(folder.Length == 0 ? "(mods in no folder)" : folder, ref ticked)) acts.SetFolderTicked(folder, ticked);
            }
            if (acts.AllFolders.Count == 0) Theme.MutedText("No Penumbra folders found.");
            ImGui.EndChild();
        }

        Theme.Heading(FontAwesomeIcon.Fire, "Step 2: Mods that count");
        TourService.Anchor(TourAnchors.ActMods);
        Theme.MutedWrapped("Tick a mod and every animation in it counts, as long as Penumbra is serving it to you.");

        ImGui.SetNextItemWidth(220 * Scale);
        ImGui.InputTextWithHint("##filter", "Filter", ref filter, 64);
        ImGui.SameLine();
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.SyncAlt, "Refresh")) acts.RequestRescan();

        if (rowsVersion != acts.Version || rowsFilter != filter)
        {
            // A question about the old list doesn't hold for the new one: a scan, a filter or any pick can change it.
            untickTargets = null;
            rowsVersion = acts.Version;
            rowsFilter = filter;
            var picked = acts.File.Mods.Select(p => p.ModDirectory).ToHashSet(StringComparer.OrdinalIgnoreCase);
            rows = acts.Mods
                .Where(m => filter.Length == 0 || m.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(m => picked.Contains(m.Directory)).ThenByDescending(acts.IsNew).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            newCount = acts.Mods.Count(acts.IsNew);
            rowsPicked = rows.Count(m => m.Countable > 0 && picked.Contains(m.Directory));
            rowsUnpicked = rows.Count(m => m.Countable > 0) - rowsPicked;
        }

        // Right after a folder change the list still shows the old folders, until their scan is in.
        var listCurrent = acts.IsListCurrent;
        if (!listCurrent) untickTargets = null;
        DrawTickAll(listCurrent);

        if (acts.IsScanning)
        {
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            Theme.MutedWrapped("Reading mods...");
        }
        if (newCount > 0)
        {
            Theme.NextPill($"{newCount} new, not yet picked", Theme.Warning);
            Theme.SameLineOrWrap(ButtonWidth("Mark all seen"));
            if (ImGui.Button("Mark all seen")) acts.MarkAllSeen();
        }
        DrawUntickAllConfirm();

        ImGui.BeginChild("##mods", Vector2.Zero);
        for (var index = 0; index < rows.Count; index++)
        {
            ImGui.PushID(rows[index].Directory);
            DrawMod(rows[index]);
            ImGui.PopID();
        }
        if (rows.Count == 0) Theme.MutedText(acts.File.Folders.Count == 0 ? "Tick a folder above to see its mods." : "No animation mods here.");
        ImGui.EndChild();
    }

    /// Ticks or unticks every mod in the list at once, as the filter and the ticked folders narrow it. A mod that can't
    /// count is left alone, as its greyed-out box is. Ticking needs no confirmation, since unticking takes it back. Both
    /// wait while the list is out of date, so they never reach mods of a folder that was just unticked.
    private void DrawTickAll(bool listCurrent)
    {
        if (rowsPicked + rowsUnpicked == 0) return;

        Theme.SameLineOrWrap(ButtonWidth("Tick all"));
        ImGui.BeginDisabled(!listCurrent || rowsUnpicked == 0);
        if (ImGui.Button("Tick all")) acts.PickAll(rows);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(listCurrent ? "Ticks every mod in the list below that can count." : ListReadingHint);

        Theme.SameLineOrWrap(ButtonWidth("Untick all"));
        ImGui.BeginDisabled(!listCurrent || rowsPicked == 0);
        if (ImGui.Button("Untick all"))
        {
            var picked = acts.File.Mods.Select(p => p.ModDirectory).ToHashSet(StringComparer.OrdinalIgnoreCase);
            untickTargets = rows.Where(m => m.Countable > 0 && picked.Contains(m.Directory)).Select(m => m.Directory).ToList();
        }
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(listCurrent ? "Unticks every mod in the list below that can count." : ListReadingHint);
    }

    /// Unticking asks first: it can take hundreds of picks, and every "Counts alone" on them, at once. It takes exactly
    /// the mods it asked about.
    private void DrawUntickAllConfirm()
    {
        if (untickTargets is not { Count: > 0 } targets)
        {
            untickTargets = null;
            return;
        }
        ImGui.TextColored(Theme.Warning, targets.Count == 1
            ? "Untick 1 mod? Its Counts alone tick goes too."
            : $"Untick {targets.Count} mods? Their Counts alone ticks go too.");
        if (Theme.DangerButton(FontAwesomeIcon.Times, "Yes, untick"))
        {
            acts.UnpickAll(targets);
            untickTargets = null;
        }
        ImGui.SameLine();
        if (ImGui.Button("Cancel##untickAll")) untickTargets = null;
    }

    private static float ButtonWidth(string text) => ImGui.CalcTextSize(text).X + (ImGui.GetStyle().FramePadding.X * 2);

    private static string CountsOf(ModRow mod)
        => mod.Countable == 1 ? "1 animation" : $"{mod.Countable} animations";

    /// The next item on a mod's row, or on the next line lined up under the mod's name when it wouldn't fit.
    private static void WrapAfterName(float width)
        => Theme.SameLineOrWrap(width, ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X);

    private void DrawMod(ModRow mod)
    {
        if (mod.Countable == 0)
        {
            ImGui.BeginDisabled();
            var off = false;
            ImGui.Checkbox($"{mod.Name}##mod", ref off);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("None of this mod's emotes loop, so it can't count.");
            return;
        }

        var pick = acts.File.Find(mod.Directory);
        if (pick is null)
        {
            var picked = false;
            if (ImGui.Checkbox($"{mod.Name}##mod", ref picked)) acts.Pick(mod);
            WrapAfterName(Theme.PillWidth(CountsOf(mod)));
            Theme.Pill(CountsOf(mod), Theme.Violet);
            if (acts.IsNew(mod))
            {
                WrapAfterName(Theme.PillWidth("new"));
                Theme.Pill("new", Theme.Warning);
            }
            return;
        }

        var on = true;
        if (ImGui.Checkbox($"{mod.Name}##mod", ref on)) acts.Unpick(pick);
        WrapAfterName(Theme.PillWidth(CountsOf(mod)));
        Theme.Pill(CountsOf(mod), Theme.Pink);
        if (mod.NotLooping > 0)
        {
            WrapAfterName(Theme.PillWidth($"{mod.NotLooping} can't count"));
            Theme.Pill($"{mod.NotLooping} can't count", Theme.Faint);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("These emotes don't loop, so they can't count as acts.");
        }
        WrapAfterName(Theme.CheckboxWidth("Counts alone"));
        var solo = pick.Solo;
        if (ImGui.Checkbox("Counts alone##solo", ref solo)) acts.SetSolo(mod.Directory, solo);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Its animations also earn with nobody nearby, as a solo scene: half the XP, up to 45 minutes a day. With a partner they count as usual.");
        DrawExclusionToggle(mod);
    }
}
