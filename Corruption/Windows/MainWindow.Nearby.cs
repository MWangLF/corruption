using System;
using System.Collections.Generic;
using System.Linq;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;

namespace Corruption.Windows;

/// The Nearby page: hiding, the bond, who's around and integrations.
public sealed partial class MainWindow
{
    private void DrawNearby()
    {
        if (scene.Engine is not { } engine) return;
        Theme.CardBox("hide", () =>
        {
            var hidden = engine.Save.Hidden;
            if (ImGui.Checkbox("隐藏我", ref hidden)) scene.SetHidden(hidden);
            Theme.MutedWrapped(engine.Save.Hidden
                ? "其他玩家看不到你装了 Corruption，也看不到你的等级和兴奋度。关闭此项前场景无法获得收益。"
                : "与你同步、且装了 Corruption 的玩家能看到你的等级、兴奋度，以及你是否在表演中。");
        }, stripe: engine.Save.Hidden ? Theme.Warning : null);

        DrawBondCard(engine);

        if (!heels.IsAvailable)
            ImGui.TextColored(Theme.Warning, "SimpleHeels 不可用，而找到其他玩家需要它。");

        var current = engine.Status.Partner;
        Theme.Heading(FontAwesomeIcon.UserFriends, "附近有 Corruption");
        if (scene.Nearby.Count == 0)
        {
            Theme.MutedWrapped("还没有。只有当对方装了 Corruption 和 SimpleHeels、并且你通过 Lightless 或类似服务与其同步时，才会在这里看到他。");
        }
        foreach (var nearby in scene.Nearby.OrderBy(n => n.Distance))
        {
            var isCurrent = current is not null && current.Matches(nearby.Player.Name, nearby.Player.World);
            Theme.CardBox(nearby.Player.Key, () =>
            {
                var tag = nearby.Tag;
                var tier = Progression.TierOf(tag.Level);
                Theme.Icon(FontAwesomeIcon.Heart, isCurrent ? Theme.Pink : Theme.Faint);
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(nearby.Player.Name);
                ImGui.SameLine();
                Theme.MutedWrapped($"@{nearby.Player.World}");
                Theme.NextPill($"{Progression.TierName(tier)} ♥ {tag.Level} 级", Theme.TierColor(tier));
                if (engine.StarsOf(nearby.Player) is > 0 and var stars)
                {
                    Theme.NextPill(PrestigeRules.Label(stars, balance.StarsWithBonus), Theme.Warning);
                }
                if (TitleCatalog.Find(engine.TitleOf(nearby.Player)) is { } title)
                {
                    Theme.NextPill(title.Name, new System.Numerics.Vector4(PlateComposer.TitleColor(title), 1f));
                }
                Theme.NextPill($"{tag.Arousal}%", Theme.Pink);
                Theme.NextPill(tag.Paused ? "已暂停" : tag.Pose is not null ? "表演中" : "空闲", tag.Paused ? Theme.Danger : tag.Pose is not null ? Theme.Good : Theme.Muted);
                var distance = $"{nearby.Distance:0.#} 米";
                Theme.AlignRight(ImGui.CalcTextSize(distance).X);
                ImGui.AlignTextToFramePadding();
                Theme.MutedText(distance);
                DrawNearbyPersona(engine, nearby.Player);
                if (PartnerBook.Of(engine.Save, nearby.Player.Key) is { Scenes: > 0 } history)
                    Theme.MutedText(History(history));
                DrawLickClean(engine, nearby.Player);
                DrawBondRow(engine, nearby);
            }, stripe: isCurrent ? Theme.Pink : null);
        }

        DrawPastPartners(engine);
    }

    /// Their personality and traits, with what each does on hover, and a mark when your personalities suit each other.
    private static void DrawNearbyPersona(SceneEngine engine, PeerRecord player)
    {
        if (engine.PersonaOf(player) is not { } persona) return;
        var drew = false;
        void Next()
        {
            if (drew) ImGui.SameLine();
            drew = true;
        }
        if (persona.KnownPersonality is { Id: not PersonaIds.Easygoing } personality)
        {
            Next();
            Theme.Pill(personality.Name, Theme.Violet);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"{personality.Upside}。{personality.Downside}。");
        }
        foreach (var trait in persona.KnownTraits)
        {
            Next();
            Theme.Pill(trait.Name, Theme.PinkSoft);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"{trait.Upside}。{trait.Downside}。");
        }
        if (engine.HasChemistryWith(player))
        {
            Next();
            Theme.Icon(FontAwesomeIcon.HeartCircleBolt, Theme.Pink);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Pink, "契合度");
            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"你们的性格很契合：一起场景经验 ×{PersonaCatalog.ChemistryXp:0.##}。");
        }
    }

    /// Everyone this character has had a scene with, most recent first.
    private static void DrawPastPartners(SceneEngine engine)
    {
        var partners = engine.Save.Partners.Where(p => p.Value.Scenes > 0)
            .OrderByDescending(p => p.Value.LastUtc ?? DateTime.MinValue).ToList();
        if (partners.Count == 0) return;
        ImGuiHelpers.ScaledDummy(2f);
        if (!ImGui.TreeNode($"过去的伙伴 ({partners.Count})###pastPartners")) return;
        foreach (var (key, record) in partners)
        {
            var at = key.IndexOf('@');
            ImGui.TextUnformatted(at > 0 ? key[..at] : key);
            if (at > 0)
            {
                ImGui.SameLine();
                Theme.MutedWrapped(key[at..]);
            }
            ImGui.SameLine();
            Theme.MutedWrapped(History(record));
        }
        ImGui.TreePop();
    }

    /// Like "5 scenes · 2h 10m together · last 3d ago".
    private static string History(PartnerRecord record)
    {
        var scenes = $"{record.Scenes} 场场景";
        var parts = new List<string> { scenes };
        if (record.Seconds >= 60) parts.Add($"{Together(record.Seconds)} 一起");
        parts.Add(record.LastUtc is { } last ? $"上次 {Ago(DateTime.UtcNow - last)}" : "上次场景未知");
        return string.Join(" · ", parts);
    }

    private static string Together(double seconds)
    {
        var span = TimeSpan.FromSeconds(seconds);
        return span.TotalHours >= 1 ? $"{(int)span.TotalHours} 小时 {span.Minutes} 分" : $"{span.Minutes} 分钟";
    }
}
