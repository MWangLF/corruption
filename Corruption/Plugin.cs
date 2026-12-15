using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corruption.Bridges;
using Corruption.Core;
using Corruption.Ipc;
using Corruption.Mods;
using Corruption.Plate;
using Corruption.Scene;
using Corruption.Windows;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace Corruption;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static ITargetManager TargetManager { get; private set; } = null!;
    [PluginService] internal static IKeyState KeyState { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private const string CommandName = "/corr";

    private const string Usage = "/corr, /corr hud, /corr climax, /corr plate, /corr hide, /corr pause, /corr resume, /corr prestige, /corr changelog";

    private readonly WindowSystem windows = new("Corruption");
    private readonly Settings settings;
    private readonly PenumbraIpc penumbra;
    private readonly SimpleHeelsIpc heels;
    private readonly CummyBridge cummy;
    private readonly BridgeHub bridges;
    private readonly PlateRenderer plateRenderer;
    private readonly SceneService scene;
    private readonly CorruptionApi api;
    private readonly MainWindow mainWindow;
    private readonly ChangelogWindow changelog;

    private readonly Stack<Action> cleanup = new();

    public Plugin()
    {
        // Also catch an already-running older release which did not acquire the file lease.
        var active = CommandManager.Commands.ContainsKey(CommandName) || PluginInterface.InstalledPlugins.Any(p =>
            p.IsLoaded && p.InternalName is "Corruption" or "CorruptionCompat");
        var storage = new SharedStorage(PluginInterface.ConfigFile, active);
        cleanup.Push(storage.Dispose);
        try
        {
            settings = Settings.Load(storage);
            ApplyUiHide(settings);
            var configDirectory = storage.DataDirectory;
            var balance = Balance.Load(Path.Combine(PluginInterface.AssemblyLocation.DirectoryName!, "balance.json"), out var warning);
            if (warning is not null) Log.Warning(warning);

            penumbra = new PenumbraIpc();
            cleanup.Push(penumbra.Dispose);
            var emotes = new EmoteIndex();
            var acts = new ActsService(penumbra, new ModScanner(emotes), configDirectory);
            var detector = new ActDetector(penumbra, acts, emotes);
            heels = new SimpleHeelsIpc();
            cleanup.Push(heels.Dispose);
            cummy = new CummyBridge();
            cleanup.Push(cummy.Dispose);
            bridges = new BridgeHub(settings, penumbra);
            cleanup.Push(bridges.Dispose);
            var plates = new PlateLabels();
            plateRenderer = new PlateRenderer(settings, plates);
            cleanup.Push(plateRenderer.Dispose);
            var popup = new RewardPopup(settings);
            windows.AddWindow(popup);
            scene = new SceneService(settings, balance, penumbra, acts, detector, heels, cummy, plates, bridges, popup.Show, configDirectory);
            cleanup.Push(scene.Dispose);
            api = new CorruptionApi(scene);
            cleanup.Push(api.Dispose);

            mainWindow = new MainWindow(settings, balance, scene, acts, penumbra, heels, cummy, bridges, plateRenderer, detector, popup);
#if DEBUG
            cleanup.Push(mainWindow.DisposeDebug);
#endif
            cleanup.Push(windows.RemoveAllWindows);
            windows.AddWindow(mainWindow);
            var welcome = new WelcomeWindow(settings, scene, balance, cummy, bridges, () => mainWindow.IsOpen = true);
            windows.AddWindow(welcome);
            mainWindow.OpenWelcome = welcome.Show;
            changelog = new ChangelogWindow(settings);
            windows.AddWindow(changelog);
            mainWindow.OpenChangelog = changelog.ShowAll;
            windows.AddWindow(new HudWindow(settings, scene, balance, () => mainWindow.IsOpen = true));

            if (!CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand) { HelpMessage = $"Corruption 命令：{Usage}" }))
                throw new InvalidOperationException("/corr 已被注册，请先停用其他版本。");
            cleanup.Push(() => CommandManager.RemoveHandler(CommandName));
            Theme.CreateFonts(PluginInterface.UiBuilder.FontAtlas);
            cleanup.Push(Theme.DisposeFonts);
            PluginInterface.UiBuilder.Draw += DrawUi;
            cleanup.Push(() => PluginInterface.UiBuilder.Draw -= DrawUi);
            PluginInterface.UiBuilder.OpenMainUi += mainWindow.Toggle;
            cleanup.Push(() => PluginInterface.UiBuilder.OpenMainUi -= mainWindow.Toggle);
            PluginInterface.UiBuilder.OpenConfigUi += mainWindow.Toggle;
            cleanup.Push(() => PluginInterface.UiBuilder.OpenConfigUi -= mainWindow.Toggle);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        // Release the lease last, after the scene has flushed, including on partial startup.
        while (cleanup.TryPop(out var release))
        {
            try { release(); }
            catch (Exception ex) { Log.Error(ex, "清理 Corruption 资源失败。"); }
        }
    }

    /// The theme goes around everything at once, so its pushes and pops always match.
    private void DrawUi()
    {
        using var theme = Theme.Push();
        windows.Draw();
    }

    internal static void ApplyUiHide(Settings settings)
    {
        PluginInterface.UiBuilder.DisableCutsceneUiHide = settings.ShowInCutscenesAndGpose;
        PluginInterface.UiBuilder.DisableGposeUiHide = settings.ShowInCutscenesAndGpose;
    }

    /// Asks first: `/corr prestige` says what will happen, and `/corr prestige confirm` does it.
    private void Prestige(string rest)
    {
        if (scene.Engine is not { } engine) return;
        if (PrestigeRules.Refusal(engine.Save, engine.Balance) is { } refusal)
        {
            Notifier.Info(refusal);
            return;
        }
        if (!rest.Equals("confirm", StringComparison.OrdinalIgnoreCase))
        {
            Notifier.Info("转生会把你带回 1 级，清空经验值和兴奋度，换一颗星和永久 +5% 经验值。其余都保留。输入 /corr prestige confirm 确认。");
            return;
        }
        if (engine.Prestige(DateTime.UtcNow) is { } failed) Notifier.Info(failed);
    }

    private void OnCommand(string command, string args)
    {
        var words = args.Trim();
        var space = words.IndexOf(' ');
        var verb = (space < 0 ? words : words[..space]).ToLowerInvariant();

        switch (verb)
        {
            case "":
                mainWindow.Toggle();
                break;
            case "hud":
                settings.ShowHud = !settings.ShowHud;
                settings.Save();
                break;
            case "climax":
                if (scene.Engine?.TryManualClimax(DateTime.UtcNow) is { } refusal) Notifier.Info(refusal);
                break;
            case "plate":
                settings.PlateShowOwn = !settings.PlateShowOwn;
                settings.Save();
                Notifier.Info(settings.PlateShowOwn ? "你的名牌文字已开启。" : "你的名牌文字已关闭。");
                break;
            case "hide":
                if (scene.Engine is { } engine) scene.SetHidden(!engine.Save.Hidden);
                break;
            case "pause":
                scene.Pause();
                break;
            case "prestige":
                Prestige(space < 0 ? "" : words[(space + 1)..].Trim());
                break;
            case "resume":
                scene.Engine?.Resume();
                break;
            case "changelog":
                changelog.ShowAll();
                break;
            default:
                Notifier.Error($"未知命令「{verb}」。可用命令：{Usage}");
                break;
        }
    }

}
