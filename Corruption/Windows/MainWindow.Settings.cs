using System;
using System.Collections.Generic;
using System.Linq;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface;
using Dalamud.Interface.Components;

namespace Corruption.Windows;

/// The Settings page: a category list on the left, and that category's settings on the right.
public sealed partial class MainWindow
{
    private enum SettingsTab { General, Display, Integration, Pregnancy, Visuals, Extras, Profile }

    private static readonly (SettingsTab Tab, FontAwesomeIcon Icon, string Label)[] SettingsTabs =
    [
        (SettingsTab.General, FontAwesomeIcon.Cog, "常规"),
        (SettingsTab.Display, FontAwesomeIcon.Desktop, "显示"),
        (SettingsTab.Integration, FontAwesomeIcon.Plug, "联动"),
        (SettingsTab.Pregnancy, FontAwesomeIcon.Seedling, "怀孕"),
        (SettingsTab.Visuals, FontAwesomeIcon.Magic, "层级外观"),
        (SettingsTab.Extras, FontAwesomeIcon.Bolt, "玩具与 Moodles"),
        (SettingsTab.Profile, FontAwesomeIcon.User, "档案与备份"),
    ];

    private SettingsTab settingsTab;

    private void DrawSettings(SceneEngine engine)
    {
        // The tour points at cards on two of these tabs, so it brings the right one up.
        if (TourService.Wanted == TourAnchors.Card("safeword")) settingsTab = SettingsTab.General;
        else if (TourService.Wanted == TourAnchors.Card("climaxEffects")) settingsTab = SettingsTab.Integration;

        var listWidth = SettingsTabs.Max(t => Theme.NavButtonWidth(t.Icon, t.Label)) + 10f * Scale;
        ImGui.BeginChild("##settingsTabs", new System.Numerics.Vector2(listWidth, 0));
        foreach (var (tab, icon, label) in SettingsTabs)
            if (Theme.NavButton(icon, label, settingsTab == tab)) settingsTab = tab;
        ImGui.EndChild();

        ImGui.SameLine();
        ImGui.BeginChild("##settingsPage", new System.Numerics.Vector2(0, 0));
        switch (settingsTab)
        {
            case SettingsTab.General: DrawSettingsGeneral(); break;
            case SettingsTab.Display: DrawSettingsDisplay(); break;
            case SettingsTab.Integration:
                DrawClimaxEffectSettings(engine);
                DrawCummySettings(engine);
                DrawOtherPlugins(engine);
                break;
            case SettingsTab.Pregnancy: DrawPregnancySettings(engine); break;
            case SettingsTab.Visuals: DrawTierVisuals(engine); break;
            case SettingsTab.Extras:
                DrawToys();
                DrawMoodles();
                break;
            default: DrawSettingsProfile(engine); break;
        }
        ImGui.EndChild();
    }

    private void DrawSettingsGeneral()
    {
        Theme.CardBox("safeword", () =>
        {
            Theme.Heading(FontAwesomeIcon.HandPaper, "安全词");
            DrawSafewordKey();
            Theme.MutedWrapped("同时停止场景经验值和兴奋度，并告知附近玩家你已暂停。/corr resume 继续。");
        });

        DrawKeys();
        DrawFinish();
    }

    private void DrawSettingsDisplay()
    {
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
            var contact = settings.ShowContact;
            if (ImGui.Checkbox("在场景卡片上显示你与伙伴的接触状态", ref contact))
            {
                settings.ShowContact = contact;
                settings.Save();
            }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("显示进入的部位、深度和速度，数据来自你本机屏幕上的双方骨骼。双方都需要 IVCS 身体骨骼。不会向任何人发送。");
            var infoBar = settings.ShowInfoBar;
            if (ImGui.Checkbox("在服务器信息栏显示兴奋度和场景状态", ref infoBar))
            {
                settings.ShowInfoBar = infoBar;
                settings.Save();
            }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("不会显示伙伴或动画名称。点击打开本窗口，右键切换 HUD。");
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

    }

    private void DrawSettingsProfile(SceneEngine engine)
    {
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

    private static readonly (QuickAction Action, string Label)[] KeyRows =
    [
        (QuickAction.Climax, "高潮"),
        (QuickAction.Close, "快到了"),
        (QuickAction.Hud, "HUD"),
        (QuickAction.MainWindow, "主窗口"),
        (QuickAction.ClearScreen, "清除屏幕"),
    ];

    /// Why the last key wasn't set, or which ones the safeword took.
    private string? keyNotice;

    private void DrawSafewordKey()
    {
        if (DrawCombo("safeword", settings.SafewordCombo(), false) is not { } combo) return;
        settings.SafewordKey = (VirtualKey)combo.Key;
        settings.SafewordCtrl = combo.Ctrl;
        settings.SafewordShift = combo.Shift;
        settings.SafewordAlt = combo.Alt;
        var taken = QuickKeys.MakeRoom(settings.Keys, combo);
        keyNotice = taken.Count == 0 ? null : $"安全词现在使用了这个按键，因此已关闭：{string.Join("、", taken.Select(t => KeyRows.First(r => r.Action == t).Label))}。";
        settings.Save();
    }

    private void DrawKeys()
    {
        Theme.CardBox("keys", () =>
        {
            Theme.Heading(FontAwesomeIcon.Keyboard, "快捷按键");
            Theme.MutedWrapped("每个按键只执行其对应命令一次，输入文字时不会触发。游戏本身也会收到该按键，所以请选择游戏未使用的按键。");
            foreach (var (action, label) in KeyRows)
            {
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(label);
                ImGui.SameLine(110 * Scale);
                var current = settings.Keys.GetValueOrDefault(action) ?? new KeyCombo();
                if (DrawCombo(label, current, true) is not { } combo) continue;
                keyNotice = QuickKeys.Set(settings.Keys, settings.SafewordCombo(), action, combo);
                if (keyNotice is null) settings.Save();
            }
            if (keyNotice is not null) ImGui.TextColored(Theme.Warning, keyNotice);
            Theme.MutedWrapped("清除屏幕（/corr clear）会隐藏 Corruption 在你屏幕上的所有绘制内容，方便截图，再次按对应按键即可恢复。场景会继续，其他人仍然能看到你。安全词会恢复显示。若要让其他玩家看不到你，请使用「附近」中的「隐藏我」。");
        });
    }

    private void DrawFinish()
    {
        Theme.CardBox("finish", () =>
        {
            Theme.Heading(FontAwesomeIcon.Heart, "一起结束");
            var allow = settings.AllowFinishAsks;
            if (ImGui.Checkbox("允许伙伴请求一起结束", ref allow))
            {
                settings.AllowFinishAsks = allow;
                settings.Save();
            }
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("请求倒计时");
            ImGui.SameLine();
            FinishControls.Seconds(settings);
            Theme.MutedWrapped("双方都同意后才会开始，任一方都可以取消。");
        });
    }

    /// Modifiers and a key. The new combination when it changed, otherwise null.
    private KeyCombo? DrawCombo(string id, KeyCombo combo, bool optional)
    {
        ImGui.PushID(id);
        var (ctrl, shift, alt, key) = (combo.Ctrl, combo.Shift, combo.Alt, combo.Key);
        var changed = ImGui.Checkbox("Ctrl", ref ctrl);
        ImGui.SameLine();
        changed |= ImGui.Checkbox("Shift", ref shift);
        ImGui.SameLine();
        changed |= ImGui.Checkbox("Alt", ref alt);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(130 * Scale);
        if (ImGui.BeginCombo(optional ? "##key" : "按键", combo.IsSet ? ((VirtualKey)combo.Key).ToString() : "无"))
        {
            if (optional && ImGui.Selectable("无", !combo.IsSet)) (key, changed) = (0, true);
            foreach (var valid in Plugin.KeyState.GetValidVirtualKeys())
            {
                if (valid is VirtualKey.NO_KEY or VirtualKey.CONTROL or VirtualKey.SHIFT or VirtualKey.MENU) continue;
                if (ImGui.Selectable(valid.ToString(), (int)valid == combo.Key)) (key, changed) = ((int)valid, true);
            }
            ImGui.EndCombo();
        }
        ImGui.PopID();
        return changed ? new KeyCombo { Key = key, Ctrl = ctrl, Shift = shift, Alt = alt } : null;
    }
}
