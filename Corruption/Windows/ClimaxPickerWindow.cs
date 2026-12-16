using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Core;
using Corruption.Ipc;
using Corruption.Scene;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Windowing;

namespace Corruption.Windows;

/// Where your climax lands: open for 10 seconds after it, near the middle of the screen. A click picks; closing it or
/// letting it run out lets the climax land by itself.
public sealed class ClimaxPickerWindow : Window
{
    private const ImGuiWindowFlags PickerFlags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.AlwaysAutoResize
        | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoFocusOnAppearing;

    /// Cummy's own names, for when Cummy isn't there to give them.
    private static readonly Dictionary<string, string> Names = new()
    {
        ["mo"] = "脸部", ["ch"] = "胸部", ["st"] = "腹部", ["gr"] = "胯部", ["bk"] = "背部", ["bt"] = "臀部",
        ["bl"] = "左后腿", ["br"] = "右后腿", ["al"] = "左臂", ["ar"] = "右臂", ["hl"] = "左手",
        ["hr"] = "右手", ["ll"] = "左腿", ["lr"] = "右腿", ["fl"] = "左脚", ["fr"] = "右脚",
    };

    private static readonly (string Heading, string[] Spots)[] Groups =
    [
        ("内部", [CreampieAim.Pussy, CreampieAim.Ass]),
        ("脸部", ["mo"]),
        ("正面", ["ch", "st", "gr"]),
        ("背面", ["bk", "bt", "bl", "br"]),
        ("手臂与手", ["al", "ar", "hl", "hr"]),
        ("腿与脚", ["ll", "lr", "fl", "fr"]),
    ];

    private readonly SceneService scene;
    private readonly CummyBridge cummy;

    public ClimaxPickerWindow(SceneService scene, CummyBridge cummy) : base("高潮落点###CorruptionPicker", PickerFlags)
    {
        this.scene = scene;
        this.cummy = cummy;
        RespectCloseHotkey = false;
        IsOpen = true;
    }

    public override bool DrawConditions() => scene.Engine?.Picker is not null && scene.PickerCanShow;

    public override void PreDraw()
    {
        var viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(viewport.Pos + new Vector2(viewport.Size.X / 2f, viewport.Size.Y * 0.3f), ImGuiCond.Appearing, new Vector2(0.5f, 0f));
    }

    public override void Draw()
    {
        using var content = Theme.Content();
        if (scene.Engine is not { Picker: { } pick } engine) return;
        var now = DateTime.UtcNow;
        Theme.Heading(FontAwesomeIcon.Tint, pick.Partner is { } partner ? $"落在 {partner.Name} 哪里？" : "落在你哪里？");
        var left = Math.Max(0, (pick.ClosesAt - now).TotalSeconds);
        Theme.GradientBar((float)(left / ClimaxPicker.OpenFor.TotalSeconds), Theme.VioletDeep, Theme.Pink, $"{Math.Ceiling(left):0} 秒");

        foreach (var (heading, spots) in Groups)
        {
            var offered = spots.Where(pick.Spots.Contains).ToList();
            if (offered.Count == 0) continue;
            Theme.MutedText(heading);
            for (var i = 0; i < offered.Count; i++)
            {
                if (i > 0) ImGui.SameLine();
                var spot = offered[i];
                var label = spot switch
                {
                    CreampieAim.Pussy => "阴道",
                    CreampieAim.Ass => "后穴",
                    _ => cummy.PartNames.GetValueOrDefault(spot) ?? Names.GetValueOrDefault(spot, spot),
                };
                var pressed = LandingSpots.IsHole(spot) ? Theme.PrimaryButton(FontAwesomeIcon.Heart, label) : ImGui.Button($"{label}##{spot}");
                if (pressed) Tell(engine.PickLanding(now, spot));
            }
        }
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Random, "让它自然落下")) Tell(engine.PickLanding(now, null));
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("按你们身体当时的位置落下，和之前一样。不选择时也会这样。");
    }

    private static void Tell(string? refusal)
    {
        if (refusal is not null) Notifier.Info(refusal);
    }
}
