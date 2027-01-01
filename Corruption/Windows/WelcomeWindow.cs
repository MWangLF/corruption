using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Bridges;
using Corruption.Core;
using Corruption.Ipc;
using Corruption.Scene;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace Corruption.Windows;

/// The one-time setup, a step at a time: the locked profile and persona, body and pregnancy, Cummy and safety, and how
/// it shows.
/// Opens by itself for a character that hasn't finished it, and applies everything at once on Finish.
public sealed class WelcomeWindow : Window
{
    private enum Step { Welcome, Profile, Persona, Body, Safety, Display, Done }

    private static readonly string[] DifficultyNames = ["轻松", "标准", "困难"];
    private static readonly string[] DecayNames = ["关闭", "温和", "标准", "严苛"];
    private static readonly string[] ClimaxNames = ["100 时自动", "仅手动"];
    private static readonly string[] AnatomyNames = ["未设置", "阴茎", "阴道", "两者"];

    private readonly Settings settings;
    private readonly SceneService scene;
    private readonly Balance balance;
    private readonly CummyBridge cummy;
    private readonly SlappyBridge slappy;
    private readonly BridgeHub bridges;
    private readonly Action openMainWindow;

    private SceneEngine? loadedFor;
    private List<Step> steps = [];
    private int index;
    private string? problem;

    // Drafts, applied on Finish.
    private int difficulty = (int)Difficulty.Normal;
    private int decay = (int)DecayMode.Normal;
    private int climax;
    private float gain = 1f;
    private int anatomy;
    private bool pregnancy;
    private bool carry = true;
    private bool breed;
    private int cycleDay = PregnancyBook.DefaultStartDay;
    private float chance = 1f;
    private static readonly string[] IntegrationNames = ["Slappy & Grabby", "Cummy", "两者并用"];
    private bool layered = true;
    private bool hud = true;
    private bool hudInScenes = true;
    private bool plateOwn = true;
    private bool platePartners = true;
    private bool moodles;
    private string? personality;
    private readonly List<string> traits = [];

    private static float Scale => ImGuiHelpers.GlobalScale;

    public WelcomeWindow(Settings settings, SceneService scene, Balance balance, CummyBridge cummy, SlappyBridge slappy, BridgeHub bridges, Action openMainWindow)
        : base("欢迎使用 Corruption###CorruptionWelcome", ImGuiWindowFlags.NoCollapse)
    {
        this.settings = settings;
        this.scene = scene;
        this.balance = balance;
        this.cummy = cummy;
        this.slappy = slappy;
        this.bridges = bridges;
        this.openMainWindow = openMainWindow;
        Size = new Vector2(560, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(480, 440), MaximumSize = new Vector2(1000, 1200) };
    }

    /// Runs every frame, open or not: opens once when a character that still needs it loads. Closing it, with the X or
    /// Later, puts it off until the next login. This can't check every frame: Dalamud calls it before OnClose, so it
    /// would reopen the window the frame after it closed.
    public override void PreOpenCheck()
    {
        if (scene.Engine is not { } engine)
        {
            loadedFor = null;
            return;
        }
        if (engine == loadedFor) return;
        loadedFor = engine;
        Load(engine);
        // A new engine for the same character, as after an import, can bring a save that no longer needs it.
        IsOpen = Welcome.IsNeeded(engine.Save);
    }

    /// From the main window or Settings: open it now, even if put off.
    public void Show()
    {
        if (scene.Engine is { } engine) Load(engine);
        IsOpen = true;
    }

    private void Load(SceneEngine engine)
    {
        var save = engine.Save;
        steps = [Step.Welcome];
        if (save.Setup is null) steps.Add(Step.Profile);
        if (Welcome.NeedsPersona(save)) steps.Add(Step.Persona);
        steps.AddRange([Step.Body, Step.Safety, Step.Display, Step.Done]);
        personality = null;
        traits.Clear();
        index = 0;
        problem = null;
        anatomy = (int)save.Anatomy;
        var p = save.Pregnancy;
        pregnancy = p.Enabled;
        carry = !p.Enabled || p.CanCarry;
        breed = p.Enabled && p.CanBreed;
        chance = (float)p.ChanceFactor;
        layered = settings.LayerOnPartnerClimax;
        hud = settings.ShowHud;
        hudInScenes = settings.HudDuringScenes;
        plateOwn = settings.PlateShowOwn;
        platePartners = settings.PlateShowPartners;
        moodles = settings.MoodlesEnabled;
    }

    public override void Draw()
    {
        using var content = Theme.Content();
        if (scene.Engine is not { } engine)
        {
            Theme.MutedText("登录角色后才能设置 Corruption。");
            return;
        }
        if (engine.IsExcluded)
        {
            Theme.MutedWrapped(MainWindow.ExcludedNotice);
            return;
        }

        DrawProgress();
        var footer = ImGui.GetFrameHeightWithSpacing() + 12f * Scale;
        ImGui.BeginChild("##welcomeStep", new Vector2(0, -footer));
        switch (steps[index])
        {
            case Step.Welcome: DrawWelcome(engine); break;
            case Step.Profile: DrawProfile(); break;
            case Step.Persona: DrawPersona(); break;
            case Step.Body: DrawBody(engine); break;
            case Step.Safety: DrawSafety(); break;
            case Step.Display: DrawDisplay(); break;
            default: DrawDone(engine); break;
        }
        ImGui.EndChild();
        DrawFooter(engine);
    }

    /// One dot per step, the current one filled.
    private void DrawProgress()
    {
        var dl = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        var radius = 5f * Scale;
        var gap = 20f * Scale;
        for (var i = 0; i < steps.Count; i++)
        {
            var at = start + new Vector2(radius + i * gap, radius + 2 * Scale);
            var color = i < index ? Theme.Violet : i == index ? Theme.Pink : Theme.Faint;
            dl.AddCircleFilled(at, i == index ? radius + 1.5f * Scale : radius, ImGui.GetColorU32(color), 16);
        }
        ImGui.Dummy(new Vector2(steps.Count * gap, radius * 2 + 8 * Scale));
    }

    private void DrawFooter(SceneEngine engine)
    {
        ImGuiHelpers.ScaledDummy(4f);
        if (problem is { } text) ImGui.TextColored(Theme.Warning, text);
        if (index > 0 && ImGui.Button("返回")) Move(-1);
        if (index == 0)
        {
            if (ImGui.Button("稍后")) IsOpen = false;
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("关闭后直到下次登录都不再显示。档案设置完成前场景无法获得收益。");
        }

        var last = index == steps.Count - 1;
        var label = last ? "完成" : "下一步";
        Theme.AlignRight(Theme.IconButtonWidth(last ? FontAwesomeIcon.Check : FontAwesomeIcon.ArrowRight, label));
        if (Theme.PrimaryButton(last ? FontAwesomeIcon.Check : FontAwesomeIcon.ArrowRight, label))
        {
            if (!last) Move(1);
            else Finish(engine);
        }
    }

    private void Move(int by)
    {
        problem = null;
        if (by > 0 && steps[index] == Step.Body && pregnancy && !carry && !breed)
        {
            problem = "至少选择一个怀孕角色，或让怀孕保持关闭。";
            return;
        }
        if (by > 0 && steps[index] == Step.Persona && personality is null)
        {
            problem = "选一个性格。";
            return;
        }
        index = Math.Clamp(index + by, 0, steps.Count - 1);
    }

    private void Finish(SceneEngine engine)
    {
        var setup = engine.Save.Setup is null
            ? new ProfileSetup
            {
                Difficulty = (Difficulty)difficulty,
                Decay = (DecayMode)decay,
                AutoClimax = climax == 0,
                ArousalGain = Math.Round(gain, 2),
            }
            : null;
        var persona = steps.Contains(Step.Persona) ? new PersonaChoice(personality, traits.ToList()) : null;
        var choices = new WelcomeChoices(setup, (Anatomy)anatomy, new PregnancyChoice(pregnancy, carry, breed, cycleDay, chance), persona);
        if (engine.CompleteWelcome(choices, DateTime.UtcNow) is { } refusal)
        {
            problem = refusal;
            return;
        }

        settings.LayerOnPartnerClimax = layered;
        settings.ShowHud = hud;
        settings.HudDuringScenes = hudInScenes;
        settings.PlateShowOwn = plateOwn;
        settings.PlateShowPartners = platePartners;
        settings.Save();
        bridges.SetMoodlesEnabled(moodles);
        IsOpen = false;
        openMainWindow();
    }

    // ── Steps ────────────────────────────────────────────────────────────────

    private void DrawWelcome(SceneEngine engine)
    {
        Theme.CardBox("hello", () =>
        {
            using (Theme.HeadingFont.Push())
                ImGui.TextColored(Theme.PinkSoft, engine.Save.Setup is null ? "欢迎来到 Corruption" : "有几项新设置待处理");
            Theme.MutedWrapped(engine.Save.Setup is null
                ? "两个装了 Corruption 的玩家，各自播放所选 mod 里的动画、靠近站在一起，就会获得经验值和兴奋度。升级会带你走过各个堕落层级，Slappy & Grabby 或 Cummy 会呈现你的高潮效果，一切都在你自己的电脑上运行。"
                : Welcome.NeedsPersona(engine.Save)
                    ? "你的档案已设置好。此后 Corruption 新增了性格和特质：选一次，就随档案其余部分一起锁定。只需一分钟。"
                    : "你的档案已设置好。此后 Corruption 新增了身体构造、怀孕和几个显示选项。只需一分钟。");
        }, stripe: Theme.Pink);

        Theme.CardBox("consent", () =>
        {
            Theme.Heading(FontAwesomeIcon.HandPaper, "开始之前");
            Bullet("仅 18+。");
            Bullet("在装了 Corruption 的人旁边处于动画中，就算主动参与。没有需要接受的请求。");
            Bullet($"安全词（{SafewordName()}）或 /corr pause 会同时停止你的经验值、兴奋度、玩具和高潮。");
            Bullet("「附近」页里的「隐藏我」或 /corr hide，会让其他玩家看不到你装了 Corruption。");
        });
    }

    private void DrawProfile()
    {
        Theme.CardBox("lockNote", () =>
        {
            Theme.Icon(FontAwesomeIcon.Lock, Theme.Warning);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Warning, "设置完成后，难度和衰减会被锁定，直到重置档案。");
            Theme.MutedWrapped("高潮模式和兴奋度增益之后可随时在档案页更改。");
        });
        Theme.CardBox("difficulty", () =>
        {
            Theme.Heading(FontAwesomeIcon.Fire, "难度");
            Theme.Choice("difficulty", DifficultyNames, ref difficulty);
            Theme.MutedText(ProfileSetup.Describe((Difficulty)difficulty));
        });
        Theme.CardBox("decay", () =>
        {
            Theme.Heading(FontAwesomeIcon.HourglassHalf, "衰减");
            Theme.Choice("decay", DecayNames, ref decay);
            Theme.MutedText(ProfileSetup.Describe((DecayMode)decay));
            Theme.MutedText("消退不会让你掉到当前层级的起点以下。");
        });
        Theme.CardBox("climax", () =>
        {
            Theme.Heading(FontAwesomeIcon.Heart, "高潮");
            Theme.Choice("climax", ClimaxNames, ref climax);
            Theme.MutedText(climax == 0 ? "兴奋度到 100 时会自动高潮，也可用 /corr climax 提前。不会积累边缘蓄力。" : "只有 /corr climax（需 70 兴奋度）能触发。兴奋度会停在 100，保持 90 以上可积累边缘蓄力，让高潮获得更多经验。");
        });
        Theme.CardBox("gain", () =>
        {
            Theme.Heading(FontAwesomeIcon.Bolt, "兴奋度增益");
            ImGui.SetNextItemWidth(220 * Scale);
            ImGui.SliderFloat("##gain", ref gain, (float)ProfileSetup.MinArousalGain, (float)ProfileSetup.MaxArousalGain, "%.2fx");
            Theme.MutedText($"在安静场景中约需 {100 / (balance.ArousalPerTick * gain) * balance.TickSeconds / 60:0.#} 分钟达到高潮。");
        });
    }

    /// One personality and up to two traits, each with what it gives and what it costs.
    private void DrawPersona()
    {
        Theme.CardBox("personaLock", () =>
        {
            Theme.Icon(FontAwesomeIcon.Lock, Theme.Warning);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Warning, "设置完成后，你的性格和特质会被锁定，直到重置档案。");
            Theme.MutedWrapped("每种都给点什么、也拿点什么。「随和」两样都不做，如果你想玩得简单些。");
        });
        Theme.CardBox("性格", () =>
        {
            Theme.Heading(FontAwesomeIcon.TheaterMasks, "性格：选一个");
            foreach (var p in PersonaCatalog.Personalities)
            {
                if (ImGui.RadioButton($"{p.Name}##p{p.Id}", personality == p.Id)) personality = p.Id;
                DrawEffects(p);
            }
        });
        Theme.CardBox("traits", () =>
        {
            Theme.Heading(FontAwesomeIcon.Star, $"特质：最多 {PersonaCatalog.MaxTraits} 个（已选 {traits.Count} 个）");
            foreach (var t in PersonaCatalog.Traits)
            {
                var on = traits.Contains(t.Id);
                var full = !on && traits.Count >= PersonaCatalog.MaxTraits;
                if (full) ImGui.BeginDisabled();
                if (ImGui.Checkbox($"{t.Name}##t{t.Id}", ref on))
                {
                    if (on) traits.Add(t.Id);
                    else traits.Remove(t.Id);
                }
                if (full) ImGui.EndDisabled();
                if (t.Role != ItemRole.Anyone)
                {
                    ImGui.SameLine();
                    Theme.MutedText(t.Role == ItemRole.Carry ? "（需以携带方开启怀孕）" : "（需以播种方开启怀孕）");
                }
                DrawEffects(t);
            }
        });
    }

    /// The upside in green and the downside in amber, under a choice.
    private static void DrawEffects(PersonaDef persona)
    {
        ImGui.Indent();
        if (persona.Upside.Length == 0) Theme.MutedText("没有加成也没有惩罚");
        else
        {
            ImGui.TextColored(Theme.Good, $"+ {persona.Upside}");
            ImGui.TextColored(Theme.Warning, $"- {persona.Downside}");
        }
        ImGui.Unindent();
    }

    private void DrawBody(SceneEngine engine)
    {
        Theme.CardBox("anatomy", () =>
        {
            Theme.Heading(FontAwesomeIcon.User, "你的生理");
            Theme.Choice("anatomy", AnatomyNames, ref anatomy);
            Theme.MutedWrapped("你高潮时，伙伴的客户端从这里瞄准：你的阴茎顶端或你的阴道。选「两者」时都由阴茎射出。未设置则按你骨架的骨骼来猜。");
        });

        Theme.CardBox("pregnancy", () =>
        {
            Theme.Heading(FontAwesomeIcon.Seedling, "怀孕");
            ImGui.Checkbox("开启怀孕", ref pregnancy);
            Theme.MutedWrapped("7 天周期，只有播种方内射进阴道才会受孕，14 天孕期带嘴馋，宝宝会在你的档案上成长，然后分娩。随时可在设置里开启或关闭。");
            if (!pregnancy) return;

            var pregnant = PregnancyBook.IsConfirmed(engine.Save.Pregnancy);
            if (pregnant) ImGui.BeginDisabled();
            ImGui.Checkbox("我可怀孕", ref carry);
            ImGui.SameLine();
            ImGui.Checkbox("我可播种", ref breed);
            if (pregnant)
            {
                ImGui.EndDisabled();
                Theme.MutedText("你已怀孕，所以角色会保持现状，直到分娩。");
            }
            if (carry && !engine.Save.Pregnancy.Enabled)
            {
                ImGui.SetNextItemWidth(160 * Scale);
                ImGui.SliderInt("今天的周期日", ref cycleDay, 1, CycleClock.Length);
                ImGui.SameLine();
                Theme.MutedText(CycleClock.PhaseName(CycleClock.PhaseOf(cycleDay).Phase));
            }
            if (carry)
            {
                ImGui.SetNextItemWidth(200 * Scale);
                ImGui.SliderFloat("受孕几率", ref chance, (float)PregnancyBook.MinChanceFactor, (float)PregnancyBook.MaxChanceFactor, "×%.2f",
                    ImGuiSliderFlags.Logarithmic);
                Theme.MutedText($"×1 为正常值：排卵日最高 {CycleClock.PhaseOf(5).ConceptionChance:P0}。");
            }
        });
    }

    private void DrawSafety()
    {
        Theme.CardBox("integration", () =>
        {
            Theme.Heading(FontAwesomeIcon.Heart, "联动插件");
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("Corruption 联动对象");
            ImGui.SameLine();
            var effect = (int)settings.ClimaxEffect;
            if (Theme.Choice("welcomeEffect", IntegrationNames, ref effect))
            {
                settings.ClimaxEffect = (ClimaxEffect)effect;
                settings.Save();
            }
            if (settings.ClimaxEffect != ClimaxEffect.Slappy)
            {
                ImGui.Checkbox("伙伴高潮时获得叠层", ref layered);
                Theme.MutedWrapped("你自己的 Cummy 会在伙伴的高潮计入时，把你身上最靠近其性器的部位叠层。无需配对，你在 Cummy 里屏蔽的部位会被跳过。怀孕需要开启此项。配合 Cummy 插件 API 5，你还能在高潮后把伙伴舔干净。");
                ImGui.TextColored(cummy.CanLayerSelf ? Theme.Good : Theme.Warning, $"Cummy：{cummy.Status}");
            }
            if (settings.ClimaxEffect != ClimaxEffect.Cummy)
            {
                Theme.MutedWrapped("Slappy & Grabby 用于展示你的高潮与内射，因此这些效果与怀孕需要连接它。Corruption 会自行判断伙伴的高潮是否射在体内；具体允许哪些部位可在「设置 → 联动」中调整。");
                ImGui.TextColored(slappy.IsAvailable ? Theme.Good : Theme.Warning, $"Slappy & Grabby：{slappy.Status}");
                SlappyNotice.Draw(slappy, settings, "welcome");
            }
            Theme.MutedWrapped("可任选其一或两者同时使用，之后随时可在「设置 → 联动」中更改。");
        });
        Theme.CardBox("safeword", () =>
        {
            Theme.Heading(FontAwesomeIcon.HandPaper, "安全词");
            ImGui.TextUnformatted($"{SafewordName()}，或 /corr pause");
            Theme.MutedWrapped("同时停止场景经验值、兴奋度、高潮和玩具，并告知附近玩家你已暂停。/corr resume 继续。可在设置里改按键。");
        });
        Theme.CardBox("hide", () =>
        {
            Theme.Heading(FontAwesomeIcon.EyeSlash, "隐私");
            Theme.MutedWrapped("只有通过 Lightless 或类似服务与你同步、且装了 Corruption 的玩家，才能看到你的等级、兴奋度和怀孕。在「附近」里用「隐藏我」也能对他们隐藏，隐藏期间场景无法获得收益。");
        });
    }

    private void DrawDisplay()
    {
        Theme.CardBox("display", () =>
        {
            Theme.Heading(FontAwesomeIcon.Eye, "显示方式");
            ImGui.Checkbox("显示 HUD", ref hud);
            ImGui.SameLine();
            ImGui.Checkbox("场景中始终显示", ref hudInScenes);
            Theme.MutedText("小窗口，显示你的等级、兴奋度和场景。/corr hud 可开关。");
            ImGui.Checkbox("在我名牌上方显示文字", ref plateOwn);
            ImGui.SameLine();
            ImGui.Checkbox("显示在其他玩家名牌之上", ref platePartners);
            Theme.MutedText("你的层级、等级和兴奋度。只有已同步的 Corruption 玩家能看到。");
            ImGui.Checkbox("把我的状态显示为 Moodles 状态", ref moodles);
            Theme.MutedWrapped("兴奋、标记、已怀孕等，对已同步且装了 Moodles 的玩家可见。需要 Moodles 的「允许其他插件」设置。");
        });
        Theme.MutedWrapped("层级外观、通过 Intiface 的玩具以及其他，都在设置的「桥接」下。");
    }

    private void DrawDone(SceneEngine engine)
    {
        Theme.CardBox("summary", () =>
        {
            Theme.Heading(FontAwesomeIcon.Check, "准备就绪");
            if (engine.Save.Setup is null)
            {
                Line("难度", ProfileSetup.Name((Difficulty)difficulty));
                Line("衰减", ProfileSetup.Name((DecayMode)decay));
                Line("高潮", ClimaxNames[climax]);
                Line("兴奋度增益", $"{gain:0.##}x");
            }
            if (steps.Contains(Step.Persona))
            {
                Line("性格", PersonaCatalog.FindPersonality(personality)?.Name ?? "未选择");
                Line("特质", traits.Count == 0 ? "无" : string.Join("、", traits.Select(id => PersonaCatalog.FindTrait(id)?.Name ?? id)));
            }
            Line("生理", AnatomyNames[anatomy]);
            Line("怀孕", !pregnancy ? "关闭" : carry && breed ? "可怀可播种" : carry ? "可怀" : "可播种");
            Line("联动", settings.ClimaxEffect switch
            {
                ClimaxEffect.Cummy => layered ? "Cummy（伙伴高潮时叠层）" : "Cummy（不叠层）",
                ClimaxEffect.Both => layered ? "Slappy & Grabby 与 Cummy（伙伴高潮时叠层）" : "Slappy & Grabby 与 Cummy（不叠层）",
                _ => "Slappy & Grabby",
            });
            Line("HUD 与名牌", $"{(hud ? "显示 HUD" : "不显示 HUD")}，{(plateOwn ? "名牌文字开启" : "名牌文字关闭")}");
            Line("Moodles", moodles ? "开启" : "关闭");
        }, stripe: Theme.Good);
        Theme.MutedWrapped("下一步：在表演页勾选要计入的文件夹和 mod，然后在装了 Corruption 的人旁边播放动画。");
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static void Bullet(string text)
    {
        Theme.Icon(FontAwesomeIcon.Heart, Theme.PinkSoft);
        ImGui.SameLine();
        ImGui.PushTextWrapPos(0);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
    }

    private static void Line(string label, string value)
    {
        Theme.MutedText(label);
        ImGui.SameLine(170 * Scale);
        ImGui.TextUnformatted(value);
    }

    private string SafewordName()
    {
        var parts = new List<string>();
        if (settings.SafewordCtrl) parts.Add("Ctrl");
        if (settings.SafewordShift) parts.Add("Shift");
        if (settings.SafewordAlt) parts.Add("Alt");
        parts.Add(settings.SafewordKey.ToString());
        return string.Join("+", parts);
    }
}
