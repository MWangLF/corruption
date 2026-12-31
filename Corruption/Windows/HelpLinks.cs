using Dalamud.Bindings.ImGui;

namespace Corruption.Windows;

/// Plugin help: a popup with the tour, the Discord server, the GitHub issue tracker and the developer's Discord handle.
internal static class HelpLinks
{
    private const string PopupId = "corruption_help";
    private const string IssuesUrl = "https://github.com/RaylaPetal/corruption/issues";
    private const string DiscordHandle = "raylapetal";

    /// The title-bar click only arms this, and Draw opens the popup in the same ID stack that then draws it.
    private static bool openRequested;

    public static void RequestOpen() => openRequested = true;

    /// A click the popup didn't get to before the window closed doesn't open it the next time.
    public static void DropRequest() => openRequested = false;

    /// Called inside the window's Draw, or after the window while it's collapsed: a collapsed window skips its Draw but
    /// still has its title-bar buttons.
    public static void Draw()
    {
        if (openRequested)
        {
            openRequested = false;
            ImGui.OpenPopup(PopupId);
        }

        if (!ImGui.BeginPopup(PopupId))
            return;

        if (ImGui.Button("Take the tour"))
        {
            TourService.Current?.Start();
            ImGui.CloseCurrentPopup();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("A walk through the main window, one part at a time. /corr tour starts it too.");
        ImGui.Spacing();

        ImGui.TextUnformatted("Need help or found a bug?");
        ImGui.Spacing();

        if (ImGui.Button("Join the Discord"))
            Dalamud.Utility.Util.OpenLink(SupportLinks.DiscordUrl);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Updates and help\ndiscord.gg/87eMbV4FU9");

        if (ImGui.Button("Report an issue on GitHub"))
            Dalamud.Utility.Util.OpenLink(IssuesUrl);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("github.com/RaylaPetal/corruption/issues");

        if (ImGui.Button($"Discord: {DiscordHandle}"))
            ImGui.SetClipboardText(DiscordHandle);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Click to copy the username, then add or message it on Discord");

        ImGui.EndPopup();
    }
}
