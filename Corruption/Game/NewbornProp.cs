using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Corruption.Core;
using Dalamud.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;
using ObjectKind = FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind;

namespace Corruption.Game;

/// The newborn that slides out during labour: one character made on this client only, drawn as a minion's model the
/// game already has, and put in place each frame by BellyPose. Nobody else sees it, and nothing is saved or sent.
///
/// The way a character is made, stripped and taken away again is Slappy & Grabby's (GPL-3.0), which makes its leash
/// and toys like this. All of it runs on the framework thread.
public sealed unsafe class NewbornProp : IDisposable
{
    /// The game makes its own GPose characters in the first slots, so ours never goes there.
    private const int FirstSlot = 10;
    private const int LastSlot = 240;

    /// Hidden for this long before it's deleted: deleted at once, something of it could still be being drawn.
    private const double GoneAfterSeconds = 0.4;

    /// What the choice with no minion named is called.
    public const string SwaddledName = "A swaddled newborn";

    /// The swaddled newborn's own model, which Penumbra puts on the object.
    public NewbornLook Look { get; } = new();

    private readonly BellyPose pose;
    private List<(string Name, uint Model)>? minions;

    private ushort index;
    private nint address;
    private int stage;          // 0 none, 1 made, 2 given its files, 3 drawn
    private uint madeModel;
    private bool madeSwaddled;
    private int assignTries;
    private uint territory;
    private float shown;
    private long lastTick;

    private readonly List<(ushort Index, nint Address, long At)> going = [];

    /// Why there's no newborn to show, or null.
    public string? Problem { get; private set; }

    /// How far out it is, for the Debug page.
    public float Shown => stage == 0 ? 0f : shown;

    public bool IsOut => stage != 0;

    public NewbornProp(BellyPose pose) => this.pose = pose;

    /// Every minion by its English name, with the model it's drawn as. Read once.
    public IReadOnlyList<(string Name, uint Model)> Minions
    {
        get
        {
            if (minions is not null) return minions;
            var list = new List<(string, uint)>();
            try
            {
                foreach (var row in Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Companion>(ClientLanguage.English))
                {
                    var name = row.Singular.ExtractText();
                    if (name.Length == 0 || row.Model.RowId == 0) continue;
                    list.Add((name, row.Model.RowId));
                }
            }
            catch (Exception e)
            {
                Plugin.Log.Warning(e, "Newborn: the minion list couldn't be read.");
            }
            return minions = [.. list.OrderBy(m => m.Item1, StringComparer.OrdinalIgnoreCase)];
        }
    }

    /// The model for the chosen minion, or with none chosen the one the swaddled newborn is hung on. 0: none.
    public (string Name, uint Model) ModelFor(string chosen)
    {
        if (chosen.Length == 0) return (SwaddledName, Look.Model);
        foreach (var minion in Minions)
            if (string.Equals(minion.Name, chosen, StringComparison.OrdinalIgnoreCase)) return minion;
        return ("", 0);
    }

    /// Every frame. Target null: no newborn, and one that's there is taken away. Otherwise it's made if it has to be
    /// and slid toward the target from where she stands.
    public void Update(float? target, Vector3 mother, float facing, string chosen, float size)
    {
        var now = Environment.TickCount64;
        var seconds = lastTick == 0 ? 0f : Math.Clamp((now - lastTick) / 1000f, 0f, 0.1f);
        lastTick = now;
        DeleteGone(now, false);

        if (stage != 0 && !StillThere())
        {
            // The game took it, as it does on a zone change.
            Forget();
        }
        var here = Plugin.ClientState.TerritoryType;
        var swaddled = chosen.Length == 0;
        var model = target is > 0f ? ModelFor(chosen).Model : 0;
        // The swaddled one is nothing without its files: no doll is shown in its place.
        if (model != 0 && swaddled && !Look.Ready()) model = 0;
        if (target is not > 0f || model == 0 || (stage != 0 && (madeModel != model || madeSwaddled != swaddled || territory != here)))
        {
            if (target is > 0f && model == 0) Problem = swaddled ? Look.Problem ?? "The swaddled newborn isn't ready yet." : "The game hasn't that minion.";
            if (stage != 0) LetGo(now);
            if (target is not > 0f || model == 0) return;
        }

        if (stage == 0)
        {
            if (!Make(model, mother)) return;
            madeSwaddled = swaddled;
            assignTries = 0;
            territory = here;
            shown = 0f;
            return;   // Drawn on the next frame, once the game has taken the new character in.
        }
        var obj = (GameObjectStruct*)address;
        if (stage == 1)
        {
            // Its own files first, a frame before it's drawn. Penumbra can't always place an object just made.
            if (madeSwaddled && !Look.Assign(obj->ObjectIndex))
            {
                if (++assignTries < 5) return;
                Problem = "Penumbra didn't take the newborn, so it isn't shown.";
                Look.Lost();
                LetGo(now);
                return;
            }
            stage = 2;
            return;
        }
        if (stage == 2)
        {
            if (madeSwaddled) Look.Assign(obj->ObjectIndex);
            // The look again just before it's drawn: the game puts the copied one's back in between.
            Dress((CharacterStruct*)address, madeModel);
            Nameless(address);
            obj->EnableDraw();
            stage = 3;
        }

        shown = BirthSlide.Step(shown, target.Value, seconds);
        size = Math.Clamp(size, 0.2f, 3f);
        var (at, turn) = BirthSlide.Place(SlideShape.Default, mother, facing, shown, size);
        obj->SetPosition(at.X, at.Y, at.Z);
        obj->SetRotation(facing);
        pose.SetProp(new BellyPose.Prop(index, address, at, turn, size));
    }

    private bool StillThere()
    {
        var manager = ClientObjectManager.Instance();
        return manager != null && (nint)manager->GetObjectByIndex(index) == address && ((GameObjectStruct*)address)->ObjectKind != ObjectKind.None;
    }

    private bool Make(uint model, Vector3 at)
    {
        if (Plugin.ObjectTable.LocalPlayer is not { } me) return false;
        var manager = ClientObjectManager.Instance();
        if (manager == null) return false;
        try
        {
            for (var slot = FirstSlot; slot < LastSlot; slot++)
            {
                if (manager->BattleCharas[slot].ObjectKind != ObjectKind.None) continue;
                if (going.Exists(g => g.Index == slot)) continue;
                var made = manager->CreateBattleCharacter((uint)slot);
                if (made == 0xFFFFFFFF) break;
                var chara = (CharacterStruct*)manager->GetObjectByIndex((ushort)made);
                if (chara == null) break;
                // Set up from you, then everything of yours taken off it again.
                chara->CharacterSetup.CopyFromCharacter((CharacterStruct*)me.Address, CharacterSetupContainer.CopyFlags.Position);
                ForgetCopiedEffects(chara);
                Dress(chara, model);
                Nameless((nint)chara);
                var obj = (GameObjectStruct*)chara;
                Unparent(obj->ObjectIndex);
                obj->SetPosition(at.X, at.Y, at.Z);
                index = (ushort)made;
                address = (nint)chara;
                madeModel = model;
                stage = 1;
                Problem = null;
                Plugin.Log.Information($"Newborn: made as client object {made}, model {model}.");
                return true;
            }
            Problem = "The game had no room for another character.";
        }
        catch (Exception e)
        {
            Problem = "The newborn couldn't be made.";
            Plugin.Log.Warning(e, "Newborn: making the character failed.");
        }
        return false;
    }

    /// To Penumbra a copy of you is you. This one isn't: none of your mods or outfit on it.
    private static void Unparent(int objectIndex)
    {
        try
        {
            Plugin.PluginInterface.GetIpcSubscriber<int, int, int>("Penumbra.SetCutsceneParentIndex.V5").InvokeFunc(objectIndex, -1);
        }
        catch (Exception)
        {
            // No Penumbra: nothing to undo.
        }
    }

    /// What a copy took over from you: the effect flags and the statuses, cleared. A copy made in a hot spring's steam
    /// crashed the game without this (Slappy & Grabby's finding, and its offsets).
    private static void ForgetCopiedEffects(CharacterStruct* c)
    {
        ((byte*)&c->Effects)[0x30] = 0;
        var statuses = (byte*)&((BattleChara*)c)->StatusManager;
        for (var i = 0x8; i < 0x3C8; i++) statuses[i] = 0;
        statuses[0x3D8] = 0;
    }

    /// No name over it and no targeting it.
    private static void Nameless(nint actor)
    {
        var c = (CharacterStruct*)actor;
        c->NameId = 0;
        c->EventHandlerNameId = 0;
        c->TransformationNameId = 0;
        var obj = (GameObjectStruct*)actor;
        obj->BaseId = 0;
        obj->LayoutId = 0;
        obj->TargetableStatus &= ~ObjectTargetableFlags.IsTargetable;
        var name = obj->Name;
        if (name.Length > 0 && name[0] != 0) name.Clear();
    }

    /// Its look: the minion's model and nothing else. A real race stays in the customize data, since the game and
    /// Penumbra look the clan up for everyone and clan 0 is past their tables.
    private static void Dress(CharacterStruct* c, uint model)
    {
        c->ModelContainer.ModelCharaId = (int)model;
        c->ModelContainer.ModelSkeletonId = 0;
        c->DrawData.CustomizeData = default;
        var look = (byte*)&c->DrawData.CustomizeData;
        look[0] = 1; look[1] = 0; look[2] = 1; look[3] = 50; look[4] = 1;
        for (var slot = 0; slot < 10; slot++) c->DrawData.Equipment((DrawDataContainer.EquipmentSlot)slot) = default;
        for (var slot = 0; slot < 2; slot++) c->DrawData.Weapon((DrawDataContainer.WeaponSlot)slot).ModelId = default;
    }

    /// Hidden now and deleted a moment later.
    private void LetGo(long now)
    {
        pose.SetProp(null);
        if (stage != 0 && StillThere())
        {
            try { ((GameObjectStruct*)address)->DisableDraw(); }
            catch (Exception e) { Plugin.Log.Warning(e, "Newborn: hiding it failed."); }
            going.Add((index, address, now));
        }
        Forget();
    }

    private void Forget()
    {
        pose.SetProp(null);
        stage = 0;
        index = 0;
        address = 0;
        shown = 0f;
    }

    private void DeleteGone(long now, bool all)
    {
        for (var i = going.Count - 1; i >= 0; i--)
        {
            var one = going[i];
            if (!all && now - one.At < GoneAfterSeconds * 1000) continue;
            going.RemoveAt(i);
            try
            {
                var manager = ClientObjectManager.Instance();
                // Only what's still ours: the game may have emptied the slot itself.
                if (manager != null && (nint)manager->GetObjectByIndex(one.Index) == one.Address)
                    manager->DeleteObjectByIndex(one.Index, 0);
            }
            catch (Exception e)
            {
                Plugin.Log.Warning(e, "Newborn: deleting it failed.");
            }
        }
    }

    /// Unloading: nothing of ours is left behind.
    public void Dispose()
    {
        LetGo(Environment.TickCount64);
        DeleteGone(0, true);
        Look.Dispose();
    }
}
