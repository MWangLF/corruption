using System;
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
    private void DrawActs()
    {
        if (!penumbra.IsAvailable)
        {
            ImGui.TextColored(Theme.Warning, "Penumbra 不可用。");
            return;
        }

        if (ImGui.CollapsingHeader("第 1 步：存放表演的文件夹", acts.File.Folders.Count == 0 ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None))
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
        Theme.MutedWrapped("勾选一个 mod，其中所有动画都会计入，只要 Penumbra 正在向你提供它。");

        ImGui.SetNextItemWidth(220 * Scale);
        ImGui.InputTextWithHint("##filter", "筛选", ref filter, 64);
        ImGui.SameLine();
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.SyncAlt, "刷新")) acts.RequestRescan();

        if (rowsVersion != acts.Version || rowsFilter != filter)
        {
            rowsVersion = acts.Version;
            rowsFilter = filter;
            rows = acts.Mods
                .Where(m => filter.Length == 0 || m.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(m => acts.File.Find(m.Directory) is not null).ThenByDescending(acts.IsNew).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            newCount = acts.Mods.Count(acts.IsNew);
        }

        if (acts.IsScanning)
        {
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            Theme.MutedWrapped("读取模组...");
        }
        if (newCount > 0)
        {
            ImGui.SameLine();
            Theme.Pill($"{newCount} 个新模组，尚未选择", Theme.Warning);
            ImGui.SameLine();
            if (ImGui.Button("全部标为已见")) acts.MarkAllSeen();
        }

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

        var pick = acts.File.Find(mod.Directory);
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
