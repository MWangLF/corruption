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
        ["mo"] = "Face", ["ch"] = "Chest", ["st"] = "Stomach", ["gr"] = "Groin", ["bk"] = "Back", ["bt"] = "Butt",
        ["bl"] = "Leg Left Back", ["br"] = "Leg Right Back", ["al"] = "Arm Left", ["ar"] = "Arm Right", ["hl"] = "Hand Left",
        ["hr"] = "Hand Right", ["ll"] = "Leg Left", ["lr"] = "Leg Right", ["fl"] = "Feet Left", ["fr"] = "Feet Right",
    };

    private static readonly (string Heading, string[] Spots)[] Groups =
    [
        ("Inside", [CreampieAim.Pussy, CreampieAim.Ass]),
        ("Face", ["mo"]),
        ("Front", ["ch", "st", "gr"]),
        ("Back", ["bk", "bt", "bl", "br"]),
        ("Arms and hands", ["al", "ar", "hl", "hr"]),
        ("Legs and feet", ["ll", "lr", "fl", "fr"]),
    ];

    private readonly SceneService scene;
    private readonly CummyBridge cummy;

    public ClimaxPickerWindow(SceneService scene, CummyBridge cummy) : base("Where it lands###CorruptionPicker", PickerFlags)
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
        Theme.Heading(FontAwesomeIcon.Tint, pick.Partner is { } partner ? $"Where on {partner.Name}?" : "Where on you?");
        var left = Math.Max(0, (pick.ClosesAt - now).TotalSeconds);
        Theme.GradientBar((float)(left / ClimaxPicker.OpenFor.TotalSeconds), Theme.VioletDeep, Theme.Pink, $"{Math.Ceiling(left):0}s");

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
                    CreampieAim.Pussy => "Pussy",
                    CreampieAim.Ass => "Ass",
                    _ => cummy.PartNames.GetValueOrDefault(spot) ?? Names.GetValueOrDefault(spot, spot),
                };
                var pressed = LandingSpots.IsHole(spot) ? Theme.PrimaryButton(FontAwesomeIcon.Heart, label) : ImGui.Button($"{label}##{spot}");
                if (pressed) Tell(engine.PickLanding(now, spot));
            }
        }
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Random, "Let it land")) Tell(engine.PickLanding(now, null));
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Where your bodies are, as it worked before. The same happens if you don't pick.");
    }

    private static void Tell(string? refusal)
    {
        if (refusal is not null) Notifier.Info(refusal);
    }
}
