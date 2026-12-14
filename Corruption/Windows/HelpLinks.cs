using Dalamud.Bindings.ImGui;

namespace Corruption.Windows;

/// Plugin help: a popup with the GitHub issue tracker and the developer's Discord handle.
internal static class HelpLinks
{
    private const string PopupId = "corruption_help";
    private const string IssuesUrl = "https://github.com/RaylaPetal/corruption/issues";
    private const string DiscordHandle = "raylapetal";

    /// Title-bar clicks run outside the window's ID stack, so the click only arms this and Draw opens the popup.
    private static bool openRequested;

    public static void RequestOpen() => openRequested = true;

    /// Called inside the window's Draw.
    public static void Draw()
    {
        if (openRequested)
        {
            openRequested = false;
            ImGui.OpenPopup(PopupId);
        }

        if (!ImGui.BeginPopup(PopupId))
            return;

        ImGui.TextUnformatted("需要帮助或想反馈问题？");
        ImGui.Spacing();

        if (ImGui.Button("在 GitHub 上报告问题"))
            Dalamud.Utility.Util.OpenLink(IssuesUrl);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("github.com/RaylaPetal/corruption/issues");

        if (ImGui.Button($"Discord: {DiscordHandle}"))
            ImGui.SetClipboardText(DiscordHandle);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("点击复制用户名，然后在 Discord 上添加好友或发送消息");

        ImGui.EndPopup();
    }
}
