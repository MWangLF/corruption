using System;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface;
using Dalamud.Interface.Components;

namespace Corruption.Windows;

/// The Settings page: safeword, windows, alerts, bridges, welcome, backup and reset.
public sealed partial class MainWindow
{
    private void DrawSettings(SceneEngine engine)
    {
        Theme.CardBox("safeword", () =>
        {
            Theme.Heading(FontAwesomeIcon.HandPaper, "安全词");
            DrawSafewordKey();
            Theme.MutedWrapped("同时停止场景经验值和兴奋度，并告知附近玩家你已暂停。/corr resume 继续。");
        });

        Theme.CardBox("hud", () =>
        {
            Theme.Heading(FontAwesomeIcon.Desktop, "窗口");
            var show = settings.ShowHud;
            if (ImGui.Checkbox("显示 HUD", ref show))
            {
                settings.ShowHud = show;
                settings.Save();
            }
            ImGui.SameLine();
            var locked = settings.HudLocked;
            if (ImGui.Checkbox("锁定", ref locked))
            {
                settings.HudLocked = locked;
                settings.Save();
            }
            ImGui.SameLine();
            var size = settings.HudSize;
            ImGui.SetNextItemWidth(100 * Scale);
            if (ImGui.Combo("大小", ref size, HudSizes, HudSizes.Length))
            {
                settings.HudSize = size;
                settings.Save();
            }
            var duringScenes = settings.HudDuringScenes;
            if (ImGui.Checkbox("场景中显示 HUD，即使 HUD 已关闭", ref duringScenes))
            {
                settings.HudDuringScenes = duringScenes;
                settings.Save();
            }
            var always = settings.ShowInCutscenesAndGpose;
            if (ImGui.Checkbox("在过场动画和 GPose 中显示窗口", ref always))
            {
                settings.ShowInCutscenesAndGpose = always;
                settings.Save();
                Plugin.ApplyUiHide(settings);
            }
        });

        Theme.CardBox("rewards", () =>
        {
            Theme.Heading(FontAwesomeIcon.Trophy, "提醒");
            var show = settings.ShowRewardPopup;
            if (ImGui.Checkbox("显示弹窗", ref show))
            {
                settings.ShowRewardPopup = show;
                settings.Save();
            }
            ImGui.SameLine();
            var sound = settings.PlayRewardSound;
            if (ImGui.Checkbox("播放音效", ref sound))
            {
                settings.PlayRewardSound = sound;
                settings.Save();
            }
            var scenes = settings.ShowScenePopup;
            if (ImGui.Checkbox("为每个满一分钟的场景生成总结", ref scenes))
            {
                settings.ShowScenePopup = scenes;
                settings.Save();
            }
            Theme.MutedText("目标、成就、新层级和称号的弹窗，以及场景总结。");
            ImGui.SetNextItemWidth(180 * Scale);
            var effect = settings.RewardSound;
            if (ImGui.SliderInt("音效", ref effect, 1, 16, "<se.%d>"))
            {
                settings.RewardSound = effect;
                settings.Save();
            }
            if (ImGui.IsItemDeactivatedAfterEdit()) RewardPopup.PlaySound(settings);
            ImGui.SameLine();
            if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Play, "测试"))
            {
                if (settings.ShowRewardPopup) popup.Show(new GoalReward(RewardKind.Achievement, "被撩起", "", 500));
                else RewardPopup.PlaySound(settings);
            }
            if (settings.ShowRewardPopup)
            {
                ImGui.SameLine();
                if (ImGui.Button("层级")) popup.Show(new GoalReward(RewardKind.Tier, nameof(Tier.Tainted), "", 0, "40 级"));
                ImGui.SameLine();
                if (ImGui.Button("称号")) popup.Show(new GoalReward(RewardKind.Title, "欲求不满", "", 0, "不应期 ×0.75"));
                ImGui.SameLine();
                if (ImGui.Button("场景"))
                    popup.Show(SceneSummaries.Reward(new SceneSummary
                    {
                        VerifiedSeconds = 860, Xp = 412, Sins = 18, OwnClimaxes = 1, PartnerClimaxes = 1, PeakWatchers = 3, Partners = ["某人@世界"],
                    }));
            }
            Theme.MutedText("音量跟随游戏的系统音效音量。");
        });

        DrawBridges(engine);

        Theme.CardBox("welcomeAgain", () =>
        {
            Theme.Heading(FontAwesomeIcon.Star, "欢迎");
            if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Redo, "重新走一遍欢迎流程")) OpenWelcome?.Invoke();
            Theme.MutedText("身体构造、怀孕、叠层和显示，一步一步来。锁定的档案保持不变。");
        });

        DrawBackup(engine);

        Theme.CardBox("progress", () =>
        {
            Theme.Heading(FontAwesomeIcon.ExclamationTriangle, "档案");
            if (!confirmingReset)
            {
                if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Undo, "重置本角色的档案")) confirmingReset = true;
            }
            else
            {
                ImGui.TextColored(Theme.Warning, "回到 1 级，清空经验值、连续天数、星星和羁绊，并重新选择设置。");
                Theme.MutedText("其他角色不受影响。");
                if (Theme.DangerButton(FontAwesomeIcon.Undo, "是，重置"))
                {
                    engine.ResetProgress(DateTime.UtcNow);
                    confirmingReset = false;
                    OpenWelcome?.Invoke();
                }
                ImGui.SameLine();
                if (ImGui.Button("取消")) confirmingReset = false;
            }
        });
    }

    private void DrawSafewordKey()
    {
        var ctrl = settings.SafewordCtrl;
        if (ImGui.Checkbox("Ctrl", ref ctrl))
        {
            settings.SafewordCtrl = ctrl;
            settings.Save();
        }
        ImGui.SameLine();
        var shift = settings.SafewordShift;
        if (ImGui.Checkbox("Shift", ref shift))
        {
            settings.SafewordShift = shift;
            settings.Save();
        }
        ImGui.SameLine();
        var alt = settings.SafewordAlt;
        if (ImGui.Checkbox("Alt", ref alt))
        {
            settings.SafewordAlt = alt;
            settings.Save();
        }
        ImGui.SameLine();
        ImGui.SetNextItemWidth(130 * Scale);
        if (ImGui.BeginCombo("按键", settings.SafewordKey.ToString()))
        {
            foreach (var key in Plugin.KeyState.GetValidVirtualKeys())
            {
                if (key is VirtualKey.NO_KEY or VirtualKey.CONTROL or VirtualKey.SHIFT or VirtualKey.MENU) continue;
                if (ImGui.Selectable(key.ToString(), key == settings.SafewordKey))
                {
                    settings.SafewordKey = key;
                    settings.Save();
                }
            }
            ImGui.EndCombo();
        }
    }
}
