using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Corruption.Core;

namespace Corruption.Game;

/// The sounds of labour, heard on this client only: panting as a contraction opens, a gasp with each push, and the
/// birth. They are plain sound files next to the plugin, played through Windows one at a time, apart from the game's
/// own sound, so its volume settings don't reach them and this has its own.
///
/// The recordings are by MagicalMysticVA (freesound.org, CC BY 4.0) and from the OpenNSFW Sound Pack
/// (@SquishSuccubus, CC BY 4.0); sounds/CREDITS.txt says which is which.
public sealed class LabourSounds : IDisposable
{
    public enum Sound { Contraction, Push, Birth }

    private const uint Async = 0x0001, NoDefault = 0x0002, Memory = 0x0004;

    [DllImport("winmm.dll", SetLastError = true)]
    private static extern bool PlaySound(nint sound, nint module, uint flags);

    private readonly Dictionary<Sound, byte[]> files = [];
    private GCHandle playing;
    private bool failed;

    private bool wasIn;
    private int openedContraction = -1;
    private int pushes;
    private int bornBefore;

    /// Follows the labour and plays what just happened. Every frame, framework thread.
    public void Update(SceneEngine engine, bool on, float volume)
    {
        var p = engine.Save.Pregnancy;
        if (!engine.InLabour || engine.IsExcluded)
        {
            if (wasIn && on && !engine.IsExcluded && p.ChildrenBorn > bornBefore) Play(Sound.Birth, volume);
            wasIn = false;
            openedContraction = -1;
            return;
        }
        var elapsed = Labour.Elapsed(p);
        var contraction = Labour.ContractionAt(elapsed);
        if (!wasIn)
        {
            // Come upon mid-labour, as after a reload: nothing that already happened is played.
            wasIn = true;
            pushes = p.LabourPushes;
            openedContraction = Labour.IsOpenAt(elapsed) ? contraction : -1;
        }
        bornBefore = p.ChildrenBorn;
        if (p.LabourPushes > pushes)
        {
            pushes = p.LabourPushes;
            if (on) Play(Sound.Push, volume);
        }
        else if (Labour.IsOpenAt(elapsed) && contraction != openedContraction)
        {
            openedContraction = contraction;
            if (on) Play(Sound.Contraction, volume);
        }
    }

    /// Plays one sound now, in place of whichever was playing. Volume from 0 to 1.
    public void Play(Sound sound, float volume)
    {
        if (failed || !OperatingSystem.IsWindows()) return;
        try
        {
            if (Load(sound) is not { } file) return;
            var scaled = WaveVolume.Scale(file, Math.Clamp(volume, 0f, 1f));
            // Stopped first, so the memory the last one played from is no longer read when it's let go.
            PlaySound(0, 0, 0);
            if (playing.IsAllocated) playing.Free();
            playing = GCHandle.Alloc(scaled, GCHandleType.Pinned);
            PlaySound(playing.AddrOfPinnedObject(), 0, Async | NoDefault | Memory);
        }
        catch (Exception e)
        {
            failed = true;
            Plugin.Log.Warning(e, "Labour sounds: playing one failed, so they're off until the plugin reloads.");
        }
    }

    private byte[]? Load(Sound sound)
    {
        if (files.TryGetValue(sound, out var known)) return known;
        var path = Path.Combine(Plugin.PluginInterface.AssemblyLocation.DirectoryName!, "sounds", sound.ToString().ToLowerInvariant() + ".wav");
        if (!File.Exists(path))
        {
            Plugin.Log.Warning($"Labour sounds: {path} is missing.");
            return null;
        }
        return files[sound] = File.ReadAllBytes(path);
    }

    public void Dispose()
    {
        try
        {
            if (OperatingSystem.IsWindows()) PlaySound(0, 0, 0);
        }
        catch (Exception)
        {
            // Nothing was playing.
        }
        if (playing.IsAllocated) playing.Free();
    }
}
