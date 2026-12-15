using System;
using System.Collections.Generic;
using System.Linq;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace Corruption.Windows;

/// Lick clean after a climax, and what Cummy says is layered now.
public sealed partial class MainWindow
{
    /// How long the last lick's answer stays on screen after the offer closes.
    private static readonly TimeSpan LickMessageFor = TimeSpan.FromSeconds(20);

    /// The Lick clean button and its state. With <paramref name="onlyFor"/>, only when the offer is for that player,
    /// such as on their Nearby card.
    private void DrawLickClean(SceneEngine engine, PeerRecord? onlyFor)
    {
        var now = DateTime.UtcNow;
        var open = engine.LickOfferAt(now);
        var last = engine.LastLick;
        var shown = open ?? (last is { Message: not null } && now - (last.Until - AftercareRules.OfferFor) < AftercareRules.OfferFor + LickMessageFor ? last : null);
        if (shown is null) return;
        if (onlyFor is not null && !shown.Partner.Matches(onlyFor.Name, onlyFor.World)) return;

        if (open is { State: LickState.Offered })
        {
            if (ImGui.Button($"把 {open.Partner.Name} 舔干净##lick{onlyFor?.Key}"))
                engine.TryLickClean(now);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(open.Hole is { } hole
                    ? $"你射进了对方的{hole}：把它舔出来。是否生效由 Cummy 自己的规则决定。"
                    : "舔掉你高潮最可能落在的那个部位。是否生效由 Cummy 自己的规则决定。");
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            Theme.MutedText($"剩余 {(int)open.Left(now).TotalSeconds} 秒");
        }
        else if (open is { State: LickState.Waiting })
        {
            Theme.Icon(FontAwesomeIcon.Tint, Theme.PinkSoft);
            ImGui.SameLine();
            Theme.MutedText($"舔 {open.Partner.Name}...");
        }
        if (shown.Message is { } message)
            ImGui.TextColored(shown.State == LickState.Paid ? Theme.Good : Theme.Warning, message);
    }

    /// Cummy version 5: each layered part with its stage out of its stage count, and the blocked parts. Version 6 adds
    /// each dripping hole with the time it has left.
    private void DrawLayeredNow()
    {
        if (scene.Engine is { UseSlappyExposures: true } engine)
        {
            if (engine.ExposureLayers > 0) Theme.MutedText($"Slappy 表面痕迹：{engine.ExposureLayers} 次");
            foreach (var (hole, seconds) in engine.ExposureDrips)
                if (seconds > 0) Theme.MutedText($"Slappy · {(hole == CreampieAim.Pussy ? "阴道" : "后穴")}滴落剩余 {seconds} 秒");
            return;
        }
        if (scene.EffectiveSource != ExposureSource.Cummy || !cummy.HasV5) return;
        var layered = cummy.Stages.Where(s => s.Value > 0).ToList();
        var dripping = DrippingLeft();
        if (layered.Count == 0 && cummy.Blocked.Count == 0 && dripping.Count == 0) return;
        ImGui.Spacing();
        Theme.MutedText("已叠层");
        var first = true;
        foreach (var (part, stage) in layered.OrderBy(s => CummyParts.All.ToList().IndexOf(s.Key)))
        {
            var label = $"{cummy.PartNames.GetValueOrDefault(part, part)} {stage}/{cummy.PartSizes.GetValueOrDefault(part, stage)}";
            if (first) Theme.Pill(label, Theme.VioletSoft);
            else Theme.NextPill(label, Theme.VioletSoft);
            first = false;
        }
        if (layered.Count == 0) Theme.MutedText("现在没有叠层。");
        foreach (var (hole, left) in dripping)
        {
            Theme.Icon(FontAwesomeIcon.Tint, Theme.PinkSoft);
            ImGui.SameLine();
            Theme.MutedText($"{(hole == CreampieAim.Pussy ? "阴道" : "后穴")}滴落中，剩余 {(int)left.TotalMinutes}:{left.Seconds:00}");
        }
        if (cummy.Blocked.Count > 0)
            Theme.MutedWrapped($"已屏蔽：{string.Join(", ", cummy.Blocked.Select(p => cummy.PartNames.GetValueOrDefault(p, p)))}");
    }

    /// Each dripping hole and the time it has left, counted down from Cummy's last answer. Empty below version 6.
    private List<(string Hole, TimeSpan Left)> DrippingLeft()
    {
        if (!cummy.HasV6) return [];
        var since = DateTime.UtcNow - cummy.CreampiesReadUtc;
        return [.. new[] { CreampieAim.Pussy, CreampieAim.Ass }
            .Where(cummy.Creampies.ContainsKey)
            .Select(h => (h, TimeSpan.FromSeconds(cummy.Creampies[h]) - since))
            .Where(d => d.Item2 > TimeSpan.Zero)];
    }
}
