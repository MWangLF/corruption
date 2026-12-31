using System;
using System.Collections.Generic;
using System.IO;
using Corruption.Core;

namespace Corruption.Game;

/// The swaddled newborn's own files: a model and three small textures made by Corruption, written to the plugin's
/// folder and given to Penumbra in a temporary collection that only the newborn's object is put in. Underneath it is
/// still a minion, the Dress-up Tataru, whose skeleton and plain white material it keeps; no real minion is changed.
/// The way of it is Slappy & Grabby's (GPL-3.0). Framework thread.
public sealed class NewbornLook : IDisposable
{
    /// The minion it's hung on: its model number, and the bone everything is fixed to.
    private const int Monster = 8288;
    private const string Bone = "j_kosi";
    private const string Tag = "CorruptionNewborn";

    private static readonly string Folder = $"chara/monster/m{Monster:D4}/obj/body/b0001";
    private static readonly string Name = $"m{Monster:D4}b0001";

    private Guid collection;
    private bool ready;
    private long retryAt;
    private uint model;
    private bool modelLooked;

    /// Why there's no swaddled newborn, or null.
    public string? Problem { get; private set; }

    /// The game's model row the object is drawn as, or 0 when the game hasn't the minion.
    public uint Model
    {
        get
        {
            if (modelLooked) return model;
            modelLooked = true;
            try
            {
                foreach (var row in Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.ModelChara>())
                {
                    if (row.Type != 3 || row.Model != Monster || row.Base != 1) continue;
                    model = row.RowId;
                    if (row.Variant == 1) break;
                }
            }
            catch (Exception e)
            {
                Plugin.Log.Warning(e, "Newborn: the model list couldn't be read.");
            }
            if (model == 0) Problem = "The game hasn't the minion the swaddled newborn is hung on.";
            return model;
        }
    }

    /// The files written and given to Penumbra, once. False: it can't be just now, and Problem says why.
    public bool Ready()
    {
        if (ready) return true;
        if (Model == 0) return false;
        var now = Environment.TickCount64;
        if (now < retryAt) return false;
        retryAt = now + 10_000;
        try
        {
            var paths = Write();
            var (made, id) = Plugin.PluginInterface.GetIpcSubscriber<string, string, (int, Guid)>("Penumbra.CreateTemporaryCollection.V6")
                .InvokeFunc("Corruption", "Corruption Newborn");
            if (made != 0 || id == Guid.Empty)
            {
                Problem = $"Penumbra didn't make a collection for the newborn ({made}).";
                return false;
            }
            collection = id;
            var added = Plugin.PluginInterface.GetIpcSubscriber<string, Guid, Dictionary<string, string>, string, int, int>("Penumbra.AddTemporaryMod.V5")
                .InvokeFunc(Tag, collection, paths, string.Empty, 99);
            if (added != 0)
            {
                Problem = $"Penumbra didn't take the newborn's files ({added}).";
                Forget();
                return false;
            }
            Problem = null;
            Plugin.Log.Information($"Newborn: files written, Penumbra collection {collection}.");
            return ready = true;
        }
        catch (Exception e)
        {
            Problem = "The swaddled newborn needs Penumbra, which didn't answer.";
            Plugin.Log.Warning(e, "Newborn: giving Penumbra the files failed.");
            return false;
        }
    }

    /// Puts one object in the collection. False: Penumbra didn't take it, which a new object can need a frame for.
    public bool Assign(int objectIndex)
    {
        if (!ready) return false;
        try
        {
            var result = Plugin.PluginInterface.GetIpcSubscriber<Guid, int, bool, int>("Penumbra.AssignTemporaryCollection.V5")
                .InvokeFunc(collection, objectIndex, true);
            return result == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// Penumbra no longer knows the collection, as after it restarts: made again the next time.
    public void Lost()
    {
        ready = false;
        collection = Guid.Empty;
        retryAt = 0;
    }

    private static Dictionary<string, string> Write()
    {
        var folder = Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), "newborn");
        Directory.CreateDirectory(folder);
        var paths = new Dictionary<string, string>();
        void Put(string gamePath, string file, byte[] bytes)
        {
            var path = Path.Combine(folder, file);
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) File.WriteAllBytes(path, bytes);
            paths[gamePath] = path;
        }
        Put($"{Folder}/model/{Name}.mdl", "swaddled.mdl", GameModel.Write(NewbornModel.Build(), Bone, $"/mt_{Name}_a.mtrl"));
        Put($"{Folder}/texture/v01_{Name}_d.tex", "swaddled_d.tex", NewbornModel.Diffuse((236, 228, 214), (232, 188, 162)));
        Put($"{Folder}/texture/v01_{Name}_n.tex", "swaddled_n.tex", NewbornModel.FlatNormal());
        Put($"{Folder}/texture/v01_{Name}_s.tex", "swaddled_s.tex", NewbornModel.Matte());
        return paths;
    }

    private void Forget()
    {
        if (collection == Guid.Empty) return;
        try
        {
            Plugin.PluginInterface.GetIpcSubscriber<Guid, int>("Penumbra.DeleteTemporaryCollection.V5").InvokeFunc(collection);
        }
        catch (Exception)
        {
            // Penumbra gone: so is the collection.
        }
        collection = Guid.Empty;
        ready = false;
    }

    public void Dispose() => Forget();
}
