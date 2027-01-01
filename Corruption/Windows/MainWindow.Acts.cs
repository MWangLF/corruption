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
    private const string ListReadingHint = "列表正在重新读取中。如果没有更新，请点击「刷新」。";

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
            ImGui.TextColored(Theme.Warning, "Penumbra 不可用。");
            return;
        }

        var foldersOpen = ImGui.CollapsingHeader("第 1 步：存放表演的文件夹", acts.File.Folders.Count == 0 ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None);
        TourService.Anchor(TourAnchors.ActFolders);
        if (foldersOpen)
        {
            ImGui.BeginChild("##folders", new Vector2(0, 170 * Scale), true);
            foreach (var folder in acts.AllFolders)
            {
                var ticked = acts.File.Folders.Contains(folder, StringComparer.OrdinalIgnoreCase);
                if (ImGui.Checkbox(folder.Length == 0 ? "（不在任何文件夹）" : folder, ref ticked)) acts.SetFolderTicked(folder, ticked);
            }
            if (acts.AllFolders.Count == 0) Theme.MutedText("没找到 Penumbra 文件夹。");
            ImGui.EndChild();
        }

        Theme.Heading(FontAwesomeIcon.Fire, "第 2 步：计入的模组");
        TourService.Anchor(TourAnchors.ActMods);
        Theme.MutedWrapped("勾选一个 mod，其中所有动画都会计入，只要 Penumbra 正在向你提供它。");

        DrawAutoFolder();

        ImGui.SetNextItemWidth(220 * Scale);
        ImGui.InputTextWithHint("##filter", "筛选", ref filter, 64);
        ImGui.SameLine();
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.SyncAlt, "刷新")) acts.RequestRescan();

        if (rowsVersion != acts.Version || rowsFilter != filter)
        {
            // A question about the old list doesn't hold for the new one: a scan, a filter or any pick can change it.
            untickTargets = null;
            rowsVersion = acts.Version;
            rowsFilter = filter;
            var picked = acts.File.Mods.Select(p => p.ModDirectory).Concat(acts.Mods.Where(m => acts.File.IsAuto(m.Directory)).Select(m => m.Directory))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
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
            Theme.MutedWrapped("读取模组...");
        }
        if (newCount > 0)
        {
            Theme.NextPill($"{newCount} 个新模组，尚未选择", Theme.Warning);
            Theme.SameLineOrWrap(ButtonWidth("全部标为已见"));
            if (ImGui.Button("全部标为已见")) acts.MarkAllSeen();
        }
        DrawUntickAllConfirm();

        ImGui.BeginChild("##mods", Vector2.Zero);
        for (var index = 0; index < rows.Count; index++)
        {
            ImGui.PushID(rows[index].Directory);
            DrawMod(rows[index]);
            ImGui.PopID();
        }
        if (rows.Count == 0) Theme.MutedText(acts.File.Folders.Count == 0 ? "勾选上方文件夹以查看其中的 mod。" : "这里没有动画模组。");
        ImGui.EndChild();
    }

    /// Ticks or unticks every mod in the list at once, as the filter and the ticked folders narrow it. A mod that can't
    /// count is left alone, as its greyed-out box is. Ticking needs no confirmation, since unticking takes it back. Both
    /// wait while the list is out of date, so they never reach mods of a folder that was just unticked.
    private void DrawTickAll(bool listCurrent)
    {
        if (rowsPicked + rowsUnpicked == 0) return;

        Theme.SameLineOrWrap(ButtonWidth("全选"));
        ImGui.BeginDisabled(!listCurrent || rowsUnpicked == 0);
        if (ImGui.Button("全选")) acts.PickAll(rows);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(listCurrent ? "勾选下方列表中所有可计入的模组。" : ListReadingHint);

        Theme.SameLineOrWrap(ButtonWidth("取消全选"));
        ImGui.BeginDisabled(!listCurrent || rowsPicked == 0);
        if (ImGui.Button("取消全选"))
        {
            var picked = acts.File.Mods.Select(p => p.ModDirectory).ToHashSet(StringComparer.OrdinalIgnoreCase);
            untickTargets = rows.Where(m => m.Countable > 0 && picked.Contains(m.Directory)).Select(m => m.Directory).ToList();
        }
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(listCurrent ? "取消勾选下方列表中所有可计入的模组。" : ListReadingHint);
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
            ? "确定取消勾选 1 个模组？其「只计单人」选项也会一并取消。"
            : $"确定取消勾选 {targets.Count} 个模组？它们的「只计单人」选项也会一并取消。");
        if (Theme.DangerButton(FontAwesomeIcon.Times, "确认取消勾选"))
        {
            acts.UnpickAll(targets);
            untickTargets = null;
        }
        ImGui.SameLine();
        if (ImGui.Button("取消##untickAll")) untickTargets = null;
    }

    private static string FolderLabel(string? folder) => folder is null ? "选择一个文件夹" : folder.Length == 0 ? "（不在任何文件夹）" : folder;

    /// The opt-in automatic folder: everything in it counts, ticked or not, including mods added later.
    private void DrawAutoFolder()
    {
        var file = acts.File;
        var on = file.AutoOn;
        if (ImGui.Checkbox("自动计入此文件夹下的所有模组", ref on)) acts.SetAuto(on, file.AutoFolder);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("此文件夹及其子文件夹中的所有模组都会自动计入，无论是否手动勾选，\n包括之后新添加的模组。已手动排除的动作仍会保持排除。\n在 Penumbra 中移入新模组后，请点击「刷新」。");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(260 * Scale);
        if (ImGui.BeginCombo("##autoFolder", FolderLabel(file.AutoFolder)))
        {
            foreach (var folder in acts.AllFolders)
                if (ImGui.Selectable(FolderLabel(folder), string.Equals(folder, file.AutoFolder, StringComparison.OrdinalIgnoreCase)))
                    acts.SetAuto(file.AutoOn, folder);
            if (acts.AllFolders.Count == 0) Theme.MutedText("没找到 Penumbra 文件夹。");
            ImGui.EndCombo();
        }
        if (file.AutoOn && file.AutoFolder is null) Theme.MutedWrapped("请先选择一个文件夹以启用此功能。");
    }

    private static float ButtonWidth(string text) => ImGui.CalcTextSize(text).X + (ImGui.GetStyle().FramePadding.X * 2);

    private static string CountsOf(ModRow mod)
        => mod.Countable == 1 ? "1 个动画" : $"{mod.Countable} 个动画";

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
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("此 mod 的表情动作都不循环，所以无法计入。");
            return;
        }

        var auto = acts.File.IsAuto(mod.Directory);
        var pick = acts.File.FindTicked(mod.Directory);
        if (pick is null && auto)
        {
            // Counting by its folder: there's no tick of its own to take away.
            ImGui.BeginDisabled();
            var byFolder = true;
            ImGui.Checkbox($"{mod.Name}##mod", ref byFolder);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip("因所属文件夹已开启自动计入而生效。关闭上方自动计入后可单独选择模组。");
            WrapAfterName(Theme.PillWidth(CountsOf(mod)));
            Theme.Pill(CountsOf(mod), Theme.Pink);
            WrapAfterName(Theme.PillWidth("随文件夹"));
            Theme.Pill("随文件夹", Theme.Violet);
            WrapAfterName(Theme.CheckboxWidth("只计单人"));
            var alone = false;
            if (ImGui.Checkbox("只计单人##solo", ref alone)) acts.SetSolo(mod.Directory, alone);
            DrawExclusionToggle(mod);
            return;
        }
        if (pick is null)
        {
            var picked = false;
            if (ImGui.Checkbox($"{mod.Name}##mod", ref picked)) acts.Pick(mod);
            WrapAfterName(Theme.PillWidth(CountsOf(mod)));
            Theme.Pill(CountsOf(mod), Theme.Violet);
            if (acts.IsNew(mod))
            {
                WrapAfterName(Theme.PillWidth("新"));
                Theme.Pill("新", Theme.Warning);
            }
            return;
        }

        var on = true;
        if (ImGui.Checkbox($"{mod.Name}##mod", ref on)) acts.Unpick(pick);
        WrapAfterName(Theme.PillWidth(CountsOf(mod)));
        Theme.Pill(CountsOf(mod), Theme.Pink);
        if (mod.NotLooping > 0)
        {
            WrapAfterName(Theme.PillWidth($"{mod.NotLooping} 不计入"));
            Theme.Pill($"{mod.NotLooping} 不计入", Theme.Faint);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("这些表情动作不循环，所以无法算作表演。");
        }
        WrapAfterName(Theme.CheckboxWidth("只计单人"));
        var solo = pick.Solo;
        if (ImGui.Checkbox("只计单人##solo", ref solo)) acts.SetSolo(mod.Directory, solo);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("附近没人时，它的动画也能以单人场景获得收益：经验值减半，每天最多 45 分钟。有伙伴时按常规计入。");
        DrawExclusionToggle(mod);
    }
}
