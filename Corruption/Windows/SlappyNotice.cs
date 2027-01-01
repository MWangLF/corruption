using Corruption.Ipc;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;

namespace Corruption.Windows;

/// With Slappy & Grabby as the integration chosen, it shows climaxes and creampies, and Corruption needs it for them.
/// This says so while it isn't there, with how to install it. Nothing with Cummy chosen.
internal static class SlappyNotice
{
    /// Added in /xlsettings > Experimental > Custom Plugin Repositories.
    public const string RepoUrl = "https://raw.githubusercontent.com/CandyAppleUwU/SlappyGrabby/main/repo.json";
    public const string PageUrl = "https://github.com/CandyAppleUwU/SlappyGrabby";

    /// True while Slappy is the integration chosen, has been looked for and isn't usable.
    public static bool Applies(SlappyBridge slappy, Settings settings)
        => settings.ClimaxEffect == Corruption.Core.ClimaxEffect.Slappy && slappy.Checked && !slappy.IsAvailable;

    /// The notice, when it applies. Nothing otherwise.
    public static void Draw(SlappyBridge slappy, Settings settings, string id)
    {
        if (!Applies(slappy, settings)) return;
        ImGui.TextColored(Theme.Warning, $"Corruption 当前联动设为 Slappy & Grabby。{slappy.Status}。");
        Theme.MutedWrapped("它负责展示你的高潮与内射。未连接时场景仍可获得经验，但不会计入内射，也无法受孕。如需安装，请在 /xlsettings → Experimental → Custom Plugin Repositories 中添加其仓库链接、保存，然后从插件安装器安装 Slappy & Grabby；或在「设置 → 联动」中改选 Cummy。");
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Copy, $"复制仓库链接##{id}"))
        {
            ImGui.SetClipboardText(RepoUrl);
            Notifier.Info("已复制 Slappy & Grabby 的仓库链接。");
        }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(RepoUrl);
        ImGui.SameLine();
        if (ImGui.Button($"打开项目页面##{id}")) Dalamud.Utility.Util.OpenLink(PageUrl);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(PageUrl);
    }
}
