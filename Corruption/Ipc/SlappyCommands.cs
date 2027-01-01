using System;
using Dalamud.Game.ClientState.Objects.Types;

namespace Corruption.Ipc;

/// Slappy & Grabby's chat commands, for what its plugin API doesn't offer. Milk is one: there's a command for it and
/// nothing else.
public static class SlappyCommands
{
    private const string Command = "/slappy";

    /// Whether Slappy & Grabby's command is there to run.
    public static bool Found
    {
        get
        {
            try { return Plugin.CommandManager.Commands.ContainsKey(Command); }
            catch { return false; }
        }
    }

    /// Asks Slappy & Grabby to draw milk on this character. Does nothing, and says nothing, when its command is missing.
    public static bool Milk()
    {
        if (!Found) return false;
        Plugin.Framework.RunOnFrameworkThread(() =>
        {
            try { Plugin.CommandManager.ProcessCommand($"{Command} milk"); }
            catch (Exception ex) { Plugin.Log.Debug($"Slappy milk command failed: {ex.Message}"); }
        });
        return true;
    }

    /// Asks Slappy & Grabby for its squirt on this character, which strains the body as it goes. Does nothing when its
    /// command is missing; Slappy & Grabby says in chat when it can't.
    public static bool Squirt()
    {
        if (!Found) return false;
        Plugin.Framework.RunOnFrameworkThread(() =>
        {
            try { Plugin.CommandManager.ProcessCommand($"{Command} squirt"); }
            catch (Exception ex) { Plugin.Log.Debug($"Slappy squirt command failed: {ex.Message}"); }
        });
        return true;
    }

    /// How long the hands stay on a chest for a milking.
    private const double GropeSeconds = 4;

    private static bool groping;

    /// Has Slappy & Grabby put this character's hands on a chest for a few seconds: their own for null, otherwise
    /// that character's. Its command goes by the target, so the target is set for the one call and put back. The
    /// command is a toggle, so the same one lets go again. Slappy & Grabby says in chat when it can't.
    public static bool Grope(IGameObject? on)
    {
        if (!Found || groping) return false;
        groping = true;
        Plugin.Framework.RunOnFrameworkThread(() =>
        {
            var was = Plugin.TargetManager.Target;
            try
            {
                Plugin.TargetManager.Target = on;
                Plugin.CommandManager.ProcessCommand($"{Command} grabtits");
            }
            catch (Exception ex) { Plugin.Log.Debug($"Slappy grab command failed: {ex.Message}"); }
            finally { Plugin.TargetManager.Target = was; }
        });
        Plugin.Framework.RunOnTick(() =>
        {
            groping = false;
            try { Plugin.CommandManager.ProcessCommand($"{Command} grabtits"); }
            catch (Exception ex) { Plugin.Log.Debug($"Slappy grab command failed: {ex.Message}"); }
        }, TimeSpan.FromSeconds(GropeSeconds));
        return true;
    }
}
